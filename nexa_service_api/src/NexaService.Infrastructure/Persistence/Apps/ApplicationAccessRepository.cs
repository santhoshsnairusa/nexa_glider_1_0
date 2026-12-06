using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationAccessRepository : IApplicationAccessRepository
{
    private readonly AppsDbContext db;

    public ApplicationAccessRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<ApplicationAccessRequestDto>> ListAsync(string? status, CancellationToken cancellationToken)
    {
        var query = db.ApplicationAccessRequests.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(value => value.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderBy(value => value.RequestedAt).ToListAsync(cancellationToken);
        return rows.Select(ToRequestDto).ToArray();
    }

    public async Task<AccessRequestOperationResult> ApproveAsync(string requestId, string operatorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await db.ApplicationAccessRequests
            .SingleOrDefaultAsync(value => value.Id == requestId, cancellationToken);
        if (request is null || request.Status != "PENDING")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "ACCESS_REQUEST_RESOLVED");
        }

        var subscription = await db.ApplicationSubscriptions
            .SingleOrDefaultAsync(value => value.ApplicationId == request.ApplicationId && value.TenantId == request.TenantId, cancellationToken);
        if (subscription is null || subscription.Status != "ACTIVE")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "ACTIVE_SUBSCRIPTION_REQUIRED");
        }

        var occupiedSeats = await db.ApplicationUserAllocations.CountAsync(value =>
            value.SubscriptionId == subscription.Id &&
            (value.AllocationStatus == "ACTIVE" || value.AllocationStatus == "SCHEDULED"), cancellationToken);
        if (subscription.LicensedUserLimit > 0 && occupiedSeats >= subscription.LicensedUserLimit)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "LICENSED_SEAT_LIMIT_EXCEEDED");
        }

        var existing = await db.ApplicationUserAllocations
            .SingleOrDefaultAsync(value => value.ApplicationId == request.ApplicationId &&
                                           value.TenantId == request.TenantId &&
                                           value.UserId == request.UserId &&
                                           (value.AllocationStatus == "ACTIVE" || value.AllocationStatus == "SCHEDULED"), cancellationToken);

        var now = DateTime.UtcNow;
        if (existing is null)
        {
            db.ApplicationUserAllocations.Add(new ApplicationUserAllocation
            {
                Id = Guid.NewGuid().ToString(),
                ApplicationId = request.ApplicationId,
                SubscriptionId = subscription.Id,
                TenantId = request.TenantId,
                UserId = request.UserId,
                RoleId = request.RequestedRole,
                AllocationStart = request.RequestedStart,
                AllocationEnd = request.RequestedEnd,
                ApprovalStatus = "APPROVED",
                AllocationStatus = "ACTIVE",
                AllocatedBy = operatorId,
                AllocatedAt = now,
                ApprovedBy = operatorId,
                ApprovedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        request.Status = "APPROVED";
        request.ReviewedBy = operatorId;
        request.ReviewedAt = now;
        request.ReviewNotes = "Approved via centralized access workflow.";

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(operatorId, request.ApplicationId, request.Id, "ACCESS_REQUEST_APPROVED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToRequestDto(request), null);
    }

    public async Task<AccessRequestOperationResult> RejectAsync(string requestId, string operatorId, string? reviewNotes, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var request = await db.ApplicationAccessRequests
            .SingleOrDefaultAsync(value => value.Id == requestId, cancellationToken);
        if (request is null || request.Status != "PENDING")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "ACCESS_REQUEST_RESOLVED");
        }

        var now = DateTime.UtcNow;
        request.Status = "REJECTED";
        request.ReviewedBy = operatorId;
        request.ReviewedAt = now;
        request.ReviewNotes = string.IsNullOrWhiteSpace(reviewNotes) ? "Rejected via centralized access workflow." : reviewNotes.Trim();

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(operatorId, request.ApplicationId, request.Id, "ACCESS_REQUEST_REJECTED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToRequestDto(request), null);
    }

    public async Task<AccessValidationResult> ValidateAccessAsync(string userId, string applicationCode, string tenantId, CancellationToken cancellationToken)
    {
        var application = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Code == applicationCode, cancellationToken);
        if (application is null)
            return new(false, "APP_NOT_FOUND", "The requested application is invalid.", null, null, Array.Empty<string>(), null);
        if (application.Status != "ACTIVE")
            return new(false, "APP_NOT_ACTIVE", "This application is currently suspended or inactive.", applicationCode, null, Array.Empty<string>(), null);

        var subscription = await db.ApplicationSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == application.Id && value.TenantId == tenantId, cancellationToken);
        if (subscription is null)
            return new(false, "NO_SUBSCRIPTION", "Tenant does not have a subscription for this application.", applicationCode, null, Array.Empty<string>(), null);
        if (subscription.Status != "ACTIVE")
            return new(false, "SUBSCRIPTION_INACTIVE", "The tenant subscription is not actively permitted.", applicationCode, null, Array.Empty<string>(), null);

        var now = DateTime.UtcNow;
        if (subscription.SubscriptionEnd.HasValue && subscription.SubscriptionEnd.Value < now)
            return new(false, "SUBSCRIPTION_EXPIRED", "The tenant subscription has expired.", applicationCode, null, Array.Empty<string>(), null);

        var allocation = await db.ApplicationUserAllocations.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == application.Id &&
                                           value.SubscriptionId == subscription.Id &&
                                           value.UserId == userId &&
                                           value.ApprovalStatus == "APPROVED" &&
                                           value.AllocationStatus == "ACTIVE", cancellationToken);
        if (allocation is null)
            return new(false, "ACCESS_DENIED", "User does not possess runtime access for this tenant application.", applicationCode, null, Array.Empty<string>(), null);
        if (allocation.AllocationStart > now)
            return new(false, "ACCESS_NOT_YET_VALID", "User allocation is not yet active.", applicationCode, allocation.RoleId ?? "STANDARD_USER", Array.Empty<string>(), allocation.AllocationEnd);
        if (allocation.AllocationEnd.HasValue && allocation.AllocationEnd.Value < now)
            return new(false, "ACCESS_EXPIRED", "Application access has expired.", applicationCode, allocation.RoleId ?? "STANDARD_USER", Array.Empty<string>(), allocation.AllocationEnd);

        return new(true, null, null, applicationCode, allocation.RoleId ?? "STANDARD_USER", Array.Empty<string>(), allocation.AllocationEnd);
    }

    public async Task<EntitlementCheckResult> CheckEntitlementAsync(EntitlementCheckRequest request, CancellationToken cancellationToken)
    {
        var application = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Code == request.ApplicationCode, cancellationToken);
        if (application is null)
            return Denied(request.FeatureCode, "APP_NOT_FOUND", "Application not found.");
        if (application.Status != "ACTIVE")
            return Denied(request.FeatureCode, "APP_NOT_ACTIVE", "Application is currently inactive.");

        var subscription = await db.ApplicationSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == application.Id && value.TenantId == request.TenantId, cancellationToken);
        if (subscription is null)
            return Denied(request.FeatureCode, "NO_SUBSCRIPTION", "Tenant has no subscription for this application.");
        if (subscription.Status != "ACTIVE")
            return Denied(request.FeatureCode, "SUBSCRIPTION_INACTIVE", "Tenant subscription is inactive.");

        var now = DateTime.UtcNow;
        if (subscription.SubscriptionEnd.HasValue && subscription.SubscriptionEnd.Value < now)
            return Denied(request.FeatureCode, "SUBSCRIPTION_EXPIRED", "Tenant subscription has expired.");

        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            var allocation = await db.ApplicationUserAllocations.AsNoTracking()
                .SingleOrDefaultAsync(value => value.ApplicationId == application.Id &&
                                               value.SubscriptionId == subscription.Id &&
                                               value.UserId == request.UserId &&
                                               value.ApprovalStatus == "APPROVED" &&
                                               value.AllocationStatus == "ACTIVE", cancellationToken);
            if (allocation is null)
                return Denied(request.FeatureCode, "USER_NOT_ALLOCATED", "User is not allocated under this subscription.");
            if (allocation.AllocationStart > now)
                return Denied(request.FeatureCode, "ALLOCATION_FUTURE", "User allocation is not yet active.");
            if (allocation.AllocationEnd.HasValue && allocation.AllocationEnd.Value < now)
                return Denied(request.FeatureCode, "ALLOCATION_EXPIRED", "User allocation has expired.");
        }

        var feature = await db.ApplicationFeatures.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == application.Id && value.FeatureCode == request.FeatureCode, cancellationToken);
        if (feature is null)
            return Denied(request.FeatureCode, "FEATURE_NOT_FOUND", "Feature not found for this application.");
        if (!feature.IsActive)
            return Denied(feature.FeatureCode, "FEATURE_INACTIVE", "Feature is currently inactive.");

        var snapshotEntitlement = ResolveSnapshotEntitlement(subscription.EntitlementsSnapshot, feature.Id, feature.FeatureCode);
        PackageFeatureEntitlement? liveEntitlement = null;
        if (snapshotEntitlement is null)
        {
            liveEntitlement = await db.PackageFeatureEntitlements.AsNoTracking()
                .SingleOrDefaultAsync(value => value.PackageId == subscription.PackageId && value.FeatureId == feature.Id, cancellationToken);
        }

        var enabled = snapshotEntitlement?.Enabled ?? liveEntitlement?.Enabled;
        var limitValue = snapshotEntitlement?.LimitValue ?? liveEntitlement?.LimitValue;
        var limitUnit = snapshotEntitlement?.LimitUnit ?? liveEntitlement?.LimitUnit;
        var displayValue = snapshotEntitlement?.DisplayValue ?? liveEntitlement?.DisplayValue;

        if (enabled != true)
        {
            return new(false, feature.FeatureCode, feature.FeatureName, feature.FeatureType,
                null, 0, null, limitUnit, displayValue, "FEATURE_NOT_INCLUDED",
                "Feature is not included in the subscription package.");
        }

        var metered = feature.FeatureType is "NUMERIC_LIMIT" or "STORAGE_LIMIT" or "USER_LIMIT";
        if (!metered || !limitValue.HasValue || limitValue.Value <= 0)
        {
            return new(true, feature.FeatureCode, feature.FeatureName, feature.FeatureType,
                null, 0, null, limitUnit ?? "UNLIMITED", displayValue ?? "Included", null, null);
        }

        var limit = limitValue.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var usage = await db.SubscriptionFeatureUsages
            .SingleOrDefaultAsync(value => value.SubscriptionId == subscription.Id && value.FeatureCode == feature.FeatureCode, cancellationToken);

        if (usage is null)
        {
            usage = new SubscriptionFeatureUsage
            {
                Id = Guid.NewGuid().ToString(),
                SubscriptionId = subscription.Id,
                FeatureCode = feature.FeatureCode,
                UsedCount = 0,
                PeriodStart = now,
                PeriodEnd = null,
                UpdatedAt = now
            };
        }

        if (!request.IncrementUsage)
        {
            await transaction.RollbackAsync(cancellationToken);
            var readRemaining = Math.Max(0m, limit - usage.UsedCount);
            var readAllowed = usage.UsedCount < limit;
            return new(readAllowed, feature.FeatureCode, feature.FeatureName, feature.FeatureType,
                limit, usage.UsedCount, readRemaining, limitUnit ?? "COUNT", displayValue,
                readAllowed ? null : "QUOTA_EXCEEDED", readAllowed ? null : "Usage limit reached for feature.");
        }

        if (usage.UsedCount + request.UsageAmount > limit)
        {
            await transaction.RollbackAsync(cancellationToken);
            var remaining = Math.Max(0m, limit - usage.UsedCount);
            return new(false, feature.FeatureCode, feature.FeatureName, feature.FeatureType,
                limit, usage.UsedCount, remaining, limitUnit ?? "COUNT", displayValue,
                "QUOTA_EXCEEDED", "Usage quota exceeded for feature.");
        }

        if (await db.Entry(usage).GetDatabaseValuesAsync(cancellationToken) is null)
            db.SubscriptionFeatureUsages.Add(usage);

        usage.UsedCount += request.UsageAmount;
        usage.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var remainingAfter = Math.Max(0m, limit - usage.UsedCount);
        return new(true, feature.FeatureCode, feature.FeatureName, feature.FeatureType,
            limit, usage.UsedCount, remainingAfter, limitUnit ?? "COUNT", displayValue, null, null);
    }

    private static EntitlementSnapshotValue? ResolveSnapshotEntitlement(JsonElement? snapshot, string featureId, string featureCode)
    {
        if (!snapshot.HasValue || snapshot.Value.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var item in snapshot.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var snapshotFeatureId = item.TryGetProperty("featureId", out var id) ? id.GetString() : null;
            var snapshotFeatureCode = item.TryGetProperty("featureCode", out var code) ? code.GetString() : null;
            if (!string.Equals(snapshotFeatureId, featureId, StringComparison.Ordinal) &&
                !string.Equals(snapshotFeatureCode, featureCode, StringComparison.OrdinalIgnoreCase))
                continue;

            var enabled = item.TryGetProperty("enabled", out var enabledElement) && enabledElement.ValueKind == JsonValueKind.True;
            decimal? limitValue = null;
            if (item.TryGetProperty("limitValue", out var limitElement) &&
                limitElement.ValueKind is JsonValueKind.Number or JsonValueKind.String &&
                decimal.TryParse(limitElement.ToString(), out var parsedLimit))
                limitValue = parsedLimit;

            var limitUnit = item.TryGetProperty("limitUnit", out var unit) ? unit.GetString() : null;
            var displayValue = item.TryGetProperty("displayValue", out var display) ? display.GetString() : null;
            return new EntitlementSnapshotValue(enabled, limitValue, limitUnit, displayValue);
        }

        return null;
    }

    private sealed record EntitlementSnapshotValue(bool Enabled, decimal? LimitValue, string? LimitUnit, string? DisplayValue);

    private static EntitlementCheckResult Denied(string featureCode, string reasonCode, string message) =>
        new(false, featureCode, null, null, null, 0, null, null, null, reasonCode, message);

    private async Task InsertAuditAsync(string actorId, string applicationId, string entityId, string action, CancellationToken cancellationToken)
    {
        db.CatalogAuditLogs.Add(new CatalogAuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TenantId = null,
            Action = action,
            EntityType = "APPLICATION_ACCESS_REQUEST",
            EntityId = entityId,
            Details = JsonSerializer.SerializeToElement(new { applicationId, entityId, action }),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ApplicationAccessRequestDto ToRequestDto(ApplicationAccessRequest value) => new(
        value.Id, value.ApplicationId, value.TenantId, value.UserId,
        value.RequestedRole, value.RequestedStart, value.RequestedEnd,
        value.Status, value.RequestedAt, value.ReviewedBy, value.ReviewedAt, value.ReviewNotes);
}
