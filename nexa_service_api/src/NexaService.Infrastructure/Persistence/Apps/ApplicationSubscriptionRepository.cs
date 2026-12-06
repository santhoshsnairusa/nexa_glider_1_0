using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationSubscriptionRepository : IApplicationSubscriptionRepository
{
    private readonly AppsDbContext db;

    public ApplicationSubscriptionRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<ApplicationSubscriptionDto>> ListAsync(string? applicationId, string? tenantId, CancellationToken cancellationToken)
    {
        var query = db.ApplicationSubscriptions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(applicationId))
            query = query.Where(value => value.ApplicationId == applicationId);
        if (!string.IsNullOrWhiteSpace(tenantId))
            query = query.Where(value => value.TenantId == tenantId);

        var rows = await query.OrderByDescending(value => value.CreatedAt).ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return Array.Empty<ApplicationSubscriptionDto>();

        var packageIds = rows.Select(r => r.PackageId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        var packagesById = packageIds.Length == 0
            ? new Dictionary<string, ApplicationPackage>(StringComparer.Ordinal)
            : await db.ApplicationPackages.AsNoTracking()
                .Where(p => packageIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, StringComparer.Ordinal, cancellationToken);

        var appIds = rows.Select(r => r.ApplicationId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        var appsById = appIds.Length == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await db.Applications.AsNoTracking()
                .Where(a => appIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => a.Name, StringComparer.Ordinal, cancellationToken);

        var subIds = rows.Select(r => r.Id).ToArray();
        var activeAllocationCounts = await db.ApplicationUserAllocations.AsNoTracking()
            .Where(a => subIds.Contains(a.SubscriptionId) && (a.AllocationStatus == "ACTIVE" || a.AllocationStatus == "SCHEDULED"))
            .GroupBy(a => a.SubscriptionId)
            .Select(g => new { SubscriptionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SubscriptionId, x => x.Count, StringComparer.Ordinal, cancellationToken);

        return rows.Select(row =>
        {
            packagesById.TryGetValue(row.PackageId, out var pkg);
            appsById.TryGetValue(row.ApplicationId, out var appName);
            activeAllocationCounts.TryGetValue(row.Id, out var allocCount);
            return ToSubscriptionDto(row, pkg, appName, allocCount);
        }).ToArray();
    }

    public async Task<SubscriptionOperationResult> CreateAsync(CreateApplicationSubscriptionRequest request, string actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var application = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == request.ApplicationId, cancellationToken);
        if (application is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "APPLICATION_NOT_FOUND");
        }

        var package = await db.ApplicationPackages
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == request.PackageId && value.ApplicationId == request.ApplicationId, cancellationToken);
        if (package is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "PACKAGE_NOT_FOUND");
        }

        var existing = await db.ApplicationSubscriptions.AsNoTracking()
            .AnyAsync(value => value.ApplicationId == request.ApplicationId && value.TenantId == request.TenantId, cancellationToken);
        if (existing)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "SUBSCRIPTION_ALREADY_EXISTS");
        }

        var entitlementRows = await db.PackageFeatureEntitlements
            .AsNoTracking()
            .Where(value => value.PackageId == package.Id)
            .ToListAsync(cancellationToken);

        var entitlements = entitlementRows.Select(value => new
        {
            featureId = value.FeatureId,
            enabled = value.Enabled,
            inclusionStatus = value.InclusionStatus,
            limitValue = value.LimitValue,
            limitUnit = value.LimitUnit,
            addonPrice = value.AddonPrice,
            billingCycle = value.BillingCycle,
            displayValue = value.DisplayValue,
            capturedAt = DateTime.UtcNow
        }).ToArray();

        var billingPeriod = (request.BillingPeriod ?? "MONTHLY").Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;
        var licensedUserLimit = request.LicensedUserLimit ?? package.MaximumUsers;
        var agreedPrice = request.PriceAgreed ??
            (billingPeriod == "ANNUAL"
                ? package.AnnualPrice ?? (package.MonthlyPrice ?? package.Price ?? 0m) * 12m
                : package.MonthlyPrice ?? package.Price ?? 0m);

        var row = new ApplicationSubscription
        {
            Id = Guid.NewGuid().ToString(),
            ApplicationId = request.ApplicationId,
            TenantId = request.TenantId,
            PackageId = request.PackageId,
            SubscriptionStart = request.SubscriptionStart,
            SubscriptionEnd = request.SubscriptionEnd,
            LicensedUserLimit = licensedUserLimit,
            Status = request.Status ?? "ACTIVE",
            ExternalBillingReference = request.ExternalBillingReference,
            BillingPeriod = billingPeriod,
            PriceAgreed = agreedPrice,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? package.Currency : request.Currency,
            EntitlementsSnapshot = JsonSerializer.SerializeToElement(entitlements),
            PackagePublicationId = null,
            CreatedAt = now,
            UpdatedAt = now,
            SubscriberUserId = null,
            UserCount = null,
            RenewalDate = null,
            TrialEndsAt = null,
            PaymentStatus = "NOT_REQUIRED",
            ApprovalStatus = "NOT_REQUIRED",
            PricingBreakdown = null
        };

        db.ApplicationSubscriptions.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, row.ApplicationId, row.Id, "SUBSCRIPTION_CREATED", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "SUBSCRIPTION_ALREADY_EXISTS");
        }

        return new(ToSubscriptionDto(row, package, application.Name, 0), null);
    }

    public async Task<IReadOnlyCollection<ApplicationAllocationDto>> ListAllocationsAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationUserAllocations
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderByDescending(value => value.CreatedAt)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return Array.Empty<ApplicationAllocationDto>();

        var subIds = rows.Select(r => r.SubscriptionId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        var subsById = subIds.Length == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await db.ApplicationSubscriptions.AsNoTracking()
                .Where(s => subIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.PackageId, StringComparer.Ordinal, cancellationToken);

        var pkgIds = subsById.Values.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray();
        var pkgNamesById = pkgIds.Length == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await db.ApplicationPackages.AsNoTracking()
                .Where(p => pkgIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.PackageName, StringComparer.Ordinal, cancellationToken);

        return rows.Select(row =>
        {
            subsById.TryGetValue(row.SubscriptionId, out var packageId);
            string? packageName = null;
            if (!string.IsNullOrWhiteSpace(packageId))
                pkgNamesById.TryGetValue(packageId, out packageName);
            return ToAllocationDto(row, packageId, packageName);
        }).ToArray();
    }

    public async Task<AllocationOperationResult> CreateAllocationAsync(CreateApplicationAllocationRequest request, string actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var subscription = await db.ApplicationSubscriptions
            .SingleOrDefaultAsync(value => value.Id == request.SubscriptionId, cancellationToken);
        if (subscription is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "SUBSCRIPTION_NOT_FOUND");
        }
        if (subscription.ApplicationId != request.ApplicationId || subscription.TenantId != request.TenantId)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "SUBSCRIPTION_CONTEXT_MISMATCH");
        }
        if (subscription.Status != "ACTIVE")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "SUBSCRIPTION_NOT_ACTIVE");
        }

        var occupiedSeats = await db.ApplicationUserAllocations.CountAsync(value =>
            value.SubscriptionId == subscription.Id &&
            (value.AllocationStatus == "ACTIVE" || value.AllocationStatus == "SCHEDULED"), cancellationToken);
        if (subscription.LicensedUserLimit > 0 && occupiedSeats >= subscription.LicensedUserLimit)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "LICENSED_SEAT_LIMIT_EXCEEDED");
        }

        var duplicate = await db.ApplicationUserAllocations.AsNoTracking()
            .AnyAsync(value => value.UserId == request.UserId &&
                               value.ApplicationId == request.ApplicationId &&
                               value.TenantId == request.TenantId &&
                               (value.AllocationStatus == "ACTIVE" || value.AllocationStatus == "SCHEDULED"), cancellationToken);
        if (duplicate)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "USER_ALREADY_ALLOCATED");
        }

        var now = DateTime.UtcNow;
        var row = new ApplicationUserAllocation
        {
            Id = Guid.NewGuid().ToString(),
            ApplicationId = request.ApplicationId,
            SubscriptionId = subscription.Id,
            TenantId = request.TenantId,
            UserId = request.UserId,
            RoleId = request.RoleId,
            AllocationStart = request.AllocationStart,
            AllocationEnd = request.AllocationEnd,
            ApprovalStatus = "APPROVED",
            AllocationStatus = "ACTIVE",
            AllocatedBy = actorId,
            AllocatedAt = now,
            ApprovedBy = actorId,
            ApprovedAt = now,
            RevokedBy = null,
            RevokedAt = null,
            Remarks = null,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.ApplicationUserAllocations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, row.ApplicationId, row.Id, "USER_ALLOCATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToAllocationDto(row), null);
    }

    public async Task<AllocationOperationResult> RevokeAllocationAsync(string allocationId, string actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.ApplicationUserAllocations
            .SingleOrDefaultAsync(value => value.Id == allocationId, cancellationToken);
        if (row is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "ALLOCATION_NOT_FOUND");
        }
        if (row.AllocationStatus == "REVOKED")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "ALLOCATION_ALREADY_REVOKED");
        }

        var now = DateTime.UtcNow;
        row.AllocationStatus = "REVOKED";
        row.RevokedBy = actorId;
        row.RevokedAt = now;
        row.UpdatedAt = now;

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, row.ApplicationId, row.Id, "USER_ALLOCATION_REVOKED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToAllocationDto(row), null);
    }

    private async Task InsertAuditAsync(string actorId, string applicationId, string entityId, string action, CancellationToken cancellationToken)
    {
        var details = JsonSerializer.SerializeToElement(new { applicationId, entityId, action });
        db.CatalogAuditLogs.Add(new CatalogAuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TenantId = null,
            Action = action,
            EntityType = action.Contains("ALLOCATION") ? "APPLICATION_USER_ALLOCATION" : "APPLICATION_SUBSCRIPTION",
            EntityId = entityId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ApplicationSubscriptionDto ToSubscriptionDto(
        ApplicationSubscription value,
        ApplicationPackage? package = null,
        string? applicationName = null,
        int activeAllocationCount = 0) => new(
        value.Id, value.ApplicationId, value.TenantId, value.PackageId,
        value.SubscriptionStart, value.SubscriptionEnd, value.LicensedUserLimit,
        value.Status, value.ExternalBillingReference, value.BillingPeriod,
        value.PriceAgreed, value.Currency, value.SubscriberUserId, value.UserCount,
        value.RenewalDate, value.TrialEndsAt, value.PaymentStatus, value.ApprovalStatus,
        value.CreatedAt, value.UpdatedAt,
        TenantName: null,
        TenantCode: null,
        PackageCode: package?.PackageCode,
        PackageName: package?.PackageName,
        PackageTier: package?.Tier,
        ApplicationName: applicationName,
        ActiveAllocationCount: activeAllocationCount);

    private static ApplicationAllocationDto ToAllocationDto(
        ApplicationUserAllocation value,
        string? packageId = null,
        string? packageName = null) => new(
        value.Id, value.ApplicationId, value.SubscriptionId, value.TenantId,
        value.UserId, value.RoleId, value.AllocationStart, value.AllocationEnd,
        value.ApprovalStatus, value.AllocationStatus, value.AllocatedBy, value.AllocatedAt,
        value.ApprovedBy, value.ApprovedAt, value.RevokedBy, value.RevokedAt,
        value.Remarks, value.CreatedAt, value.UpdatedAt,
        PackageId: packageId,
        PackageName: packageName);
}
