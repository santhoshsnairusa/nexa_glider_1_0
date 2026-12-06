namespace NexaService.Application.Features.Apps;

public sealed record SubmitPublicSalesRequestInput(
    string ApplicationId,
    string PackageId,
    string? BillingCycle,
    int? RequestedSeats,
    decimal? ExpectedPrice,
    string? ExpectedCurrency,
    string CustomerMode,
    string AccountType,
    string? BusinessName,
    string? ContactName,
    string ContactEmail,
    string? ContactPhone,
    string? ContactDetails,
    string? Notes,
    string? Source,
    string? SelectedTenantId,
    string? IdempotencyKey);

public sealed record PublicSalesRequestConfirmationDto(
    string Id,
    string RequestNumber,
    string Status,
    string ApplicationName,
    string PackageName,
    string BillingCycle,
    int RequestedSeats,
    decimal? QuotedPrice,
    string Currency,
    DateTime CreatedAt);

public sealed record VerifiedCustomerOrganizationDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string Status,
    string? SubscriberId);

public sealed record VerifiedCustomerContextDto(
    string UserId,
    string DisplayName,
    string Email,
    bool IsExistingCustomer,
    string? SubscriberId,
    string? SubscriberType,
    string? OrganizationName,
    IReadOnlyCollection<VerifiedCustomerOrganizationDto> Organizations);

public sealed record SalesRequestDto(
    string Id,
    string RequestNumber,
    string ApplicationId,
    string ApplicationCode,
    string ApplicationName,
    string PackageId,
    string PackageCode,
    string PackageName,
    string BillingCycle,
    string? PricingModel,
    int RequestedSeats,
    decimal? QuotedPrice,
    string Currency,
    string CustomerMode,
    string AccountType,
    string? BusinessName,
    string? ContactName,
    string ContactEmail,
    string? ContactPhone,
    string? ContactDetails,
    string? Notes,
    string Source,
    string CustomerRelationship,
    string? VerifiedUserId,
    string? VerifiedUserDisplayName,
    string? VerifiedSubscriberId,
    string? VerifiedTenantId,
    string? VerifiedTenantName,
    string? SuggestedSubscriberId,
    string? SuggestedTenantId,
    string Status,
    string? AssignedToUserId,
    string? AssignedToDisplayName,
    string? InternalNotes,
    DateTime? LastContactedAt,
    DateTime? NextFollowUpAt,
    string? RejectionReason,
    string? ConvertedSubscriberId,
    string? ConvertedTenantId,
    string? ConvertedAccessRequestId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record SalesRequestDetailDto(
    SalesRequestDto Request,
    IReadOnlyCollection<ApprovalHistoryDto> AuditHistory);

public sealed record SalesRequestListQuery(
    string? Search,
    string? Status,
    string? Relationship,
    string? AccountType,
    string? ApplicationId,
    string? AssignedToUserId,
    string? Source,
    int Page = 1,
    int PageSize = 20);

public sealed record SalesRequestPagedResultDto(
    IReadOnlyCollection<SalesRequestDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record CreateSalesRequestPersistenceRecord(
    string? IdempotencyKey,
    string ApplicationId,
    string ApplicationCode,
    string ApplicationName,
    string PackageId,
    string PackageCode,
    string PackageName,
    string BillingCycle,
    string? PricingModel,
    int RequestedSeats,
    decimal? QuotedPrice,
    string Currency,
    string CustomerMode,
    string AccountType,
    string? BusinessName,
    string? ContactName,
    string ContactEmail,
    string? ContactPhone,
    string? ContactDetails,
    string? Notes,
    string Source,
    string CustomerRelationship,
    string? VerifiedUserId,
    string? VerifiedSubscriberId,
    string? VerifiedTenantId,
    string? SuggestedSubscriberId,
    string? SuggestedTenantId);

public sealed record AssignSalesRequestInput(string? AssignedToUserId);
public sealed record AddSalesRequestNoteInput(string Note);
public sealed record RecordSalesRequestContactInput(DateTime? LastContactedAt, DateTime? NextFollowUpAt, string? Summary);
public sealed record UpdateSalesRequestStatusInput(string Status, string? Reason, string? Comments);
public sealed record LinkSalesRequestCustomerInput(string? SubscriberId, string? TenantId, string? Comments);
public sealed record CreateOnboardingFromSalesRequestInput(
    string? OwnerUserId,
    string? SubscriberType,
    string? DisplayName,
    string? OrganizationName,
    string? TenantName,
    string? TenantCode,
    bool CreatePendingAccessRequest,
    string? Comments);
public sealed record ConvertSalesRequestInput(string? Comments);

public sealed record SalesRequestOperationResult<T>(T? Data, string? ErrorCode, string? ErrorMessage = null);

public interface ISalesRequestRepository
{
    Task<SalesRequestDto?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);
    Task<SalesRequestDto?> FindOpenDuplicateAsync(string normalizedEmail, string applicationId, string packageId, string billingCycle, CancellationToken cancellationToken);
    Task<string?> FindSuggestedSubscriberIdByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<SalesRequestDto> CreateAsync(CreateSalesRequestPersistenceRecord record, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestPagedResultDto> ListAsync(SalesRequestListQuery query, CancellationToken cancellationToken);
    Task<SalesRequestDto?> GetByIdAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ApprovalHistoryDto>> ListAuditHistoryAsync(string requestId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> AssignAsync(string id, string? assignedToUserId, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> AddNoteAsync(string id, string note, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> RecordContactAsync(string id, DateTime lastContactedAt, DateTime? nextFollowUpAt, string? summary, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> UpdateStatusAsync(string id, string targetStatus, string? rejectionReason, string? comments, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> LinkCustomerAsync(string id, string? subscriberId, string? tenantId, string? accessRequestId, string relationship, string? comments, string actorId, CancellationToken cancellationToken);
    Task<SalesRequestDto?> MarkConvertedAsync(string id, string? subscriberId, string? tenantId, string? accessRequestId, string? comments, string actorId, CancellationToken cancellationToken);
}

public interface ISalesRequestEventPublisher
{
    Task PublishSalesRequestSubmittedAsync(SalesRequestDto request, CancellationToken cancellationToken);
}

public sealed class SalesRequestCommand
{
    private static readonly HashSet<string> AllowedSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "PUBLIC_CATALOG", "EMBEDDED_IFRAME", "HOST_EMBED"
    };

    private static readonly IReadOnlyDictionary<string, HashSet<string>> AllowedStatusTransitions =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["NEW"] = new(StringComparer.Ordinal) { "IN_REVIEW", "REJECTED", "CLOSED" },
            ["IN_REVIEW"] = new(StringComparer.Ordinal) { "NEEDS_INFORMATION", "QUALIFIED", "REJECTED", "CLOSED" },
            ["NEEDS_INFORMATION"] = new(StringComparer.Ordinal) { "IN_REVIEW", "QUALIFIED", "REJECTED", "CLOSED" },
            ["QUALIFIED"] = new(StringComparer.Ordinal) { "IN_REVIEW", "NEEDS_INFORMATION", "REJECTED", "CLOSED" },
            ["REJECTED"] = new(StringComparer.Ordinal) { "IN_REVIEW", "CLOSED" },
            ["CONVERTED"] = new(StringComparer.Ordinal) { "CLOSED" },
            ["CLOSED"] = new(StringComparer.Ordinal)
        };

    private readonly ISalesRequestRepository repository;
    private readonly ISubscriberOnboardingRepository onboardingRepo;
    private readonly IAuthTenantRepository authTenants;
    private readonly SubscriberTenantOnboardingCommand? onboardingCommand;
    private readonly ISalesRequestEventPublisher? eventPublisher;

    public SalesRequestCommand(
        ISalesRequestRepository repository,
        ISubscriberOnboardingRepository onboardingRepo,
        IAuthTenantRepository authTenants,
        SubscriberTenantOnboardingCommand? onboardingCommand = null,
        ISalesRequestEventPublisher? eventPublisher = null)
    {
        this.repository = repository;
        this.onboardingRepo = onboardingRepo;
        this.authTenants = authTenants;
        this.onboardingCommand = onboardingCommand;
        this.eventPublisher = eventPublisher;
    }

    public async Task<VerifiedCustomerContextDto?> GetVerifiedCustomerContextAsync(
        string actorUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
            return null;

        var identity = await authTenants.GetUserByIdAsync(actorUserId, cancellationToken);
        if (identity is null || !string.Equals(identity.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return null;

        var subscribers = await onboardingRepo.ListSubscribersAsync(actorUserId, null, cancellationToken);
        var primarySubscriber = subscribers.FirstOrDefault(s => s.Status == "ACTIVE")
            ?? subscribers.FirstOrDefault(s => s.Status == "PENDING")
            ?? subscribers.FirstOrDefault();

        var tenants = await authTenants.ListTenantsForUserAsync(actorUserId, cancellationToken);
        var organizations = tenants
            .Select(t => new VerifiedCustomerOrganizationDto(
                t.Id.ToString(),
                t.Code,
                t.Name,
                t.Status,
                t.SubscriberId))
            .ToArray();

        // Auth identity alone does NOT imply an existing customer record.
        var isExistingCustomer = primarySubscriber is not null || organizations.Length > 0;

        return new VerifiedCustomerContextDto(
            identity.UserId,
            identity.DisplayName,
            identity.Email,
            isExistingCustomer,
            primarySubscriber?.Id,
            primarySubscriber?.SubscriberType,
            primarySubscriber?.OrganizationName,
            organizations);
    }

    public async Task<SalesRequestOperationResult<PublicSalesRequestConfirmationDto>> SubmitPublicRequestAsync(
        SubmitPublicSalesRequestInput request,
        string? authenticatedUserId,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.ApplicationId) ||
            string.IsNullOrWhiteSpace(request.PackageId))
        {
            return new(null, "VALIDATION_ERROR", "Product and package selection are required.");
        }

        var customerMode = string.Equals(request.CustomerMode?.Trim(), "EXISTING_CUSTOMER", StringComparison.OrdinalIgnoreCase)
            ? "EXISTING_CUSTOMER"
            : "NEW_CUSTOMER";
        var accountType = string.Equals(request.AccountType?.Trim(), "INDIVIDUAL", StringComparison.OrdinalIgnoreCase)
            ? "INDIVIDUAL"
            : "BUSINESS";

        var email = request.ContactEmail?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || email.Length > 254)
            return new(null, "INVALID_EMAIL", "A valid email address is required.");

        var businessName = TrimOrNull(request.BusinessName, 200);
        var contactName = TrimOrNull(request.ContactName, 200);
        var contactPhone = TrimOrNull(request.ContactPhone, 50);
        var contactDetails = TrimOrNull(request.ContactDetails, 1000);
        var notes = TrimOrNull(request.Notes, 2000);

        if (accountType == "BUSINESS" && string.IsNullOrWhiteSpace(businessName))
            return new(null, "BUSINESS_NAME_REQUIRED", "Business name is required for business requests.");

        if (accountType == "INDIVIDUAL" && string.IsNullOrWhiteSpace(contactName))
            return new(null, "CONTACT_NAME_REQUIRED", "Full name is required for individual requests.");

        var idempotencyKey = TrimOrNull(request.IdempotencyKey, 128);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existingIdempotent = await repository.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
            if (existingIdempotent is not null)
                return new(ToConfirmation(existingIdempotent), null);
        }

        var billingCycle = string.Equals(request.BillingCycle?.Trim(), "YEARLY", StringComparison.OrdinalIgnoreCase)
            ? "YEARLY"
            : "MONTHLY";
        var requestedSeats = Math.Max(1, request.RequestedSeats ?? 1);

        // Server-side eligibility and pricing revalidation (Published + public-admin-approved + active package)
        var revalidation = await onboardingRepo.RevalidatePackageAsync(
            new RevalidateSubscriptionPackageRequest(
                request.ApplicationId.Trim(),
                request.PackageId.Trim(),
                billingCycle,
                requestedSeats,
                request.ExpectedPrice,
                request.ExpectedCurrency),
            cancellationToken);

        if (!revalidation.Eligible)
            return new(null, revalidation.ReasonCode ?? "PACKAGE_UNAVAILABLE", revalidation.Message ?? "Selected product or package is not eligible.");

        if (revalidation.PriceChanged)
            return new(null, "PRICE_CHANGED", revalidation.Message ?? "Pricing changed on the server. Please review and confirm before submitting.");

        var duplicate = await repository.FindOpenDuplicateAsync(email, request.ApplicationId.Trim(), request.PackageId.Trim(), billingCycle, cancellationToken);
        if (duplicate is not null)
        {
            return new(
                null,
                "DUPLICATE_SALES_REQUEST",
                $"An open request ({duplicate.RequestNumber}) already exists for this product, package, and email.");
        }

        var source = !string.IsNullOrWhiteSpace(request.Source) && AllowedSources.Contains(request.Source.Trim())
            ? request.Source.Trim().ToUpperInvariant()
            : "PUBLIC_CATALOG";

        // Derive relationship & verified references STRICTLY server-side (never trusting public client claims)
        string customerRelationship;
        string? verifiedUserId = null;
        string? verifiedSubscriberId = null;
        string? verifiedTenantId = null;
        string? suggestedSubscriberId = null;
        string? suggestedTenantId = null;

        if (!string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            var ctx = await GetVerifiedCustomerContextAsync(authenticatedUserId, cancellationToken);
            if (ctx is not null)
            {
                verifiedUserId = ctx.UserId;
                // Auth identity alone does NOT make someone an EXISTING_CUSTOMER
                if (ctx.IsExistingCustomer)
                {
                    customerRelationship = "EXISTING_CUSTOMER";
                    verifiedSubscriberId = ctx.SubscriberId;
                    if (!string.IsNullOrWhiteSpace(request.SelectedTenantId))
                    {
                        var authorizedTenant = ctx.Organizations.FirstOrDefault(
                            o => string.Equals(o.TenantId, request.SelectedTenantId.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (authorizedTenant is null)
                            return new(null, "TENANT_ISOLATION_VIOLATION", "Selected organization is not authorized for the signed-in account.");
                        verifiedTenantId = authorizedTenant.TenantId;
                    }
                    else if (ctx.Organizations.Count == 1)
                    {
                        verifiedTenantId = ctx.Organizations.First().TenantId;
                    }
                }
                else
                {
                    customerRelationship = "PROSPECT";
                }
            }
            else
            {
                customerRelationship = customerMode == "NEW_CUSTOMER" ? "PROSPECT" : "UNKNOWN";
            }
        }
        else
        {
            // Anonymous request: never link verified customer/tenant; record internal review suggestion only
            customerRelationship = customerMode == "NEW_CUSTOMER" ? "PROSPECT" : "UNKNOWN";
            suggestedSubscriberId = await repository.FindSuggestedSubscriberIdByEmailAsync(email, cancellationToken);
        }

        var record = new CreateSalesRequestPersistenceRecord(
            IdempotencyKey: idempotencyKey,
            ApplicationId: request.ApplicationId.Trim(),
            ApplicationCode: revalidation.PackageCode?.Split('_').ElementAtOrDefault(1) ?? "APP",
            ApplicationName: revalidation.ApplicationName ?? "Nexa Application",
            PackageId: request.PackageId.Trim(),
            PackageCode: revalidation.PackageCode ?? request.PackageId.Trim(),
            PackageName: revalidation.PackageName ?? "Package",
            BillingCycle: revalidation.BillingCycle,
            PricingModel: revalidation.PricingModel,
            RequestedSeats: requestedSeats,
            QuotedPrice: revalidation.CurrentPrice,
            Currency: revalidation.Currency,
            CustomerMode: customerMode,
            AccountType: accountType,
            BusinessName: businessName,
            ContactName: contactName,
            ContactEmail: email,
            ContactPhone: contactPhone,
            ContactDetails: contactDetails,
            Notes: notes,
            Source: source,
            CustomerRelationship: customerRelationship,
            VerifiedUserId: verifiedUserId,
            VerifiedSubscriberId: verifiedSubscriberId,
            VerifiedTenantId: verifiedTenantId,
            SuggestedSubscriberId: suggestedSubscriberId,
            SuggestedTenantId: suggestedTenantId);

        var created = await repository.CreateAsync(record, verifiedUserId ?? "public-anonymous", cancellationToken);
        if (eventPublisher is not null)
        {
            try
            {
                await eventPublisher.PublishSalesRequestSubmittedAsync(created, cancellationToken);
            }
            catch
            {
                // Non-fatal: downstream notification transport errors must never fail public sales request capture.
            }
        }
        return new(ToConfirmation(created), null);
    }

    public async Task<SalesRequestPagedResultDto> ListAsync(SalesRequestListQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var result = await repository.ListAsync(query with { Page = page, PageSize = pageSize }, cancellationToken);
        var enriched = await EnrichRequestsAsync(result.Items, cancellationToken);
        return result with { Items = enriched };
    }

    public async Task<SalesRequestDetailDto?> GetDetailAsync(string id, CancellationToken cancellationToken)
    {
        var item = await repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
            return null;

        var enriched = (await EnrichRequestsAsync(new[] { item }, cancellationToken)).First();
        var history = await repository.ListAuditHistoryAsync(id, cancellationToken);
        var actorIds = history.Select(h => h.ActorUserId).Where(a => !string.IsNullOrWhiteSpace(a) && a != "public-anonymous").Distinct(StringComparer.Ordinal).ToArray();
        var actors = actorIds.Length == 0
            ? new Dictionary<string, AuthIdentitySummary>(StringComparer.Ordinal)
            : await authTenants.GetUsersByIdsAsync(actorIds, cancellationToken);

        var enrichedHistory = history.Select(h =>
            actors.TryGetValue(h.ActorUserId, out var actor)
                ? h with { ActorDisplayName = actor.DisplayName }
                : h).ToArray();

        return new SalesRequestDetailDto(enriched, enrichedHistory);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> AssignAsync(
        string id,
        AssignSalesRequestInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var assigneeId = TrimOrNull(input?.AssignedToUserId, 128);
        if (!string.IsNullOrWhiteSpace(assigneeId))
        {
            var assignee = await authTenants.GetUserByIdAsync(assigneeId, cancellationToken);
            if (assignee is null || !string.Equals(assignee.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
                return new(null, "USER_NOT_FOUND", "Assigned user must be an active Nexa user.");
        }

        var updated = await repository.AssignAsync(id, assigneeId, actorId, cancellationToken);
        if (updated is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var enriched = (await EnrichRequestsAsync(new[] { updated }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> AddNoteAsync(
        string id,
        AddSalesRequestNoteInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var note = TrimOrNull(input?.Note, 4000);
        if (string.IsNullOrWhiteSpace(note))
            return new(null, "VALIDATION_ERROR", "Note text is required.");

        var updated = await repository.AddNoteAsync(id, note, actorId, cancellationToken);
        if (updated is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var enriched = (await EnrichRequestsAsync(new[] { updated }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> RecordContactAsync(
        string id,
        RecordSalesRequestContactInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var contactedAt = input?.LastContactedAt?.ToUniversalTime() ?? DateTime.UtcNow;
        var nextFollowUp = input?.NextFollowUpAt?.ToUniversalTime();
        var summary = TrimOrNull(input?.Summary, 2000);

        var updated = await repository.RecordContactAsync(id, contactedAt, nextFollowUp, summary, actorId, cancellationToken);
        if (updated is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var enriched = (await EnrichRequestsAsync(new[] { updated }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> UpdateStatusAsync(
        string id,
        UpdateSalesRequestStatusInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var targetStatus = input?.Status?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(targetStatus))
            return new(null, "VALIDATION_ERROR", "Target status is required.");

        if (targetStatus == "CONVERTED")
            return new(null, "INVALID_STATUS_TRANSITION", "Use the convert action after linking or creating a customer/tenant record.");

        var existing = await repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        if (!AllowedStatusTransitions.TryGetValue(existing.Status, out var allowed) || !allowed.Contains(targetStatus))
            return new(null, "INVALID_STATUS_TRANSITION", $"Cannot transition sales request from {existing.Status} to {targetStatus}.");

        var reason = TrimOrNull(input?.Reason, 1000);
        if (targetStatus == "REJECTED" && string.IsNullOrWhiteSpace(reason))
            return new(null, "REJECTION_REASON_REQUIRED", "A rejection reason is required when rejecting a sales request.");

        var updated = await repository.UpdateStatusAsync(id, targetStatus, reason, TrimOrNull(input?.Comments, 2000), actorId, cancellationToken);
        if (updated is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var enriched = (await EnrichRequestsAsync(new[] { updated }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> LinkCustomerAsync(
        string id,
        LinkSalesRequestCustomerInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var subscriberId = TrimOrNull(input?.SubscriberId, 128);
        var tenantId = TrimOrNull(input?.TenantId, 128);
        if (string.IsNullOrWhiteSpace(subscriberId) && string.IsNullOrWhiteSpace(tenantId))
            return new(null, "VALIDATION_ERROR", "Provide a subscriberId or tenantId to link.");

        if (!string.IsNullOrWhiteSpace(subscriberId))
        {
            var subscriber = await onboardingRepo.GetSubscriberByIdAsync(subscriberId, cancellationToken);
            if (subscriber is null)
                return new(null, "SUBSCRIBER_NOT_FOUND", "Subscriber record not found.");
        }

        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            if (!Guid.TryParse(tenantId, out var parsedTenantId))
                return new(null, "INVALID_TENANT_ID", "Tenant ID must be a valid UUID.");
            var tenant = await authTenants.GetTenantByIdAsync(parsedTenantId, cancellationToken);
            if (tenant is null)
                return new(null, "TENANT_NOT_FOUND", "Tenant record not found.");
        }

        var updated = await repository.LinkCustomerAsync(
            id,
            subscriberId ?? existing.VerifiedSubscriberId,
            tenantId ?? existing.VerifiedTenantId,
            existing.ConvertedAccessRequestId,
            "EXISTING_CUSTOMER",
            TrimOrNull(input?.Comments, 2000),
            actorId,
            cancellationToken);

        var enriched = (await EnrichRequestsAsync(new[] { updated! }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> CreateOnboardingAsync(
        string id,
        CreateOnboardingFromSalesRequestInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (onboardingCommand is null)
            return new(null, "ONBOARDING_UNAVAILABLE", "Onboarding service is unavailable.");

        var existing = await repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        var ownerUserId = TrimOrNull(input?.OwnerUserId, 128) ?? existing.VerifiedUserId;
        if (string.IsNullOrWhiteSpace(ownerUserId))
        {
            var matchedUser = await authTenants.FindUserByEmailOrIdAsync(existing.ContactEmail, cancellationToken);
            ownerUserId = matchedUser?.UserId;
        }

        if (string.IsNullOrWhiteSpace(ownerUserId))
            return new(null, "OWNER_USER_REQUIRED", "An existing NexaAuth user is required before creating a subscriber/tenant onboarding record.");

        var linkedSubscriberId = existing.VerifiedSubscriberId ?? existing.ConvertedSubscriberId;
        var linkedTenantId = existing.VerifiedTenantId ?? existing.ConvertedTenantId;
        var createdAccessRequestId = existing.ConvertedAccessRequestId;

        var selection = input?.CreatePendingAccessRequest == true
            ? new[]
            {
                new ApplicationSelectionRequest(
                    existing.ApplicationId,
                    existing.PackageId,
                    null,
                    null,
                    existing.BillingCycle,
                    existing.RequestedSeats,
                    $"Created from Sales Request {existing.RequestNumber}.",
                    existing.ContactName,
                    existing.ContactEmail,
                    null,
                    existing.Currency)
            }
            : null;

        if (string.IsNullOrWhiteSpace(linkedSubscriberId) && string.IsNullOrWhiteSpace(linkedTenantId))
        {
            var subscriberType = TrimOrNull(input?.SubscriberType, 64)
                ?? (existing.AccountType == "BUSINESS" ? "ORGANIZATION" : "INDIVIDUAL");
            var displayName = TrimOrNull(input?.DisplayName, 200)
                ?? existing.BusinessName
                ?? existing.ContactName
                ?? existing.ContactEmail;
            var orgName = TrimOrNull(input?.OrganizationName, 200) ?? existing.BusinessName;
            var tenantName = TrimOrNull(input?.TenantName, 200) ?? orgName ?? displayName;

            var regResult = await onboardingCommand.RegisterSubscriberAsync(
                new RegisterSubscriberRequest(
                    subscriberType,
                    displayName,
                    orgName,
                    existing.ContactEmail,
                    tenantName,
                    TrimOrNull(input?.TenantCode, 64),
                    selection),
                ownerUserId,
                cancellationToken);

            if (regResult.ErrorCode is not null)
                return new(null, regResult.ErrorCode, regResult.ErrorMessage ?? "Failed to create onboarding subscriber/tenant.");

            linkedSubscriberId = regResult.Data?.Subscriber?.Id;
            linkedTenantId = regResult.Data?.Tenant?.Id.ToString();
            createdAccessRequestId = regResult.Data?.ApplicationRequests.FirstOrDefault()?.Id ?? createdAccessRequestId;
        }
        else if (!string.IsNullOrWhiteSpace(linkedSubscriberId) && string.IsNullOrWhiteSpace(linkedTenantId))
        {
            var tenantName = TrimOrNull(input?.TenantName, 200) ?? existing.BusinessName ?? existing.ContactName ?? existing.ContactEmail;
            var tenantResult = await onboardingCommand.RegisterAdditionalTenantAsync(
                new RegisterTenantRequest(
                    linkedSubscriberId,
                    tenantName,
                    TrimOrNull(input?.TenantCode, 64),
                    selection),
                ownerUserId,
                cancellationToken);

            if (tenantResult.ErrorCode is not null)
                return new(null, tenantResult.ErrorCode, tenantResult.ErrorMessage ?? "Failed to create tenant onboarding record.");

            linkedTenantId = tenantResult.Data?.Tenant?.Id.ToString();
            createdAccessRequestId = tenantResult.Data?.ApplicationRequests.FirstOrDefault()?.Id ?? createdAccessRequestId;
        }
        else if (!string.IsNullOrWhiteSpace(linkedTenantId) && selection is not null && Guid.TryParse(linkedTenantId, out var parsedTenant))
        {
            var reqResult = await onboardingCommand.SubmitTenantApplicationRequestsAsync(
                parsedTenant,
                new SubmitTenantApplicationRequestsRequest(selection),
                ownerUserId,
                cancellationToken);

            if (reqResult.ErrorCode is not null)
                return new(null, reqResult.ErrorCode, reqResult.ErrorMessage ?? "Failed to create pending application request.");

            createdAccessRequestId = reqResult.Data?.FirstOrDefault()?.Id ?? createdAccessRequestId;
        }

        // Links downstream records WITHOUT auto-activating subscription, payment, or access grants.
        var updated = await repository.LinkCustomerAsync(
            id,
            linkedSubscriberId,
            linkedTenantId,
            createdAccessRequestId,
            "EXISTING_CUSTOMER",
            TrimOrNull(input?.Comments, 2000) ?? "Downstream onboarding record created (pending approval).",
            actorId,
            cancellationToken);

        var enriched = (await EnrichRequestsAsync(new[] { updated! }, cancellationToken)).First();
        return new(enriched, null);
    }

    public async Task<SalesRequestOperationResult<SalesRequestDto>> ConvertAsync(
        string id,
        ConvertSalesRequestInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return new(null, "SALES_REQUEST_NOT_FOUND", "Sales request not found.");

        if (existing.Status != "QUALIFIED")
            return new(null, "INVALID_STATUS_TRANSITION", $"Sales request must be QUALIFIED before conversion (current: {existing.Status}).");

        var subscriberId = existing.ConvertedSubscriberId ?? existing.VerifiedSubscriberId;
        var tenantId = existing.ConvertedTenantId ?? existing.VerifiedTenantId;
        if (string.IsNullOrWhiteSpace(subscriberId) && string.IsNullOrWhiteSpace(tenantId))
            return new(null, "DOWNSTREAM_LINK_REQUIRED", "Link or create a customer/tenant record before converting this sales request.");

        var updated = await repository.MarkConvertedAsync(
            id,
            subscriberId,
            tenantId,
            existing.ConvertedAccessRequestId,
            TrimOrNull(input?.Comments, 2000),
            actorId,
            cancellationToken);

        var enriched = (await EnrichRequestsAsync(new[] { updated! }, cancellationToken)).First();
        return new(enriched, null);
    }

    private async Task<IReadOnlyCollection<SalesRequestDto>> EnrichRequestsAsync(
        IReadOnlyCollection<SalesRequestDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
            return items;

        var userIds = items
            .SelectMany(i => new[] { i.VerifiedUserId, i.AssignedToUserId })
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var usersById = userIds.Length == 0
            ? new Dictionary<string, AuthIdentitySummary>(StringComparer.Ordinal)
            : await authTenants.GetUsersByIdsAsync(userIds, cancellationToken);

        var tenantIdsNeeded = items
            .Select(i => i.VerifiedTenantId ?? i.ConvertedTenantId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var tenantsById = new Dictionary<string, OnboardingTenantDto>(StringComparer.OrdinalIgnoreCase);
        if (tenantIdsNeeded.Count > 0)
        {
            var allTenants = await authTenants.ListTenantsAsync(null, null, null, cancellationToken);
            foreach (var t in allTenants)
            {
                if (tenantIdsNeeded.Contains(t.Id.ToString()))
                    tenantsById[t.Id.ToString()] = t;
            }
        }

        return items.Select(item =>
        {
            var verifiedUserName = item.VerifiedUserId is not null && usersById.TryGetValue(item.VerifiedUserId, out var vu)
                ? vu.DisplayName
                : item.VerifiedUserDisplayName;
            var assigneeName = item.AssignedToUserId is not null && usersById.TryGetValue(item.AssignedToUserId, out var au)
                ? au.DisplayName
                : item.AssignedToDisplayName;
            var tenantLookupId = item.VerifiedTenantId ?? item.ConvertedTenantId;
            var tenantName = tenantLookupId is not null && tenantsById.TryGetValue(tenantLookupId, out var t)
                ? t.Name
                : item.VerifiedTenantName;

            return item with
            {
                VerifiedUserDisplayName = verifiedUserName,
                AssignedToDisplayName = assigneeName,
                VerifiedTenantName = tenantName
            };
        }).ToArray();
    }

    private static PublicSalesRequestConfirmationDto ToConfirmation(SalesRequestDto dto) => new(
        dto.Id,
        dto.RequestNumber,
        dto.Status,
        dto.ApplicationName,
        dto.PackageName,
        dto.BillingCycle,
        dto.RequestedSeats,
        dto.QuotedPrice,
        dto.Currency,
        dto.CreatedAt);

    private static string? TrimOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}
