using NexaService.Application.Features.Auth.Commands;

namespace NexaService.Application.Features.Apps;

public sealed record ApplicationSelectionRequest(
    string ApplicationId,
    string? PackageId,
    string? RequestedRole,
    DateTime? RequestedEnd,
    string? BillingCycle = null,
    int? RequestedSeats = null,
    string? Notes = null,
    string? ContactName = null,
    string? ContactEmail = null,
    decimal? ExpectedPrice = null,
    string? ExpectedCurrency = null);

public sealed record RevalidateSubscriptionPackageRequest(
    string ApplicationId,
    string PackageId,
    string? BillingCycle,
    int? RequestedSeats,
    decimal? ExpectedPrice,
    string? ExpectedCurrency);

public sealed record PackageRevalidationResultDto(
    bool Eligible,
    bool PriceChanged,
    string? ApplicationName,
    string? PackageCode,
    string? PackageName,
    string? PricingModel,
    string BillingCycle,
    decimal? CurrentPrice,
    decimal? CurrentMonthlyPrice,
    decimal? CurrentAnnualPrice,
    string Currency,
    int MinimumSeats,
    int MaximumUsers,
    int TrialDays,
    string? ReasonCode,
    string? Message);

public sealed record RegisterSubscriberRequest(
    string SubscriberType,
    string DisplayName,
    string? OrganizationName,
    string ContactEmail,
    string? InitialTenantName,
    string? InitialTenantCode,
    IReadOnlyCollection<ApplicationSelectionRequest>? Applications);

public sealed record RegisterTenantRequest(
    string SubscriberId,
    string Name,
    string? Code,
    IReadOnlyCollection<ApplicationSelectionRequest>? Applications);

public sealed record SubmitTenantApplicationRequestsRequest(
    IReadOnlyCollection<ApplicationSelectionRequest> Applications);

public sealed record ApprovalDecisionRequest(string? Comments);

public sealed record InviteTenantUserRequest(string EmailOrUserId, string? RoleCode);

public sealed record ApproveTenantUserRequest(string? RoleCode);

public sealed record AllocateTenantUserApplicationRequest(
    string ApplicationId,
    string UserId,
    string? RoleCode,
    DateTime? AllocationEnd);

public sealed record EligiblePackageOptionDto(
    string Id,
    string PackageCode,
    string PackageName,
    string Tier,
    int MinimumUsers,
    int MaximumUsers,
    decimal? MonthlyPrice,
    string? Currency);

public sealed record EligibleApplicationDto(
    string Id,
    string Code,
    string Name,
    string? Description,
    string? IconUrl,
    string Status,
    IReadOnlyCollection<EligiblePackageOptionDto> Packages);

public sealed record SubscriberDto(
    string Id,
    string OwnerUserId,
    string? OwnerDisplayName,
    string? OwnerEmail,
    string SubscriberType,
    string DisplayName,
    string? OrganizationName,
    string ContactEmail,
    string Status,
    string? ReviewedBy,
    DateTime? ReviewedAt,
    string? ReviewNotes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record OnboardingTenantDto(
    Guid Id,
    string? SubscriberId,
    string? OwnerUserId,
    string? OwnerDisplayName,
    string? OwnerEmail,
    string Code,
    string Name,
    string Status,
    string? ReviewedBy,
    DateTime? ReviewedAt,
    string? ReviewNotes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record PendingApplicationAccessRequestDto(
    string Id,
    string ApplicationId,
    string? ApplicationCode,
    string? ApplicationName,
    string TenantId,
    string? TenantName,
    string UserId,
    string? UserDisplayName,
    string? UserEmail,
    string? PackageId,
    string? PackageName,
    string? RequestedRole,
    DateTime RequestedStart,
    DateTime? RequestedEnd,
    string Status,
    DateTime RequestedAt,
    string? ReviewedBy,
    DateTime? ReviewedAt,
    string? ReviewNotes,
    string? RequestMessage = null);

public sealed record ApprovalHistoryDto(
    Guid Id,
    string EntityType,
    string EntityId,
    string? TenantId,
    string? ApplicationId,
    string Action,
    string? PreviousStatus,
    string NewStatus,
    string ActorUserId,
    string? ActorDisplayName,
    string? Comments,
    DateTime CreatedAt);

public sealed record PendingApprovalsSummaryDto(
    IReadOnlyCollection<SubscriberDto> Subscribers,
    IReadOnlyCollection<OnboardingTenantDto> Tenants,
    IReadOnlyCollection<PendingApplicationAccessRequestDto> ApplicationRequests,
    IReadOnlyCollection<ApprovalHistoryDto> History);

public sealed record RegistrationSubmissionResultDto(
    SubscriberDto? Subscriber,
    OnboardingTenantDto? Tenant,
    IReadOnlyCollection<PendingApplicationAccessRequestDto> ApplicationRequests);

public sealed record TenantMemberDto(
    Guid MembershipId,
    Guid TenantId,
    string UserId,
    string Email,
    string DisplayName,
    string Status,
    IReadOnlyCollection<string> TenantRoles,
    IReadOnlyCollection<string> AllocatedApplicationIds,
    DateTime JoinedAt);

public sealed record DashboardApplicationDto(
    string ApplicationId,
    string ApplicationCode,
    string ApplicationName,
    string? IconUrl,
    string TenantId,
    string TenantName,
    string? PackageId,
    string? PackageCode,
    string? PackageName,
    string AccessStatus,
    string SubscriptionStatus,
    DateTime? ExpiresAt,
    bool ExpiringSoon,
    string? LaunchUrl,
    bool CanManageUsers,
    string? RequestedRole,
    string? ReviewNotes);

public sealed record LaunchAuthorizationResult(
    bool Allowed,
    string? LaunchUrl,
    string? ReasonCode,
    string? Message);

public sealed record AuthIdentitySummary(
    string UserId,
    string Email,
    string DisplayName,
    string Status);

public sealed record CreateAuthTenantRecord(
    string? SubscriberId,
    string OwnerUserId,
    string Code,
    string Name,
    string Status);

public sealed record OnboardingOperationResult<T>(
    T? Data,
    string? ErrorCode,
    string? ErrorMessage = null);

public interface IAuthTenantRepository
{
    Task<AuthIdentitySummary?> GetUserByIdAsync(string userId, CancellationToken cancellationToken);
    Task<AuthIdentitySummary?> FindUserByEmailOrIdAsync(string emailOrUserId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, AuthIdentitySummary>> GetUsersByIdsAsync(IEnumerable<string> userIds, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsAsync(string? ownerUserId, string? subscriberId, string? status, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<OnboardingTenantDto>> ListTenantsForUserAsync(string userId, CancellationToken cancellationToken);
    Task<OnboardingTenantDto?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<OnboardingTenantDto>> CreateTenantAsync(CreateAuthTenantRecord request, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<OnboardingTenantDto>> UpdateTenantApprovalStatusAsync(Guid tenantId, string targetStatus, string actorId, string? reviewNotes, CancellationToken cancellationToken);
    Task<bool> IsTenantAdminAsync(Guid tenantId, string userId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<Guid>> GetActiveAdminTenantIdsAsync(string userId, CancellationToken cancellationToken);
    Task<bool> IsActiveTenantMemberAsync(Guid tenantId, string userId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<TenantMemberDto>> ListTenantMembersAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<TenantMemberDto>> InviteMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<TenantMemberDto>> ApproveMemberAsync(Guid tenantId, string targetUserId, string? roleCode, string actorId, CancellationToken cancellationToken);
}

public interface ISubscriberOnboardingRepository
{
    Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyCollection<SubscriberDto>> ListSubscribersAsync(string? ownerUserId, string? status, CancellationToken cancellationToken);
    Task<SubscriberDto?> GetSubscriberByIdAsync(string subscriberId, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<SubscriberDto>> CreateSubscriberAsync(string ownerUserId, string subscriberType, string displayName, string? organizationName, string contactEmail, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(string subscriberId, bool approve, string actorId, string? comments, CancellationToken cancellationToken);
    Task RecordApprovalHistoryAsync(string entityType, string entityId, string? tenantId, string? applicationId, string action, string? previousStatus, string newStatus, string actorUserId, string? comments, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ApprovalHistoryDto>> ListApprovalHistoryAsync(string? entityType, string? entityId, string? tenantId, int limit, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitApplicationRequestsAsync(
        string tenantId,
        string subscriberOwnerUserId,
        IReadOnlyCollection<ApplicationSelectionRequest> applications,
        string actorId,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> ListApplicationRequestsAsync(string? status, CancellationToken cancellationToken);
    Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(
        string requestId,
        string? tenantOwnerUserId,
        bool isTenantActive,
        string actorId,
        string? comments,
        CancellationToken cancellationToken);
    Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(
        string requestId,
        string actorId,
        string? comments,
        CancellationToken cancellationToken);
    Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserToApplicationAsync(
        string tenantId,
        string applicationId,
        string targetUserId,
        string? roleCode,
        DateTime? allocationEnd,
        string actorId,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, IReadOnlyCollection<string>>> ListTenantAllocatedApplicationsByUserAsync(string tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<DashboardApplicationDto>> ListDashboardApplicationsAsync(
        string userId,
        IReadOnlyCollection<OnboardingTenantDto> userTenants,
        IReadOnlySet<Guid> adminTenantIds,
        CancellationToken cancellationToken);
    Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(
        string userId,
        OnboardingTenantDto tenant,
        string applicationId,
        CancellationToken cancellationToken);
    Task<PackageRevalidationResultDto> RevalidatePackageAsync(
        RevalidateSubscriptionPackageRequest request,
        CancellationToken cancellationToken);
}

public sealed class SubscriberTenantOnboardingCommand
{
    public const string SubscriberTypeLookupCategory = "SUBSCRIBER_TYPE";

    private readonly ISubscriberOnboardingRepository onboarding;
    private readonly IAuthTenantRepository authTenants;
    private readonly LookupQuery lookups;

    public SubscriberTenantOnboardingCommand(
        ISubscriberOnboardingRepository onboarding,
        IAuthTenantRepository authTenants,
        LookupQuery lookups)
    {
        this.onboarding = onboarding;
        this.authTenants = authTenants;
        this.lookups = lookups;
    }

    public Task<IReadOnlyCollection<EligibleApplicationDto>> ListEligibleApplicationsAsync(CancellationToken cancellationToken)
        => onboarding.ListEligibleApplicationsAsync(cancellationToken);

    public Task<PackageRevalidationResultDto> RevalidateSubscriptionPackageAsync(
        RevalidateSubscriptionPackageRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.ApplicationId) ||
            string.IsNullOrWhiteSpace(request.PackageId))
        {
            return Task.FromResult(new PackageRevalidationResultDto(
                Eligible: false,
                PriceChanged: false,
                ApplicationName: null,
                PackageCode: null,
                PackageName: null,
                PricingModel: null,
                BillingCycle: request?.BillingCycle ?? "MONTHLY",
                CurrentPrice: null,
                CurrentMonthlyPrice: null,
                CurrentAnnualPrice: null,
                Currency: "USD",
                MinimumSeats: 1,
                MaximumUsers: 0,
                TrialDays: 0,
                ReasonCode: "VALIDATION_ERROR",
                Message: "ApplicationId and PackageId are required."));
        }

        return onboarding.RevalidatePackageAsync(request, cancellationToken);
    }

    public async Task<IReadOnlyCollection<SubscriberDto>> ListMySubscribersAsync(string actorId, CancellationToken cancellationToken)
    {
        var list = await onboarding.ListSubscribersAsync(actorId, null, cancellationToken);
        return await EnrichSubscribersAsync(list, cancellationToken);
    }

    public async Task<IReadOnlyCollection<OnboardingTenantDto>> ListMyTenantsAsync(string actorId, CancellationToken cancellationToken)
    {
        var list = await authTenants.ListTenantsForUserAsync(actorId, cancellationToken);
        return await EnrichTenantsAsync(list, cancellationToken);
    }

    public async Task<OnboardingOperationResult<RegistrationSubmissionResultDto>> RegisterSubscriberAsync(
        RegisterSubscriberRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var actor = await authTenants.GetUserByIdAsync(actorId, cancellationToken);
        if (actor is null || !string.Equals(actor.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return new(null, "UNAUTHORIZED", "Authenticated user account is not active.");

        var normalizedType = (request.SubscriberType ?? string.Empty).Trim().ToUpperInvariant();
        var subscriberTypes = await lookups.GetActiveCategoryAsync(SubscriberTypeLookupCategory, cancellationToken);
        var matchedType = subscriberTypes?.Values.FirstOrDefault(v =>
            v.IsActive && string.Equals(v.Code, normalizedType, StringComparison.OrdinalIgnoreCase));
        if (matchedType is null)
            return new(null, "INVALID_SUBSCRIBER_TYPE", "Subscriber type is not an active lookup value.");

        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length is < 2 or > 200)
            return new(null, "INVALID_DISPLAY_NAME", "Subscriber display name must be between 2 and 200 characters.");

        if (string.Equals(matchedType.Code, "ORGANIZATION", StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(request.OrganizationName))
            return new(null, "ORGANIZATION_NAME_REQUIRED", "Organization name is required for organization subscribers.");

        var contactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? actor.Email : request.ContactEmail.Trim().ToLowerInvariant();
        if (!contactEmail.Contains('@') || contactEmail.Length > 255)
            return new(null, "INVALID_EMAIL", "A valid contact email is required.");

        var subscriberResult = await onboarding.CreateSubscriberAsync(
            actorId,
            matchedType.Code,
            displayName,
            string.IsNullOrWhiteSpace(request.OrganizationName) ? null : request.OrganizationName.Trim(),
            contactEmail,
            cancellationToken);
        if (subscriberResult.ErrorCode is not null || subscriberResult.Data is null)
            return new(null, subscriberResult.ErrorCode, subscriberResult.ErrorMessage);

        OnboardingTenantDto? createdTenant = null;
        IReadOnlyCollection<PendingApplicationAccessRequestDto> appRequests = Array.Empty<PendingApplicationAccessRequestDto>();

        var tenantName = string.IsNullOrWhiteSpace(request.InitialTenantName)
            ? (string.IsNullOrWhiteSpace(request.OrganizationName) ? displayName : request.OrganizationName.Trim())
            : request.InitialTenantName.Trim();

        var tenantCode = BuildTenantCode(request.InitialTenantCode, tenantName);
        var tenantResult = await authTenants.CreateTenantAsync(
            new CreateAuthTenantRecord(subscriberResult.Data.Id, actorId, tenantCode, tenantName, "PENDING"),
            cancellationToken);
        if (tenantResult.ErrorCode is not null || tenantResult.Data is null)
            return new(null, tenantResult.ErrorCode, tenantResult.ErrorMessage);

        createdTenant = tenantResult.Data;
        await onboarding.RecordApprovalHistoryAsync(
            "TENANT",
            createdTenant.Id.ToString(),
            createdTenant.Id.ToString(),
            null,
            "SUBMITTED",
            null,
            "PENDING",
            actorId,
            "Tenant registered with subscriber onboarding.",
            cancellationToken);

        if (request.Applications is { Count: > 0 })
        {
            var appReqResult = await onboarding.SubmitApplicationRequestsAsync(
                createdTenant.Id.ToString(),
                actorId,
                request.Applications,
                actorId,
                cancellationToken);
            if (appReqResult.ErrorCode is not null || appReqResult.Data is null)
                return new(null, appReqResult.ErrorCode, appReqResult.ErrorMessage);

            appRequests = appReqResult.Data;
        }

        return new(new RegistrationSubmissionResultDto(subscriberResult.Data, createdTenant, appRequests), null);
    }

    public async Task<OnboardingOperationResult<RegistrationSubmissionResultDto>> RegisterAdditionalTenantAsync(
        RegisterTenantRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (string.IsNullOrWhiteSpace(request.SubscriberId))
            return new(null, "SUBSCRIBER_REQUIRED", "Subscriber ID is required.");

        var subscriber = await onboarding.GetSubscriberByIdAsync(request.SubscriberId.Trim(), cancellationToken);
        if (subscriber is null)
            return new(null, "SUBSCRIBER_NOT_FOUND", "Subscriber not found.");
        if (!string.Equals(subscriber.OwnerUserId, actorId, StringComparison.Ordinal))
            return new(null, "FORBIDDEN", "Only the subscriber owner can register additional tenants for this subscriber.");
        if (subscriber.Status is not "ACTIVE" and not "PENDING")
            return new(null, "SUBSCRIBER_NOT_ELIGIBLE", "Subscriber status does not permit creating additional tenants.");

        var tenantName = request.Name?.Trim() ?? string.Empty;
        if (tenantName.Length is < 2 or > 200)
            return new(null, "INVALID_TENANT_NAME", "Tenant name must be between 2 and 200 characters.");

        var tenantCode = BuildTenantCode(request.Code, tenantName);
        var tenantResult = await authTenants.CreateTenantAsync(
            new CreateAuthTenantRecord(subscriber.Id, actorId, tenantCode, tenantName, "PENDING"),
            cancellationToken);
        if (tenantResult.ErrorCode is not null || tenantResult.Data is null)
            return new(null, tenantResult.ErrorCode, tenantResult.ErrorMessage);

        var createdTenant = tenantResult.Data;
        await onboarding.RecordApprovalHistoryAsync(
            "TENANT",
            createdTenant.Id.ToString(),
            createdTenant.Id.ToString(),
            null,
            "SUBMITTED",
            null,
            "PENDING",
            actorId,
            "Additional tenant registered by existing subscriber.",
            cancellationToken);

        IReadOnlyCollection<PendingApplicationAccessRequestDto> appRequests = Array.Empty<PendingApplicationAccessRequestDto>();
        if (request.Applications is { Count: > 0 })
        {
            var appReqResult = await onboarding.SubmitApplicationRequestsAsync(
                createdTenant.Id.ToString(),
                actorId,
                request.Applications,
                actorId,
                cancellationToken);
            if (appReqResult.ErrorCode is not null || appReqResult.Data is null)
                return new(null, appReqResult.ErrorCode, appReqResult.ErrorMessage);

            appRequests = appReqResult.Data;
        }

        return new(new RegistrationSubmissionResultDto(subscriber, createdTenant, appRequests), null);
    }

    public async Task<OnboardingOperationResult<IReadOnlyCollection<PendingApplicationAccessRequestDto>>> SubmitTenantApplicationRequestsAsync(
        Guid tenantId,
        SubmitTenantApplicationRequestsRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (request.Applications is null || request.Applications.Count == 0)
            return new(null, "APPLICATIONS_REQUIRED", "Select at least one application.");

        var tenant = await authTenants.GetTenantByIdAsync(tenantId, cancellationToken);
        if (tenant is null)
            return new(null, "TENANT_NOT_FOUND", "Tenant not found.");

        var isTenantAdmin = await authTenants.IsTenantAdminAsync(tenantId, actorId, cancellationToken);
        if (!isTenantAdmin && !string.Equals(tenant.OwnerUserId, actorId, StringComparison.Ordinal))
            return new(null, "FORBIDDEN", "Only a tenant owner or administrator can request applications for this tenant.");

        return await onboarding.SubmitApplicationRequestsAsync(
            tenantId.ToString(),
            tenant.OwnerUserId ?? actorId,
            request.Applications,
            actorId,
            cancellationToken);
    }

    public async Task<PendingApprovalsSummaryDto> GetPendingApprovalsAsync(string? status, CancellationToken cancellationToken)
    {
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? "PENDING" : status.Trim().ToUpperInvariant();
        var subscribers = await onboarding.ListSubscribersAsync(null, normalizedStatus, cancellationToken);
        var tenants = await authTenants.ListTenantsAsync(null, null, normalizedStatus, cancellationToken);
        var appRequests = await onboarding.ListApplicationRequestsAsync(normalizedStatus, cancellationToken);
        var history = await onboarding.ListApprovalHistoryAsync(null, null, null, 100, cancellationToken);

        var enrichedSubscribers = await EnrichSubscribersAsync(subscribers, cancellationToken);
        var enrichedTenants = await EnrichTenantsAsync(tenants, cancellationToken);
        var enrichedAppRequests = await EnrichAppRequestsAsync(appRequests, cancellationToken);
        var enrichedHistory = await EnrichHistoryAsync(history, cancellationToken);

        return new PendingApprovalsSummaryDto(enrichedSubscribers, enrichedTenants, enrichedAppRequests, enrichedHistory);
    }

    public async Task<IReadOnlyCollection<ApprovalHistoryDto>> GetApprovalHistoryAsync(
        string? entityType,
        string? entityId,
        string? tenantId,
        CancellationToken cancellationToken)
    {
        var history = await onboarding.ListApprovalHistoryAsync(entityType, entityId, tenantId, 200, cancellationToken);
        return await EnrichHistoryAsync(history, cancellationToken);
    }

    public async Task<OnboardingOperationResult<SubscriberDto>> DecideSubscriberAsync(
        string subscriberId,
        bool approve,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var result = await onboarding.DecideSubscriberAsync(subscriberId, approve, actorId, comments, cancellationToken);
        if (result.Data is not null)
        {
            var enriched = await EnrichSubscribersAsync(new[] { result.Data }, cancellationToken);
            return new(enriched.First(), null);
        }
        return result;
    }

    public async Task<OnboardingOperationResult<OnboardingTenantDto>> DecideTenantAsync(
        Guid tenantId,
        bool approve,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var existing = await authTenants.GetTenantByIdAsync(tenantId, cancellationToken);
        if (existing is null)
            return new(null, "TENANT_NOT_FOUND", "Tenant not found.");
        if (!string.Equals(existing.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            return new(null, "ALREADY_PROCESSED", "Tenant registration has already been processed.");

        if (approve && !string.IsNullOrWhiteSpace(existing.SubscriberId))
        {
            var subscriber = await onboarding.GetSubscriberByIdAsync(existing.SubscriberId, cancellationToken);
            if (subscriber is not null && !string.Equals(subscriber.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
                return new(null, "SUBSCRIBER_NOT_ACTIVE", "Approve and activate the parent subscriber before activating this tenant.");
        }

        var targetStatus = approve ? "ACTIVE" : "CLOSED";
        var updated = await authTenants.UpdateTenantApprovalStatusAsync(tenantId, targetStatus, actorId, comments, cancellationToken);
        if (updated.ErrorCode is not null || updated.Data is null)
            return updated;

        await onboarding.RecordApprovalHistoryAsync(
            "TENANT",
            tenantId.ToString(),
            tenantId.ToString(),
            null,
            approve ? "APPROVED" : "REJECTED",
            existing.Status,
            targetStatus,
            actorId,
            comments,
            cancellationToken);

        var enriched = await EnrichTenantsAsync(new[] { updated.Data }, cancellationToken);
        return new(enriched.First(), null);
    }

    public async Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> ApproveApplicationRequestAsync(
        string requestId,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var pending = await onboarding.ListApplicationRequestsAsync(null, cancellationToken);
        var match = pending.FirstOrDefault(item => item.Id == requestId);
        if (match is null)
            return new(null, "ACCESS_REQUEST_NOT_FOUND", "Application access request not found.");
        if (!string.Equals(match.Status, "PENDING", StringComparison.OrdinalIgnoreCase))
            return new(null, "ALREADY_PROCESSED", "Application access request has already been processed.");

        var tenantActive = false;
        string? tenantOwnerUserId = null;
        if (Guid.TryParse(match.TenantId, out var tenantGuid))
        {
            var tenant = await authTenants.GetTenantByIdAsync(tenantGuid, cancellationToken);
            tenantActive = tenant is not null && string.Equals(tenant.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase);
            tenantOwnerUserId = tenant?.OwnerUserId;
        }

        if (!tenantActive)
            return new(null, "TENANT_NOT_ACTIVE", "Tenant must be active before approving application access.");

        var result = await onboarding.ApproveApplicationRequestAsync(requestId, tenantOwnerUserId, tenantActive, actorId, comments, cancellationToken);
        if (result.Data is not null)
        {
            var enriched = await EnrichAppRequestsAsync(new[] { result.Data }, cancellationToken);
            return new(enriched.First(), null);
        }
        return result;
    }

    public async Task<OnboardingOperationResult<PendingApplicationAccessRequestDto>> RejectApplicationRequestAsync(
        string requestId,
        string? comments,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var result = await onboarding.RejectApplicationRequestAsync(requestId, actorId, comments, cancellationToken);
        if (result.Data is not null)
        {
            var enriched = await EnrichAppRequestsAsync(new[] { result.Data }, cancellationToken);
            return new(enriched.First(), null);
        }
        return result;
    }

    public async Task<OnboardingOperationResult<IReadOnlyCollection<TenantMemberDto>>> ListTenantMembersAsync(
        Guid tenantId,
        string actorId,
        bool isPlatformAdmin,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        if (!isPlatformAdmin && !await authTenants.IsTenantAdminAsync(tenantId, actorId, cancellationToken))
            return new(null, "FORBIDDEN", "Tenant administrator access is required.");

        var members = await authTenants.ListTenantMembersAsync(tenantId, cancellationToken);
        var allocationsByUser = await onboarding.ListTenantAllocatedApplicationsByUserAsync(tenantId.ToString(), cancellationToken);
        var enriched = members.Select(member => member with
        {
            AllocatedApplicationIds = allocationsByUser.TryGetValue(member.UserId, out var appIds)
                ? appIds
                : Array.Empty<string>()
        }).ToArray();

        return new(enriched, null);
    }

    public async Task<OnboardingOperationResult<TenantMemberDto>> InviteTenantMemberAsync(
        Guid tenantId,
        InviteTenantUserRequest request,
        string actorId,
        bool isPlatformAdmin,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (!isPlatformAdmin && !await authTenants.IsTenantAdminAsync(tenantId, actorId, cancellationToken))
            return new(null, "FORBIDDEN", "Tenant administrator access is required.");

        var tenant = await authTenants.GetTenantByIdAsync(tenantId, cancellationToken);
        if (tenant is null || !string.Equals(tenant.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return new(null, "TENANT_NOT_ACTIVE", "Tenant must be active before inviting members.");

        var targetUser = await authTenants.FindUserByEmailOrIdAsync(request.EmailOrUserId, cancellationToken);
        if (targetUser is null)
            return new(null, "USER_NOT_FOUND", "Registered user not found in identity service.");

        return await authTenants.InviteMemberAsync(tenantId, targetUser.UserId, request.RoleCode, actorId, cancellationToken);
    }

    public async Task<OnboardingOperationResult<TenantMemberDto>> ApproveTenantMemberAsync(
        Guid tenantId,
        string targetUserId,
        ApproveTenantUserRequest? request,
        string actorId,
        bool isPlatformAdmin,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (!isPlatformAdmin && !await authTenants.IsTenantAdminAsync(tenantId, actorId, cancellationToken))
            return new(null, "FORBIDDEN", "Tenant administrator access is required.");

        return await authTenants.ApproveMemberAsync(tenantId, targetUserId, request?.RoleCode, actorId, cancellationToken);
    }

    public async Task<OnboardingOperationResult<ApplicationAllocationDto>> AllocateTenantUserAsync(
        Guid tenantId,
        AllocateTenantUserApplicationRequest request,
        string actorId,
        bool isPlatformAdmin,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (!isPlatformAdmin && !await authTenants.IsTenantAdminAsync(tenantId, actorId, cancellationToken))
            return new(null, "FORBIDDEN", "Tenant administrator access is required.");

        var tenant = await authTenants.GetTenantByIdAsync(tenantId, cancellationToken);
        if (tenant is null || !string.Equals(tenant.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return new(null, "TENANT_NOT_ACTIVE", "Tenant must be active to allocate users.");

        var isMember = await authTenants.IsActiveTenantMemberAsync(tenantId, request.UserId, cancellationToken);
        if (!isMember)
            return new(null, "TENANT_ISOLATION_VIOLATION", "User must be an active member of this tenant before allocation.");

        return await onboarding.AllocateTenantUserToApplicationAsync(
            tenantId.ToString(),
            request.ApplicationId,
            request.UserId,
            request.RoleCode,
            request.AllocationEnd,
            actorId,
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<DashboardApplicationDto>> GetUserDashboardApplicationsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return Array.Empty<DashboardApplicationDto>();

        var tenants = await authTenants.ListTenantsForUserAsync(userId, cancellationToken);
        var adminTenantIds = (await authTenants.GetActiveAdminTenantIdsAsync(userId, cancellationToken)).ToHashSet();
        return await onboarding.ListDashboardApplicationsAsync(userId, tenants, adminTenantIds, cancellationToken);
    }

    public async Task<LaunchAuthorizationResult> AuthorizeLaunchAsync(
        string userId,
        Guid tenantId,
        string applicationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return new(false, null, "UNAUTHORIZED", "Authentication required.");

        var tenant = await authTenants.GetTenantByIdAsync(tenantId, cancellationToken);
        if (tenant is null)
            return new(false, null, "TENANT_NOT_FOUND", "Tenant not found.");
        if (!string.Equals(tenant.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            return new(false, null, "TENANT_NOT_ACTIVE", "Tenant is not active.");

        var isMember = await authTenants.IsActiveTenantMemberAsync(tenantId, userId, cancellationToken);
        if (!isMember && !string.Equals(tenant.OwnerUserId, userId, StringComparison.Ordinal))
            return new(false, null, "TENANT_ISOLATION_VIOLATION", "User does not belong to this tenant.");

        return await onboarding.AuthorizeLaunchAsync(userId, tenant, applicationId, cancellationToken);
    }

    private static string BuildTenantCode(string? requestedCode, string name)
    {
        if (!string.IsNullOrWhiteSpace(requestedCode))
        {
            var cleaned = System.Text.RegularExpressions.Regex.Replace(requestedCode.Trim().ToUpperInvariant(), @"[^A-Z0-9-]+", "-").Trim('-');
            if (cleaned.Length >= 2)
                return cleaned[..Math.Min(cleaned.Length, 48)];
        }

        var slug = System.Text.RegularExpressions.Regex.Replace(name.Trim().ToUpperInvariant(), @"[^A-Z0-9]+", "-").Trim('-');
        if (string.IsNullOrEmpty(slug))
            slug = "TENANT";
        if (slug.Length > 24)
            slug = slug[..24].Trim('-');
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"{slug}-{suffix}";
    }

    private async Task<IReadOnlyCollection<SubscriberDto>> EnrichSubscribersAsync(
        IReadOnlyCollection<SubscriberDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return items;
        var users = await authTenants.GetUsersByIdsAsync(items.Select(item => item.OwnerUserId), cancellationToken);
        return items.Select(item => users.TryGetValue(item.OwnerUserId, out var user)
            ? item with { OwnerDisplayName = user.DisplayName, OwnerEmail = user.Email }
            : item).ToArray();
    }

    private async Task<IReadOnlyCollection<OnboardingTenantDto>> EnrichTenantsAsync(
        IReadOnlyCollection<OnboardingTenantDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return items;
        var ownerIds = items.Where(item => !string.IsNullOrWhiteSpace(item.OwnerUserId)).Select(item => item.OwnerUserId!).ToArray();
        var users = await authTenants.GetUsersByIdsAsync(ownerIds, cancellationToken);
        return items.Select(item => !string.IsNullOrWhiteSpace(item.OwnerUserId) && users.TryGetValue(item.OwnerUserId, out var user)
            ? item with { OwnerDisplayName = user.DisplayName, OwnerEmail = user.Email }
            : item).ToArray();
    }

    private async Task<IReadOnlyCollection<PendingApplicationAccessRequestDto>> EnrichAppRequestsAsync(
        IReadOnlyCollection<PendingApplicationAccessRequestDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return items;
        var users = await authTenants.GetUsersByIdsAsync(items.Select(item => item.UserId), cancellationToken);
        var tenants = await authTenants.ListTenantsAsync(null, null, null, cancellationToken);
        var tenantMap = tenants.ToDictionary(item => item.Id.ToString(), item => item.Name, StringComparer.OrdinalIgnoreCase);

        return items.Select(item =>
        {
            users.TryGetValue(item.UserId, out var user);
            tenantMap.TryGetValue(item.TenantId, out var tenantName);
            return item with
            {
                UserDisplayName = user?.DisplayName ?? item.UserDisplayName,
                UserEmail = user?.Email ?? item.UserEmail,
                TenantName = tenantName ?? item.TenantName
            };
        }).ToArray();
    }

    private async Task<IReadOnlyCollection<ApprovalHistoryDto>> EnrichHistoryAsync(
        IReadOnlyCollection<ApprovalHistoryDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return items;
        var users = await authTenants.GetUsersByIdsAsync(items.Select(item => item.ActorUserId), cancellationToken);
        return items.Select(item => users.TryGetValue(item.ActorUserId, out var user)
            ? item with { ActorDisplayName = user.DisplayName }
            : item).ToArray();
    }
}
