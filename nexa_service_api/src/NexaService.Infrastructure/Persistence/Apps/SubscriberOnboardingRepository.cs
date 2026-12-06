using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class SubscriberOnboardingRepository : ISubscriberOnboardingRepository
{
    private readonly AppsDbContext db;

    public SubscriberOnboardingRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken)
    {
        var apps = await db.Applications.AsNoTracking()
            .Where(item => item.Status == "ACTIVE" || item.Status == "PUBLISHED")
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);

        var appIds = apps.Select(item => item.Id).ToArray();
        var packages = await db.ApplicationPackages.AsNoTracking()
            .Where(item => appIds.Contains(item.ApplicationId) && item.Status == "ACTIVE")
            .OrderBy(item => item.DisplayOrder)
            .ThenBy(item => item.PackageName)
            .ToListAsync(cancellationToken);

        var packagesByApp = packages
            .GroupBy(item => item.ApplicationId, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<EligiblePackageOptionDto>)group.Select(pkg => new EligiblePackageOptionDto(
                    pkg.Id,
                    pkg.PackageCode,
                    pkg.PackageName,
                    pkg.Tier,
                    pkg.MinimumUsers,
                    pkg.MaximumUsers,
                    pkg.MonthlyPrice,
                    pkg.Currency)).ToArray(),
                StringComparer.Ordinal);

        return apps.Select(app => new EligibleApplicationDto(
            app.Id,
            app.Code,
            app.Name,
            app.ShortDescription ?? app.Description,
            app.Logo,
            app.Status,
            packagesByApp.TryGetValue(app.Id, out var pkgList) ? pkgList : Array.Empty<EligiblePackageOptionDto>())).ToArray();
    }

    public async Task<IReadOnlyCollection<SubscriberDto>> ListSubscribersAsync(string? ownerUserId, string? status, CancellationToken cancellationToken)
    {
        var query = db.Subscribers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(ownerUserId))
            query = query.Where(item => item.OwnerUserId == ownerUserId);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(item => item.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(ToSubscriberDto).ToArray();
    }

    public async Task<SubscriberDto?> GetSubscriberByIdAsync(string subscriberId, CancellationToken cancellationToken)
    {
        var row = await db.Subscribers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == subscriberId, cancellationToken);
        return row is null ? null : ToSubscriberDto(row);
    }

    public async Task<OnboardingOperationResult<SubscriberDto>> CreateSubscriberAsync(
        string ownerUserId,
        string subscriberType,
        string displayName,
        string? organizationName,
        string contactEmail,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var duplicate = await db.Subscribers.AsNoTracking()
                .AnyAsync(item => item.OwnerUserId == ownerUserId &&
                                  item.SubscriberType == subscriberType &&
                                  (item.Status == "PENDING" || item.Status == "ACTIVE"), cancellationToken);
            if (duplicate)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "DUPLICATE_SUBSCRIBER", "An active or pending subscriber registration of this type already exists for your account.");
            }

            var now = NowUnspecified();
            var subscriber = new Subscriber
            {
                Id = Guid.NewGuid().ToString(),
                OwnerUserId = ownerUserId,
                SubscriberType = subscriberType,
                DisplayName = displayName,
                OrganizationName = organizationName,
                ContactEmail = contactEmail,
                Status = "PENDING",
                CreatedBy = ownerUserId,
                UpdatedBy = ownerUserId,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Subscribers.Add(subscriber);
            db.ApprovalHistories.Add(new ApprovalHistory
            {
                Id = Guid.NewGuid(),
                EntityType = "SUBSCRIBER",
                EntityId = subscriber.Id,
                Action = "SUBMITTED",
                PreviousStatus = null,
                NewStatus = "PENDING",
                ActorUserId = ownerUserId,
                Comments = "Subscriber registration submitted.",
                CreatedAt = now
            });

            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(ownerUserId, null, "SUBSCRIBER", subscriber.Id, "SUBSCRIBER_REGISTERED", new
            {
                subscriber.SubscriberType,
                subscriber.DisplayName,
                subscriber.OrganizationName
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(ToSubscriberDto(subscriber), null);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            return new(null, "DUPLICATE_SUBSCRIBER", "An active or pending subscriber registration of this type already exists.");
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(
        string subscriberId,
        bool approve,
        string actorId,
        string? comments,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var subscriber = await db.Subscribers.SingleOrDefaultAsync(item => item.Id == subscriberId, cancellationToken);
            if (subscriber is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "SUBSCRIBER_NOT_FOUND", "Subscriber not found.");
            }

            if (!string.Equals(subscriber.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ALREADY_PROCESSED", "Subscriber registration has already been processed.");
            }

            var now = NowUnspecified();
            var previousStatus = subscriber.Status;
            var newStatus = approve ? "ACTIVE" : "REJECTED";
            subscriber.Status = newStatus;
            subscriber.ReviewedBy = actorId;
            subscriber.ReviewedAt = now;
            subscriber.ReviewNotes = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
            subscriber.UpdatedBy = actorId;
            subscriber.UpdatedAt = now;

            db.ApprovalHistories.Add(new ApprovalHistory
            {
                Id = Guid.NewGuid(),
                EntityType = "SUBSCRIBER",
                EntityId = subscriber.Id,
                Action = approve ? "APPROVED" : "REJECTED",
                PreviousStatus = previousStatus,
                NewStatus = newStatus,
                ActorUserId = actorId,
                Comments = subscriber.ReviewNotes,
                CreatedAt = now
            });

            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, null, "SUBSCRIBER", subscriber.Id, approve ? "SUBSCRIBER_APPROVED" : "SUBSCRIBER_REJECTED", new
            {
                previousStatus,
                newStatus,
                comments = subscriber.ReviewNotes
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(ToSubscriberDto(subscriber), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task RecordApprovalHistoryAsync(
        string entityType,
        string entityId,
        string? tenantId,
        string? applicationId,
        string action,
        string? previousStatus,
        string newStatus,
        string actorUserId,
        string? comments,
        CancellationToken cancellationToken)
    {
        var now = NowUnspecified();
        db.ApprovalHistories.Add(new ApprovalHistory
        {
            Id = Guid.NewGuid(),
            EntityType = entityType,
            EntityId = entityId,
            TenantId = tenantId,
            ApplicationId = applicationId,
            Action = action,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ActorUserId = actorUserId,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<ApprovalHistoryDto>> ListApprovalHistoryAsync(
        string? entityType,
        string? entityId,
        string? tenantId,
        int limit,
        CancellationToken cancellationToken)
    {
        var query = db.ApprovalHistories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(item => item.EntityType == entityType.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(entityId))
            query = query.Where(item => item.EntityId == entityId.Trim());
        if (!string.IsNullOrWhiteSpace(tenantId))
            query = query.Where(item => item.TenantId == tenantId.Trim());

        var rows = await query
            .OrderByDescending(item => item.CreatedAt)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);

        return rows.Select(item => new ApprovalHistoryDto(
            item.Id,
            item.EntityType,
            item.EntityId,
            item.TenantId,
            item.ApplicationId,
            item.Action,
            item.PreviousStatus,
            item.NewStatus,
            item.ActorUserId,
            null,
            item.Comments,
            item.CreatedAt)).ToArray();
    }

    public async Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitApplicationRequestsAsync(
        string tenantId,
        string subscriberOwnerUserId,
        IReadOnlyCollection<ApplicationSelectionRequest> applications,
        string actorId,
        CancellationToken cancellationToken)
    {
        var distinctSelections = applications
            .Where(item => !string.IsNullOrWhiteSpace(item.ApplicationId))
            .GroupBy(item => item.ApplicationId.Trim(), StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();

        if (distinctSelections.Length == 0)
            return new(null, "APPLICATIONS_REQUIRED", "Select at least one eligible application.");

        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var appIds = distinctSelections.Select(item => item.ApplicationId.Trim()).ToArray();
            var eligibleApps = await db.Applications.AsNoTracking()
                .Where(item => appIds.Contains(item.Id) && (item.Status == "ACTIVE" || item.Status == "PUBLISHED"))
                .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

            if (eligibleApps.Count != appIds.Length)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "APPLICATION_NOT_ELIGIBLE", "One or more selected applications are not active or eligible.");
            }

            var packagesByApp = (await db.ApplicationPackages.AsNoTracking()
                .Where(item => appIds.Contains(item.ApplicationId) && item.Status == "ACTIVE")
                .OrderBy(item => item.DisplayOrder)
                .ToListAsync(cancellationToken))
                .GroupBy(item => item.ApplicationId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

            var existingPendingRequests = await db.ApplicationAccessRequests.AsNoTracking()
                .Where(item => item.TenantId == tenantId && appIds.Contains(item.ApplicationId) && item.UserId == subscriberOwnerUserId && item.Status == "PENDING")
                .Select(item => item.ApplicationId)
                .ToListAsync(cancellationToken);
            if (existingPendingRequests.Count > 0)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "DUPLICATE_APPLICATION_REQUEST", "A pending access request already exists for one or more selected applications.");
            }

            var existingSubscriptions = await db.ApplicationSubscriptions
                .Where(item => item.TenantId == tenantId && appIds.Contains(item.ApplicationId))
                .ToDictionaryAsync(item => item.ApplicationId, StringComparer.Ordinal, cancellationToken);

            var nowUnspecified = NowUnspecified();
            var createdRequests = new List<PendingApplicationAccessRequestDto>(distinctSelections.Length);

            foreach (var selection in distinctSelections)
            {
                var appId = selection.ApplicationId.Trim();
                var app = eligibleApps[appId];
                packagesByApp.TryGetValue(appId, out var appPackages);

                ApplicationPackage? selectedPackage = null;
                if (!string.IsNullOrWhiteSpace(selection.PackageId))
                {
                    selectedPackage = appPackages?.FirstOrDefault(pkg => pkg.Id == selection.PackageId.Trim());
                    if (selectedPackage is null)
                    {
                        if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                        return new(null, "PACKAGE_NOT_FOUND", $"Selected package was not found for application {app.Name}.");
                    }
                }
                else
                {
                    selectedPackage = appPackages?.FirstOrDefault(pkg => pkg.Id == app.DefaultPackageId) ?? appPackages?.FirstOrDefault();
                }

                var billingCycle = string.Equals(selection.BillingCycle?.Trim(), "YEARLY", StringComparison.OrdinalIgnoreCase)
                    ? "YEARLY"
                    : "MONTHLY";

                if (selectedPackage is not null)
                {
                    if ((selectedPackage.EffectiveFrom.HasValue && selectedPackage.EffectiveFrom.Value > nowUnspecified) ||
                        (selectedPackage.EffectiveUntil.HasValue && selectedPackage.EffectiveUntil.Value < nowUnspecified))
                    {
                        if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                        return new(null, "PACKAGE_UNAVAILABLE", $"Selected package {selectedPackage.PackageName} is no longer available.");
                    }

                    var minSeats = Math.Max(1, Math.Max(selectedPackage.MinimumUsers, selectedPackage.MinimumSeats));
                    if (selection.RequestedSeats.HasValue)
                    {
                        if (selection.RequestedSeats.Value < minSeats)
                        {
                            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                            return new(null, "INVALID_SEAT_COUNT", $"Requested seats must be at least {minSeats} for package {selectedPackage.PackageName}.");
                        }
                        if (selectedPackage.MaximumUsers > 0 && selection.RequestedSeats.Value > selectedPackage.MaximumUsers)
                        {
                            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                            return new(null, "INVALID_SEAT_COUNT", $"Requested seats exceed the package limit ({selectedPackage.MaximumUsers}).");
                        }
                    }

                    var isCustom = selectedPackage.PricingModel is "CUSTOM" or "CUSTOM_QUOTE";
                    var serverPrice = isCustom
                        ? (decimal?)null
                        : billingCycle == "YEARLY"
                            ? selectedPackage.AnnualPrice
                            : (selectedPackage.MonthlyPrice ?? selectedPackage.Price);
                    var serverCurrency = selectedPackage.Currency ?? "USD";

                    if (billingCycle == "YEARLY" && !isCustom && !selectedPackage.AnnualPrice.HasValue)
                    {
                        if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                        return new(null, "UNSUPPORTED_BILLING_CYCLE", $"Annual billing is not configured for package {selectedPackage.PackageName}.");
                    }

                    if (selection.ExpectedPrice.HasValue && serverPrice.HasValue &&
                        (selection.ExpectedPrice.Value != serverPrice.Value ||
                         (!string.IsNullOrWhiteSpace(selection.ExpectedCurrency) &&
                          !string.Equals(selection.ExpectedCurrency.Trim(), serverCurrency, StringComparison.OrdinalIgnoreCase))))
                    {
                        if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                        return new(null, "PRICE_CHANGED", $"Pricing for {selectedPackage.PackageName} has been updated to {serverCurrency} {serverPrice.Value:0.00} ({billingCycle}). Please review and confirm.");
                    }
                }

                var resolvedPrice = selectedPackage is null
                    ? 0m
                    : (selectedPackage.PricingModel is "CUSTOM" or "CUSTOM_QUOTE"
                        ? 0m
                        : (billingCycle == "YEARLY"
                            ? (selectedPackage.AnnualPrice ?? 0m)
                            : (selectedPackage.MonthlyPrice ?? selectedPackage.Price ?? 0m)));
                var resolvedCurrency = selectedPackage?.Currency ?? "USD";
                var resolvedPaymentStatus = resolvedPrice > 0m ? "PENDING" : "NOT_REQUIRED";

                if (existingSubscriptions.TryGetValue(appId, out var existingSub))
                {
                    if (existingSub.Status == "ACTIVE" && existingSub.ApprovalStatus is "APPROVED" or "NOT_REQUIRED")
                    {
                        if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                        return new(null, "SUBSCRIPTION_ALREADY_ACTIVE", $"Tenant already has an active subscription for {app.Name}.");
                    }
                    if (selectedPackage is not null)
                    {
                        existingSub.PackageId = selectedPackage.Id;
                        existingSub.LicensedUserLimit = selectedPackage.MaximumUsers;
                        existingSub.BillingPeriod = billingCycle;
                        existingSub.PriceAgreed = resolvedPrice;
                        existingSub.Currency = resolvedCurrency;
                        existingSub.PaymentStatus = resolvedPaymentStatus;
                    }
                    existingSub.UserCount = selection.RequestedSeats ?? existingSub.UserCount;
                    existingSub.Status = "PENDING";
                    existingSub.ApprovalStatus = "PENDING";
                    existingSub.SubscriberUserId = subscriberOwnerUserId;
                    existingSub.UpdatedAt = nowUnspecified;
                }
                else if (selectedPackage is not null)
                {
                    var sub = new ApplicationSubscription
                    {
                        Id = Guid.NewGuid().ToString(),
                        ApplicationId = appId,
                        TenantId = tenantId,
                        PackageId = selectedPackage.Id,
                        SubscriptionStart = nowUnspecified,
                        SubscriptionEnd = selection.RequestedEnd?.ToUniversalTime(),
                        LicensedUserLimit = selectedPackage.MaximumUsers,
                        UserCount = selection.RequestedSeats,
                        Status = "PENDING",
                        BillingPeriod = billingCycle,
                        PriceAgreed = resolvedPrice,
                        Currency = resolvedCurrency,
                        SubscriberUserId = subscriberOwnerUserId,
                        PaymentStatus = resolvedPaymentStatus,
                        ApprovalStatus = "PENDING",
                        CreatedAt = nowUnspecified,
                        UpdatedAt = nowUnspecified
                    };
                    db.ApplicationSubscriptions.Add(sub);
                }

                // Never allow subscriber submission to self-elevate to application-admin role
                var safeRequestedRole = string.IsNullOrWhiteSpace(selection.RequestedRole) ||
                                        selection.RequestedRole.Trim().Equals("APPLICATION_ADMIN", StringComparison.OrdinalIgnoreCase) ||
                                        selection.RequestedRole.Trim().Equals("NEXA_APPS_ADMIN", StringComparison.OrdinalIgnoreCase)
                    ? "TENANT_OWNER"
                    : selection.RequestedRole.Trim().ToUpperInvariant();

                var req = new ApplicationAccessRequest
                {
                    Id = Guid.NewGuid().ToString(),
                    ApplicationId = appId,
                    TenantId = tenantId,
                    UserId = subscriberOwnerUserId,
                    RequestedRole = safeRequestedRole,
                    RequestedStart = nowUnspecified,
                    RequestedEnd = selection.RequestedEnd?.ToUniversalTime(),
                    Status = "PENDING",
                    RequestedAt = nowUnspecified
                };
                db.ApplicationAccessRequests.Add(req);
                var noteParts = new List<string>();
                noteParts.Add(selectedPackage is null
                    ? "Application access requested."
                    : $"Subscription requested for {selectedPackage.PackageName} ({billingCycle}, {resolvedCurrency} {resolvedPrice:0.00}).");
                if (selection.RequestedSeats.HasValue)
                    noteParts.Add($"Seats: {selection.RequestedSeats.Value}.");
                if (!string.IsNullOrWhiteSpace(selection.ContactName) || !string.IsNullOrWhiteSpace(selection.ContactEmail))
                    noteParts.Add($"Contact: {selection.ContactName?.Trim()} <{selection.ContactEmail?.Trim()}>.");
                if (!string.IsNullOrWhiteSpace(selection.Notes))
                    noteParts.Add($"Notes: {selection.Notes.Trim()}");

                var submittedMessage = string.Join(" ", noteParts);

                db.ApprovalHistories.Add(new ApprovalHistory
                {
                    Id = Guid.NewGuid(),
                    EntityType = "APPLICATION_ACCESS_REQUEST",
                    EntityId = req.Id,
                    TenantId = tenantId,
                    ApplicationId = appId,
                    Action = "SUBMITTED",
                    PreviousStatus = null,
                    NewStatus = "PENDING",
                    ActorUserId = actorId,
                    Comments = submittedMessage,
                    CreatedAt = nowUnspecified
                });

                createdRequests.Add(new PendingApplicationAccessRequestDto(
                    req.Id,
                    app.Id,
                    app.Code,
                    app.Name,
                    tenantId,
                    null,
                    subscriberOwnerUserId,
                    null,
                    null,
                    selectedPackage?.Id,
                    selectedPackage?.PackageName,
                    req.RequestedRole,
                    req.RequestedStart,
                    req.RequestedEnd,
                    req.Status,
                    req.RequestedAt,
                    null,
                    null,
                    null,
                    submittedMessage));
            }

            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(createdRequests, null);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            return new(null, "DUPLICATE_APPLICATION_REQUEST", "A pending access request already exists for this application.");
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> ListApplicationRequestsAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        var query = db.ApplicationAccessRequests.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(item => item.Status == status.Trim().ToUpperInvariant());

        var rows = await query.OrderByDescending(item => item.RequestedAt).ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return Array.Empty<PendingApplicationAccessRequestDto>();

        var appIds = rows.Select(item => item.ApplicationId).Distinct(StringComparer.Ordinal).ToArray();
        var tenantIds = rows.Select(item => item.TenantId).Distinct(StringComparer.Ordinal).ToArray();

        var apps = await db.Applications.AsNoTracking()
            .Where(item => appIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

        var subs = await db.ApplicationSubscriptions.AsNoTracking()
            .Where(item => appIds.Contains(item.ApplicationId) && tenantIds.Contains(item.TenantId))
            .ToListAsync(cancellationToken);

        var packageIds = subs.Select(item => item.PackageId).Distinct(StringComparer.Ordinal).ToArray();
        var packages = await db.ApplicationPackages.AsNoTracking()
            .Where(item => packageIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

        var subByKey = subs.ToDictionary(item => $"{item.TenantId}:{item.ApplicationId}", StringComparer.Ordinal);
        var requestIds = rows.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        var submittedMessages = await db.ApprovalHistories.AsNoTracking()
            .Where(h => h.EntityType == "APPLICATION_ACCESS_REQUEST"
                        && requestIds.Contains(h.EntityId)
                        && h.Action == "SUBMITTED"
                        && h.Comments != null)
            .OrderByDescending(h => h.CreatedAt)
            .ToListAsync(cancellationToken);
        var messageByRequestId = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in submittedMessages)
        {
            if (!string.IsNullOrWhiteSpace(entry.Comments) && !messageByRequestId.ContainsKey(entry.EntityId))
                messageByRequestId[entry.EntityId] = entry.Comments.Trim();
        }

        return rows.Select(row =>
        {
            apps.TryGetValue(row.ApplicationId, out var app);
            subByKey.TryGetValue($"{row.TenantId}:{row.ApplicationId}", out var sub);
            ApplicationPackage? pkg = null;
            if (sub is not null) packages.TryGetValue(sub.PackageId, out pkg);
            messageByRequestId.TryGetValue(row.Id, out var requestMessage);

            return new PendingApplicationAccessRequestDto(
                row.Id,
                row.ApplicationId,
                app?.Code,
                app?.Name,
                row.TenantId,
                null,
                row.UserId,
                null,
                null,
                pkg?.Id,
                pkg?.PackageName,
                row.RequestedRole,
                row.RequestedStart,
                row.RequestedEnd,
                row.Status,
                row.RequestedAt,
                row.ReviewedBy,
                row.ReviewedAt,
                row.ReviewNotes,
                requestMessage);
        }).ToArray();
    }

    public async Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(
        string requestId,
        string? tenantOwnerUserId,
        bool isTenantActive,
        string actorId,
        string? comments,
        CancellationToken cancellationToken)
    {
        if (!isTenantActive)
            return new(null, "TENANT_NOT_ACTIVE", "Tenant must be approved and active before approving application access.");

        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var request = await db.ApplicationAccessRequests
                .SingleOrDefaultAsync(item => item.Id == requestId, cancellationToken);
            if (request is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ACCESS_REQUEST_NOT_FOUND", "Application access request not found.");
            }
            if (!string.Equals(request.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ALREADY_PROCESSED", "Application access request has already been processed.");
            }

            var app = await db.Applications.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == request.ApplicationId, cancellationToken);
            if (app is null || app.Status is not "ACTIVE" and not "PUBLISHED")
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "APPLICATION_NOT_ACTIVE", "Application must be active to approve access.");
            }

            var nowUnspecified = NowUnspecified();
            var nowUtc = DateTime.UtcNow;

            var subscription = await db.ApplicationSubscriptions
                .SingleOrDefaultAsync(item => item.ApplicationId == request.ApplicationId && item.TenantId == request.TenantId, cancellationToken);

            ApplicationPackage? package = null;
            if (subscription is not null)
            {
                package = await db.ApplicationPackages.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == subscription.PackageId, cancellationToken);
            }
            else
            {
                package = await db.ApplicationPackages.AsNoTracking()
                    .Where(item => item.ApplicationId == request.ApplicationId && item.Status == "ACTIVE")
                    .OrderBy(item => item.DisplayOrder)
                    .FirstOrDefaultAsync(cancellationToken);

                if (package is null)
                {
                    if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                    return new(null, "ACTIVE_SUBSCRIPTION_REQUIRED", "An active package or subscription is required before approving access.");
                }

                subscription = new ApplicationSubscription
                {
                    Id = Guid.NewGuid().ToString(),
                    ApplicationId = request.ApplicationId,
                    TenantId = request.TenantId,
                    PackageId = package.Id,
                    SubscriptionStart = nowUnspecified,
                    SubscriptionEnd = request.RequestedEnd,
                    LicensedUserLimit = package.MaximumUsers,
                    Status = "ACTIVE",
                    BillingPeriod = package.BillingCycle,
                    PriceAgreed = package.MonthlyPrice ?? package.Price ?? 0m,
                    Currency = package.Currency ?? "USD",
                    SubscriberUserId = tenantOwnerUserId ?? request.UserId,
                    PaymentStatus = "NOT_REQUIRED",
                    ApprovalStatus = "APPROVED",
                    CreatedAt = nowUnspecified,
                    UpdatedAt = nowUnspecified
                };
                db.ApplicationSubscriptions.Add(subscription);
            }

            if (subscription.SubscriptionEnd.HasValue && subscription.SubscriptionEnd.Value < nowUnspecified)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "SUBSCRIPTION_EXPIRED", "Cannot approve access for an expired subscription.");
            }

            if (package is not null && package.MaximumUsers > 0 && subscription.LicensedUserLimit > package.MaximumUsers)
                subscription.LicensedUserLimit = package.MaximumUsers;

            if (subscription.Status == "PENDING" || subscription.ApprovalStatus == "PENDING")
            {
                subscription.Status = "ACTIVE";
                subscription.ApprovalStatus = "APPROVED";
                subscription.UpdatedAt = nowUnspecified;
            }
            else if (subscription.Status != "ACTIVE")
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ACTIVE_SUBSCRIPTION_REQUIRED", "Subscription is suspended or inactive.");
            }

            await db.SaveChangesAsync(cancellationToken);

            // Create subscription entitlements from package entitlements (or active app features)
            var existingEntitlementCount = await db.SubscriptionEntitlements.AsNoTracking()
                .CountAsync(item => item.SubscriptionId == subscription.Id && item.IsActive, cancellationToken);
            if (existingEntitlementCount == 0)
            {
                var pkgEntitlements = await db.PackageFeatureEntitlements.AsNoTracking()
                    .Where(item => item.PackageId == subscription.PackageId && item.Enabled)
                    .ToListAsync(cancellationToken);

                var appFeatures = await db.ApplicationFeatures.AsNoTracking()
                    .Where(item => item.ApplicationId == request.ApplicationId && item.IsActive && item.Status != "RETIRED")
                    .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

                if (pkgEntitlements.Count > 0)
                {
                    foreach (var ent in pkgEntitlements)
                    {
                        appFeatures.TryGetValue(ent.FeatureId, out var feature);
                        db.SubscriptionEntitlements.Add(new SubscriptionEntitlement
                        {
                            Id = Guid.NewGuid(),
                            SubscriptionId = subscription.Id,
                            ApplicationId = request.ApplicationId,
                            FeatureId = ent.FeatureId,
                            FeatureCode = feature?.FeatureCode,
                            Scope = "TENANT",
                            Source = "PACKAGE",
                            LimitValue = ent.LimitValue,
                            LimitUnit = ent.LimitUnit,
                            IsActive = true,
                            CreatedAt = nowUtc
                        });
                    }
                }
                else
                {
                    db.SubscriptionEntitlements.Add(new SubscriptionEntitlement
                    {
                        Id = Guid.NewGuid(),
                        SubscriptionId = subscription.Id,
                        ApplicationId = request.ApplicationId,
                        Scope = "TENANT",
                        Source = "PACKAGE",
                        IsActive = true,
                        CreatedAt = nowUtc
                    });
                }
            }

            // Grant approved access to target user (and tenant owner) enforcing seat limits
            var usersToGrant = new List<string> { request.UserId };
            if (!string.IsNullOrWhiteSpace(tenantOwnerUserId) && !string.Equals(tenantOwnerUserId, request.UserId, StringComparison.Ordinal))
                usersToGrant.Insert(0, tenantOwnerUserId);

            foreach (var grantUserId in usersToGrant)
            {
                var alreadyAllocated = await db.ApplicationUserAllocations.AsNoTracking()
                    .AnyAsync(item => item.ApplicationId == request.ApplicationId &&
                                      item.TenantId == request.TenantId &&
                                      item.UserId == grantUserId &&
                                      (item.AllocationStatus == "ACTIVE" || item.AllocationStatus == "SCHEDULED"), cancellationToken);
                if (alreadyAllocated)
                    continue;

                var occupiedSeats = await db.ApplicationUserAllocations.CountAsync(item =>
                    item.SubscriptionId == subscription.Id &&
                    (item.AllocationStatus == "ACTIVE" || item.AllocationStatus == "SCHEDULED"), cancellationToken);

                if (subscription.LicensedUserLimit > 0 && occupiedSeats >= subscription.LicensedUserLimit)
                {
                    if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                    return new(null, "LICENSED_SEAT_LIMIT_EXCEEDED", "Subscription licensed user seat limit has been reached.");
                }

                db.ApplicationUserAllocations.Add(new ApplicationUserAllocation
                {
                    Id = Guid.NewGuid().ToString(),
                    ApplicationId = request.ApplicationId,
                    SubscriptionId = subscription.Id,
                    TenantId = request.TenantId,
                    UserId = grantUserId,
                    RoleId = grantUserId == tenantOwnerUserId ? "TENANT_OWNER" : (request.RequestedRole ?? "STANDARD_USER"),
                    AllocationStart = request.RequestedStart,
                    AllocationEnd = request.RequestedEnd ?? subscription.SubscriptionEnd,
                    ApprovalStatus = "APPROVED",
                    AllocationStatus = "ACTIVE",
                    AllocatedBy = actorId,
                    AllocatedAt = nowUnspecified,
                    ApprovedBy = actorId,
                    ApprovedAt = nowUnspecified,
                    CreatedAt = nowUnspecified,
                    UpdatedAt = nowUnspecified
                });
                await db.SaveChangesAsync(cancellationToken);
            }

            request.Status = "APPROVED";
            request.ReviewedBy = actorId;
            request.ReviewedAt = nowUnspecified;
            request.ReviewNotes = string.IsNullOrWhiteSpace(comments) ? "Approved by application administrator." : comments.Trim();

            db.ApprovalHistories.Add(new ApprovalHistory
            {
                Id = Guid.NewGuid(),
                EntityType = "APPLICATION_ACCESS_REQUEST",
                EntityId = request.Id,
                TenantId = request.TenantId,
                ApplicationId = request.ApplicationId,
                Action = "APPROVED",
                PreviousStatus = "PENDING",
                NewStatus = "APPROVED",
                ActorUserId = actorId,
                Comments = request.ReviewNotes,
                CreatedAt = nowUnspecified
            });

            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, request.TenantId, "APPLICATION_ACCESS_REQUEST", request.Id, "ACCESS_REQUEST_APPROVED", new
            {
                request.ApplicationId,
                request.UserId,
                subscriptionId = subscription.Id,
                comments = request.ReviewNotes
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(new PendingApplicationAccessRequestDto(
                request.Id,
                app.Id,
                app.Code,
                app.Name,
                request.TenantId,
                null,
                request.UserId,
                null,
                null,
                package?.Id,
                package?.PackageName,
                request.RequestedRole,
                request.RequestedStart,
                request.RequestedEnd,
                request.Status,
                request.RequestedAt,
                request.ReviewedBy,
                request.ReviewedAt,
                request.ReviewNotes), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(
        string requestId,
        string actorId,
        string? comments,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var request = await db.ApplicationAccessRequests
                .SingleOrDefaultAsync(item => item.Id == requestId, cancellationToken);
            if (request is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ACCESS_REQUEST_NOT_FOUND", "Application access request not found.");
            }
            if (!string.Equals(request.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "ALREADY_PROCESSED", "Application access request has already been processed.");
            }

            var nowUnspecified = NowUnspecified();
            request.Status = "REJECTED";
            request.ReviewedBy = actorId;
            request.ReviewedAt = nowUnspecified;
            request.ReviewNotes = string.IsNullOrWhiteSpace(comments) ? "Rejected by application administrator." : comments.Trim();

            var pendingSub = await db.ApplicationSubscriptions
                .SingleOrDefaultAsync(item => item.ApplicationId == request.ApplicationId &&
                                              item.TenantId == request.TenantId &&
                                              item.Status == "PENDING", cancellationToken);
            if (pendingSub is not null)
            {
                pendingSub.Status = "CANCELLED";
                pendingSub.ApprovalStatus = "REJECTED";
                pendingSub.UpdatedAt = nowUnspecified;
            }

            db.ApprovalHistories.Add(new ApprovalHistory
            {
                Id = Guid.NewGuid(),
                EntityType = "APPLICATION_ACCESS_REQUEST",
                EntityId = request.Id,
                TenantId = request.TenantId,
                ApplicationId = request.ApplicationId,
                Action = "REJECTED",
                PreviousStatus = "PENDING",
                NewStatus = "REJECTED",
                ActorUserId = actorId,
                Comments = request.ReviewNotes,
                CreatedAt = nowUnspecified
            });

            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, request.TenantId, "APPLICATION_ACCESS_REQUEST", request.Id, "ACCESS_REQUEST_REJECTED", new
            {
                request.ApplicationId,
                request.UserId,
                comments = request.ReviewNotes
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            var app = await db.Applications.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == request.ApplicationId, cancellationToken);

            return new(new PendingApplicationAccessRequestDto(
                request.Id,
                request.ApplicationId,
                app?.Code,
                app?.Name,
                request.TenantId,
                null,
                request.UserId,
                null,
                null,
                null,
                null,
                request.RequestedRole,
                request.RequestedStart,
                request.RequestedEnd,
                request.Status,
                request.RequestedAt,
                request.ReviewedBy,
                request.ReviewedAt,
                request.ReviewNotes), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserToApplicationAsync(
        string tenantId,
        string applicationId,
        string targetUserId,
        string? roleCode,
        DateTime? allocationEnd,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var subscription = await db.ApplicationSubscriptions
                .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.ApplicationId == applicationId, cancellationToken);
            if (subscription is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "SUBSCRIPTION_NOT_FOUND", "No approved subscription exists for this tenant and application.");
            }
            if (subscription.Status != "ACTIVE" || subscription.ApprovalStatus is not "APPROVED" and not "NOT_REQUIRED")
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "SUBSCRIPTION_NOT_ACTIVE", "Subscription is not active or approved.");
            }

            var nowUnspecified = NowUnspecified();
            if (subscription.SubscriptionEnd.HasValue && subscription.SubscriptionEnd.Value < nowUnspecified)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "SUBSCRIPTION_EXPIRED", "Subscription has expired.");
            }

            var package = await db.ApplicationPackages.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == subscription.PackageId, cancellationToken);

            var effectiveSeatLimit = subscription.LicensedUserLimit;
            if (package is not null && package.MaximumUsers > 0 && (effectiveSeatLimit <= 0 || package.MaximumUsers < effectiveSeatLimit))
                effectiveSeatLimit = package.MaximumUsers;

            var duplicate = await db.ApplicationUserAllocations.AsNoTracking()
                .AnyAsync(item => item.SubscriptionId == subscription.Id &&
                                  item.UserId == targetUserId &&
                                  (item.AllocationStatus == "ACTIVE" || item.AllocationStatus == "SCHEDULED"), cancellationToken);
            if (duplicate)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "USER_ALREADY_ALLOCATED", "User is already allocated to this application in this tenant.");
            }

            var occupiedSeats = await db.ApplicationUserAllocations.CountAsync(item =>
                item.SubscriptionId == subscription.Id &&
                (item.AllocationStatus == "ACTIVE" || item.AllocationStatus == "SCHEDULED"), cancellationToken);

            if (effectiveSeatLimit > 0 && occupiedSeats >= effectiveSeatLimit)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "LICENSED_SEAT_LIMIT_EXCEEDED",
                    effectiveSeatLimit == 1
                        ? "Single-user subscription cannot allocate additional users."
                        : $"Licensed seat limit ({effectiveSeatLimit}) has been reached.");
            }

            var effectiveEnd = allocationEnd.HasValue
                ? allocationEnd.Value.ToUniversalTime()
                : subscription.SubscriptionEnd;

            if (subscription.SubscriptionEnd.HasValue && effectiveEnd.HasValue && effectiveEnd.Value > subscription.SubscriptionEnd.Value)
                effectiveEnd = subscription.SubscriptionEnd.Value;

            var allocation = new ApplicationUserAllocation
            {
                Id = Guid.NewGuid().ToString(),
                ApplicationId = applicationId,
                SubscriptionId = subscription.Id,
                TenantId = tenantId,
                UserId = targetUserId,
                RoleId = string.IsNullOrWhiteSpace(roleCode) ? "APPLICATION_USER" : roleCode.Trim().ToUpperInvariant(),
                AllocationStart = nowUnspecified,
                AllocationEnd = effectiveEnd,
                ApprovalStatus = "APPROVED",
                AllocationStatus = "ACTIVE",
                AllocatedBy = actorId,
                AllocatedAt = nowUnspecified,
                ApprovedBy = actorId,
                ApprovedAt = nowUnspecified,
                CreatedAt = nowUnspecified,
                UpdatedAt = nowUnspecified
            };

            db.ApplicationUserAllocations.Add(allocation);
            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, tenantId, "APPLICATION_USER_ALLOCATION", allocation.Id, "USER_ALLOCATED", new
            {
                applicationId,
                targetUserId,
                subscriptionId = subscription.Id
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(new ApplicationAllocationDto(
                allocation.Id,
                allocation.ApplicationId,
                allocation.SubscriptionId,
                allocation.TenantId,
                allocation.UserId,
                allocation.RoleId,
                allocation.AllocationStart,
                allocation.AllocationEnd,
                allocation.ApprovalStatus,
                allocation.AllocationStatus,
                allocation.AllocatedBy,
                allocation.AllocatedAt,
                allocation.ApprovedBy,
                allocation.ApprovedAt,
                allocation.RevokedBy,
                allocation.RevokedAt,
                allocation.Remarks,
                allocation.CreatedAt,
                allocation.UpdatedAt), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyCollection<string>>> ListTenantAllocatedApplicationsByUserAsync(
        string tenantId,
        CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationUserAllocations.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.ApprovalStatus == "APPROVED" && item.AllocationStatus == "ACTIVE")
            .Select(item => new { item.UserId, item.ApplicationId })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(item => item.UserId, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<string>)group.Select(item => item.ApplicationId).Distinct(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
    }

    public async Task<IReadOnlyCollection<DashboardApplicationDto>> ListDashboardApplicationsAsync(
        string userId,
        IReadOnlyCollection<OnboardingTenantDto> userTenants,
        IReadOnlySet<Guid> adminTenantIds,
        CancellationToken cancellationToken)
    {
        if (userTenants.Count == 0)
            return Array.Empty<DashboardApplicationDto>();

        var tenantById = userTenants.ToDictionary(item => item.Id.ToString(), StringComparer.OrdinalIgnoreCase);
        var tenantIdStrings = tenantById.Keys.ToArray();
        var nowUnspecified = NowUnspecified();

        var allocations = await db.ApplicationUserAllocations.AsNoTracking()
            .Where(item => item.UserId == userId && tenantIdStrings.Contains(item.TenantId))
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var requests = await db.ApplicationAccessRequests.AsNoTracking()
            .Where(item => item.UserId == userId && tenantIdStrings.Contains(item.TenantId))
            .OrderByDescending(item => item.RequestedAt)
            .ToListAsync(cancellationToken);

        var subscriptions = await db.ApplicationSubscriptions.AsNoTracking()
            .Where(item => tenantIdStrings.Contains(item.TenantId))
            .ToListAsync(cancellationToken);

        var appIds = allocations.Select(item => item.ApplicationId)
            .Concat(requests.Select(item => item.ApplicationId))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (appIds.Length == 0)
            return Array.Empty<DashboardApplicationDto>();

        var apps = await db.Applications.AsNoTracking()
            .Where(item => appIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

        var packageIds = subscriptions.Select(item => item.PackageId).Distinct(StringComparer.Ordinal).ToArray();
        var packages = await db.ApplicationPackages.AsNoTracking()
            .Where(item => packageIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, StringComparer.Ordinal, cancellationToken);

        var subByKey = subscriptions.ToDictionary(item => $"{item.TenantId}:{item.ApplicationId}", StringComparer.Ordinal);
        var results = new List<DashboardApplicationDto>();
        var coveredKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var allocation in allocations)
        {
            var key = $"{allocation.TenantId}:{allocation.ApplicationId}";
            if (!coveredKeys.Add(key)) continue;
            if (!apps.TryGetValue(allocation.ApplicationId, out var app)) continue;
            if (!tenantById.TryGetValue(allocation.TenantId, out var tenant)) continue;

            subByKey.TryGetValue(key, out var sub);
            ApplicationPackage? pkg = null;
            if (sub is not null) packages.TryGetValue(sub.PackageId, out pkg);

            var expiresAt = allocation.AllocationEnd ?? sub?.SubscriptionEnd;
            var status = ComputeEffectiveAccessStatus(tenant.Status, app.Status, sub, allocation, nowUnspecified);
            var launchUrl = status == "ACTIVE" && !string.IsNullOrWhiteSpace(app.Url) ? app.Url.Trim() : null;
            var expiringSoon = IsExpiringSoon(sub?.SubscriptionStart ?? allocation.AllocationStart, expiresAt, nowUnspecified);

            results.Add(new DashboardApplicationDto(
                app.Id,
                app.Code,
                app.Name,
                app.Logo,
                allocation.TenantId,
                tenant.Name,
                pkg?.Id,
                pkg?.PackageCode,
                pkg?.PackageName,
                status,
                sub?.Status ?? "UNKNOWN",
                expiresAt,
                expiringSoon,
                launchUrl,
                adminTenantIds.Contains(tenant.Id),
                allocation.RoleId,
                null));
        }

        foreach (var req in requests)
        {
            var key = $"{req.TenantId}:{req.ApplicationId}";
            if (!coveredKeys.Add(key)) continue;
            if (!apps.TryGetValue(req.ApplicationId, out var app)) continue;
            if (!tenantById.TryGetValue(req.TenantId, out var tenant)) continue;

            subByKey.TryGetValue(key, out var sub);
            ApplicationPackage? pkg = null;
            if (sub is not null) packages.TryGetValue(sub.PackageId, out pkg);

            var accessStatus = req.Status is "PENDING" or "REJECTED" ? req.Status : "SUSPENDED";
            results.Add(new DashboardApplicationDto(
                app.Id,
                app.Code,
                app.Name,
                app.Logo,
                req.TenantId,
                tenant.Name,
                pkg?.Id,
                pkg?.PackageCode,
                pkg?.PackageName,
                accessStatus,
                sub?.Status ?? req.Status,
                sub?.SubscriptionEnd ?? req.RequestedEnd,
                false,
                null, // Launch URL ALWAYS hidden for pending/rejected/suspended
                adminTenantIds.Contains(tenant.Id),
                req.RequestedRole,
                req.ReviewNotes));
        }

        return results.OrderBy(item => item.ApplicationName).ThenBy(item => item.TenantName).ToArray();
    }

    public async Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(
        string userId,
        OnboardingTenantDto tenant,
        string applicationId,
        CancellationToken cancellationToken)
    {
        var app = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == applicationId, cancellationToken);
        if (app is null)
            return new(false, null, "APP_NOT_FOUND", "Application not found.");
        if (app.Status is not "ACTIVE" and not "PUBLISHED")
            return new(false, null, "APP_NOT_ACTIVE", "Application is not active.");

        var tenantId = tenant.Id.ToString();
        var sub = await db.ApplicationSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.ApplicationId == applicationId, cancellationToken);
        if (sub is null)
            return new(false, null, "NO_SUBSCRIPTION", "Tenant does not have a subscription for this application.");

        var nowUnspecified = NowUnspecified();
        if (sub.Status != "ACTIVE" || sub.ApprovalStatus is not "APPROVED" and not "NOT_REQUIRED")
            return new(false, null, "SUBSCRIPTION_INACTIVE", "Tenant subscription is not active or approved.");
        if (sub.SubscriptionEnd.HasValue && sub.SubscriptionEnd.Value < nowUnspecified)
            return new(false, null, "SUBSCRIPTION_EXPIRED", "Tenant subscription has expired.");

        var allocation = await db.ApplicationUserAllocations.AsNoTracking()
            .FirstOrDefaultAsync(item => item.TenantId == tenantId &&
                                         item.ApplicationId == applicationId &&
                                         item.SubscriptionId == sub.Id &&
                                         item.UserId == userId &&
                                         item.ApprovalStatus == "APPROVED" &&
                                         item.AllocationStatus == "ACTIVE", cancellationToken);
        if (allocation is null)
            return new(false, null, "ACCESS_DENIED", "User does not have approved active access to this application.");
        if (allocation.AllocationEnd.HasValue && allocation.AllocationEnd.Value < nowUnspecified)
            return new(false, null, "ACCESS_EXPIRED", "User application access has expired.");

        if (string.IsNullOrWhiteSpace(app.Url))
            return new(false, null, "LAUNCH_URL_NOT_CONFIGURED", "Application launch URL is not configured in the registry.");

        return new(true, app.Url.Trim(), null, null);
    }

    public async Task<PackageRevalidationResultDto> RevalidatePackageAsync(
        RevalidateSubscriptionPackageRequest request,
        CancellationToken cancellationToken)
    {
        var now = NowUnspecified();
        var billingCycle = string.Equals(request.BillingCycle?.Trim(), "YEARLY", StringComparison.OrdinalIgnoreCase)
            ? "YEARLY"
            : "MONTHLY";

        var app = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.ApplicationId, cancellationToken);
        if (app is null ||
            app.Status is not "ACTIVE" and not "PUBLISHED" ||
            app.PublicationStatus != "PUBLISHED" ||
            !app.IsPubliclyVisible)
        {
            return new(false, false, app?.Name, null, null, null, billingCycle, null, null, null, "USD", 1, 0, 0,
                "APPLICATION_NOT_ELIGIBLE", "This product is not currently available for public subscription requests.");
        }

        var pkg = await db.ApplicationPackages.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.PackageId && p.ApplicationId == app.Id, cancellationToken);
        if (pkg is null ||
            pkg.Status != "ACTIVE" ||
            pkg.PublicationStatus is "UNPUBLISHED" or "ARCHIVED" or "DISABLED" or "RETIRED" ||
            (pkg.EffectiveFrom.HasValue && pkg.EffectiveFrom.Value > now) ||
            (pkg.EffectiveUntil.HasValue && pkg.EffectiveUntil.Value < now))
        {
            return new(false, false, app.Name, pkg?.PackageCode, pkg?.PackageName, pkg?.PricingModel, billingCycle,
                null, null, null, pkg?.Currency ?? "USD", 1, 0, 0,
                "PACKAGE_UNAVAILABLE", "The selected package is no longer available. Please choose another package.");
        }

        var minSeats = Math.Max(1, Math.Max(pkg.MinimumUsers, pkg.MinimumSeats));
        var isCustom = pkg.PricingModel is "CUSTOM" or "CUSTOM_QUOTE";
        var monthly = pkg.MonthlyPrice ?? pkg.Price;
        var annual = pkg.AnnualPrice;
        var currency = pkg.Currency ?? "USD";

        if (billingCycle == "YEARLY" && !isCustom && !annual.HasValue)
        {
            return new(false, false, app.Name, pkg.PackageCode, pkg.PackageName, pkg.PricingModel, billingCycle,
                monthly, monthly, annual, currency, minSeats, pkg.MaximumUsers, pkg.TrialDays,
                "UNSUPPORTED_BILLING_CYCLE", "Yearly billing is not supported for this package.");
        }

        if (request.RequestedSeats.HasValue)
        {
            if (request.RequestedSeats.Value < minSeats)
            {
                return new(false, false, app.Name, pkg.PackageCode, pkg.PackageName, pkg.PricingModel, billingCycle,
                    billingCycle == "YEARLY" ? annual : monthly, monthly, annual, currency, minSeats, pkg.MaximumUsers, pkg.TrialDays,
                    "INVALID_SEAT_COUNT", $"Minimum seats required for this package is {minSeats}.");
            }
            if (pkg.MaximumUsers > 0 && request.RequestedSeats.Value > pkg.MaximumUsers)
            {
                return new(false, false, app.Name, pkg.PackageCode, pkg.PackageName, pkg.PricingModel, billingCycle,
                    billingCycle == "YEARLY" ? annual : monthly, monthly, annual, currency, minSeats, pkg.MaximumUsers, pkg.TrialDays,
                    "INVALID_SEAT_COUNT", $"Maximum seats allowed for this package is {pkg.MaximumUsers}.");
            }
        }

        var currentPrice = isCustom ? (decimal?)null : (billingCycle == "YEARLY" ? annual : monthly);
        var priceChanged =
            request.ExpectedPrice.HasValue &&
            currentPrice.HasValue &&
            (request.ExpectedPrice.Value != currentPrice.Value ||
             (!string.IsNullOrWhiteSpace(request.ExpectedCurrency) &&
              !string.Equals(request.ExpectedCurrency.Trim(), currency, StringComparison.OrdinalIgnoreCase)));

        return new(
            true,
            priceChanged,
            app.Name,
            pkg.PackageCode,
            pkg.PackageName,
            pkg.PricingModel,
            billingCycle,
            currentPrice,
            monthly,
            annual,
            currency,
            minSeats,
            pkg.MaximumUsers,
            pkg.TrialDays,
            priceChanged ? "PRICE_CHANGED" : null,
            priceChanged
                ? $"Package pricing changed to {currency} {currentPrice:0.00} ({billingCycle}). Review the updated summary before confirming."
                : null);
    }

    private static string ComputeEffectiveAccessStatus(
        string tenantStatus,
        string appStatus,
        ApplicationSubscription? subscription,
        ApplicationUserAllocation allocation,
        DateTime now)
    {
        if (!string.Equals(tenantStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return string.Equals(tenantStatus, "PENDING", StringComparison.OrdinalIgnoreCase) ? "PENDING" : "SUSPENDED";
        if (appStatus is not "ACTIVE" and not "PUBLISHED")
            return "SUSPENDED";
        if (subscription is null)
            return "SUSPENDED";
        if (string.Equals(subscription.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            return "PENDING";
        if (string.Equals(subscription.ApprovalStatus, "REJECTED", StringComparison.OrdinalIgnoreCase))
            return "REJECTED";
        if (subscription.SubscriptionEnd.HasValue && subscription.SubscriptionEnd.Value < now)
            return "EXPIRED";
        if (!string.Equals(subscription.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return "SUSPENDED";
        if (allocation.AllocationEnd.HasValue && allocation.AllocationEnd.Value < now)
            return "EXPIRED";
        if (string.Equals(allocation.ApprovalStatus, "PENDING", StringComparison.OrdinalIgnoreCase))
            return "PENDING";
        if (string.Equals(allocation.ApprovalStatus, "REJECTED", StringComparison.OrdinalIgnoreCase))
            return "REJECTED";
        if (!string.Equals(allocation.AllocationStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return "SUSPENDED";
        return "ACTIVE";
    }

    private static bool IsExpiringSoon(DateTime start, DateTime? end, DateTime now)
    {
        if (!end.HasValue || end.Value <= now)
            return false;
        var total = (end.Value - start).TotalSeconds;
        if (total <= 0)
            return false;
        var remaining = (end.Value - now).TotalSeconds;
        return (remaining / total) <= 0.20;
    }

    private async Task InsertAuditAsync(
        string actorId,
        string? tenantId,
        string entityType,
        string entityId,
        string action,
        object details,
        CancellationToken cancellationToken)
    {
        var now = NowUnspecified();
        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "nexa_app_manager"."catalog_audit_logs"
              ("id", "actorId", "tenantId", "action", "entityType", "entityId", "details", "createdAt")
            VALUES (@id, @actorId, @tenantId, @action, @entityType, @entityId, CAST(@details AS jsonb), @createdAt)
            """;

        var idParam = command.CreateParameter();
        idParam.ParameterName = "id";
        idParam.Value = Guid.NewGuid();
        idParam.DbType = DbType.Guid;
        command.Parameters.Add(idParam);

        AddParam(command, "actorId", actorId);
        AddParam(command, "tenantId", (object?)tenantId ?? DBNull.Value);
        AddParam(command, "action", action);
        AddParam(command, "entityType", entityType);
        AddParam(command, "entityId", entityId);
        AddParam(command, "details", JsonSerializer.Serialize(details));
        AddParam(command, "createdAt", now);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddParam(IDbCommand command, string name, object value)
    {
        var param = command.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        command.Parameters.Add(param);
    }

    private static DateTime NowUnspecified() => DateTime.UtcNow;

    private static SubscriberDto ToSubscriberDto(Subscriber row) => new(
        row.Id,
        row.OwnerUserId,
        null,
        null,
        row.SubscriberType,
        row.DisplayName,
        row.OrganizationName,
        row.ContactEmail,
        row.Status,
        row.ReviewedBy,
        row.ReviewedAt,
        row.ReviewNotes,
        row.CreatedAt,
        row.UpdatedAt);
}
