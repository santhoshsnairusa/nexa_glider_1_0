namespace NexaService.Application.Features.Apps;

public sealed record ApplicationDetailsDto(
    string Id,
    string Code,
    string Name,
    string? Description,
    string? ShortDescription,
    string? Url,
    string? Logo,
    string? Type,
    string? Category,
    string? ApplicationCategoryId,
    string? ApplicationTypeId,
    string? InitiativeTypeId,
    string Status,
    string PublicationStatus,
    bool IsPubliclyVisible,
    string OwnerId,
    string CreatedBy,
    string UpdatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? OwnerEmail = null,
    string? OwnerDisplayName = null,
    string? OwnerFirstName = null,
    string? OwnerLastName = null);

public sealed record UpdateApplicationRequest(
    string? Name = null,
    string? Type = null,
    string? Category = null,
    string? ApplicationCategoryId = null,
    string? ApplicationTypeId = null,
    string? InitiativeTypeId = null,
    string? ShortDescription = null,
    string? Description = null,
    string? Url = null,
    string? Logo = null,
    string? Status = null,
    string? PublicationStatus = null,
    bool? IsPubliclyVisible = null,
    IReadOnlyCollection<string>? UserIds = null,
    string? OwnerId = null);

public sealed record ApplicationUserDetailDto(
    string Id,
    string ApplicationId,
    string NexaAuthUserId,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? Email = null,
    string? DisplayName = null,
    string? FirstName = null,
    string? LastName = null,
    string? UserNumber = null);

public sealed record SelectableApplicationUserDto(
    string Id,
    string UserNumber,
    string Email,
    string? DisplayName,
    string? FirstName,
    string? LastName,
    string Status);

public sealed record PagedSelectableApplicationUsersDto(
    IReadOnlyCollection<SelectableApplicationUserDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ApplicationActiveSubscriptionSummary(
    string Id,
    string TenantId,
    string? SubscriberUserId);

public sealed record ApplicationActiveAllocationSummary(
    string UserId,
    string TenantId,
    string SubscriptionId,
    string? RoleId);

public sealed record ApplicationScopeContextDto(
    ApplicationDetailsDto Application,
    IReadOnlyCollection<ApplicationActiveSubscriptionSummary> ActiveSubscriptions,
    IReadOnlyCollection<ApplicationActiveAllocationSummary> ActiveAllocations,
    IReadOnlyCollection<ApplicationUserDto> ExistingUsers);

public enum ApplicationAdminScopeKind
{
    None = 0,
    PlatformAdmin = 1,
    ApplicationAdmin = 2
}

public sealed record ActorApplicationScopeDto(
    ApplicationAdminScopeKind ScopeKind,
    IReadOnlyCollection<string> PermittedTenantIds,
    IReadOnlyCollection<string> MatchedAuthApplicationIds);

public sealed record AdministeredApplicationsDto(
    bool IsActive,
    bool IsPlatformAdmin,
    IReadOnlyCollection<string> ApplicationIds,
    IReadOnlyCollection<string> ApplicationCodes);

public sealed record ApplicationOperationResult<T>(
    T? Data,
    string? ErrorCode,
    string? ErrorMessage = null);

public interface IApplicationManagementRepository
{
    Task<IReadOnlyCollection<ApplicationDetailsDto>> ListApplicationsAsync(
        string? search,
        IReadOnlyCollection<string>? allowedApplicationIds,
        IReadOnlyCollection<string>? allowedApplicationCodes,
        CancellationToken cancellationToken);

    Task<ApplicationDetailsDto?> GetByIdAsync(string applicationId, CancellationToken cancellationToken);
    Task<string?> GetCodeByIdAsync(string applicationId, CancellationToken cancellationToken);
    Task<ApplicationScopeContextDto?> GetApplicationContextAsync(string applicationId, CancellationToken cancellationToken);

    Task<ApplicationDetailsDto?> UpdateWithUsersAsync(
        string applicationId,
        UpdateApplicationRequest request,
        string actorId,
        IReadOnlyCollection<string>? userIdsToAdd,
        IReadOnlyCollection<string>? userIdsToRemove,
        string? auditTenantId,
        CancellationToken cancellationToken);
}

public interface IApplicationUserScopeAuthRepository
{
    Task<AdministeredApplicationsDto> GetAdministeredApplicationsAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<string>> ResolveApplicationAdminRoleIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        CancellationToken cancellationToken);

    Task<ActorApplicationScopeDto> ResolveActorScopeAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        string applicationCode,
        IReadOnlyCollection<string> activeSubscribedTenantIds,
        IReadOnlyCollection<string> actorAdminAllocationTenantIds,
        CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ResolvePlatformEligibleUserIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        IReadOnlyCollection<string> activeSubscribedTenantIds,
        IReadOnlyCollection<string> activeSubscriptionIds,
        IReadOnlyCollection<string> subscriberUserIds,
        IReadOnlyCollection<string> appAdminAllocationUserIds,
        CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ResolveApplicationAdminEligibleUserIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        IReadOnlyCollection<string> permittedTenantIds,
        IReadOnlyCollection<string> activeSubscriptionIds,
        IReadOnlyCollection<string> subscriberUserIds,
        IReadOnlyCollection<string> allocatedUserIdsInPermittedTenants,
        IReadOnlyCollection<string> existingApplicationUserIds,
        CancellationToken cancellationToken);

    Task<PagedSelectableApplicationUsersDto> SearchUsersByIdsAsync(
        IReadOnlyCollection<string> allowedUserIds,
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, SelectableApplicationUserDto>> GetUsersByIdsAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken);
}

public sealed class ApplicationManagementCommand
{
    private static readonly HashSet<string> AllowedPublicationStatuses = new(StringComparer.Ordinal)
    {
        "DRAFT", "IN_REVIEW", "PUBLISHED", "UNPUBLISHED", "ARCHIVED"
    };

    private static readonly HashSet<string> ApplicationAdminRoleCodes = new(StringComparer.Ordinal)
    {
        "APPLICATION_ADMIN", "NEXA_APPS_ADMIN"
    };

    private readonly IApplicationManagementRepository applications;
    private readonly IApplicationUserScopeAuthRepository authScope;

    public ApplicationManagementCommand(
        IApplicationManagementRepository applications,
        IApplicationUserScopeAuthRepository authScope)
    {
        this.applications = applications;
        this.authScope = authScope;
    }

    public async Task<ApplicationOperationResult<IReadOnlyCollection<ApplicationDetailsDto>>> ListApplicationsAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string? search,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");

        var administered = await authScope.GetAdministeredApplicationsAsync(actorId, jwtRoles, cancellationToken);
        if (!administered.IsActive)
            return new(null, "FORBIDDEN", "Administrator account is not active.");

        if (administered.IsPlatformAdmin)
        {
            var all = await applications.ListApplicationsAsync(search, null, null, cancellationToken);
            return new(await EnrichOwnersAsync(all, cancellationToken), null);
        }

        if (administered.ApplicationIds.Count == 0 && administered.ApplicationCodes.Count == 0)
            return new(null, "FORBIDDEN", "Administrator does not have access to manage applications.");

        var scoped = await applications.ListApplicationsAsync(
            search,
            administered.ApplicationIds,
            administered.ApplicationCodes,
            cancellationToken);
        return new(await EnrichOwnersAsync(scoped, cancellationToken), null);
    }

    public async Task<ApplicationOperationResult<ApplicationDetailsDto>> GetApplicationAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        CancellationToken cancellationToken)
    {
        var resolved = await ResolveScopeAndContextAsync(actorId, jwtRoles, applicationId, cancellationToken);
        if (resolved.ErrorCode is not null)
            return new(null, resolved.ErrorCode, resolved.ErrorMessage);

        return new(await EnrichOwnerAsync(resolved.Context!.Application, cancellationToken), null);
    }

    public async Task<ApplicationOperationResult<IReadOnlyCollection<ApplicationUserDetailDto>>> ListScopedUsersAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        CancellationToken cancellationToken)
    {
        var resolved = await ResolveScopeAndContextAsync(actorId, jwtRoles, applicationId, cancellationToken);
        if (resolved.ErrorCode is not null)
            return new(null, resolved.ErrorCode, resolved.ErrorMessage);

        var permittedUserIds = await ResolvePermittedUserIdsAsync(resolved.Context!, resolved.Scope!, resolved.AdminRoleIds!, cancellationToken);
        var visibleUsers = resolved.Context!.ExistingUsers
            .Where(user => permittedUserIds.Contains(user.NexaAuthUserId))
            .ToArray();

        if (visibleUsers.Length == 0)
            return new(Array.Empty<ApplicationUserDetailDto>(), null);

        var profiles = await authScope.GetUsersByIdsAsync(
            visibleUsers.Select(user => user.NexaAuthUserId).Distinct(StringComparer.Ordinal).ToArray(),
            cancellationToken);

        var result = visibleUsers.Select(user =>
        {
            profiles.TryGetValue(user.NexaAuthUserId, out var profile);
            return new ApplicationUserDetailDto(
                user.Id,
                user.ApplicationId,
                user.NexaAuthUserId,
                user.CreatedBy,
                user.CreatedAt,
                user.UpdatedAt,
                profile?.Email,
                profile?.DisplayName,
                profile?.FirstName,
                profile?.LastName,
                profile?.UserNumber);
        }).ToArray();

        return new(result, null);
    }

    public async Task<ApplicationOperationResult<PagedSelectableApplicationUsersDto>> SearchEligibleUsersAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var resolved = await ResolveScopeAndContextAsync(actorId, jwtRoles, applicationId, cancellationToken);
        if (resolved.ErrorCode is not null)
            return new(null, resolved.ErrorCode, resolved.ErrorMessage);

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? 25 : Math.Min(pageSize, 100);

        var permittedUserIds = await ResolvePermittedUserIdsAsync(resolved.Context!, resolved.Scope!, resolved.AdminRoleIds!, cancellationToken);
        if (permittedUserIds.Count == 0)
            return new(new PagedSelectableApplicationUsersDto(Array.Empty<SelectableApplicationUserDto>(), normalizedPage, normalizedPageSize, 0), null);

        var results = await authScope.SearchUsersByIdsAsync(
            permittedUserIds.ToArray(),
            query,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);
        return new(results, null);
    }

    public async Task<ApplicationOperationResult<ApplicationDetailsDto>> UpdateApplicationAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        UpdateApplicationRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
            return new(null, "INVALID_APPLICATION_INPUT", "Update payload is required.");

        var validationError = ValidateUpdateRequest(request);
        if (validationError is not null)
            return new(null, validationError.Value.Code, validationError.Value.Message);

        var resolved = await ResolveScopeAndContextAsync(actorId, jwtRoles, applicationId, cancellationToken);
        if (resolved.ErrorCode is not null)
            return new(null, resolved.ErrorCode, resolved.ErrorMessage);

        var currentStatus = resolved.Context!.Application.Status;
        var effectiveStatus = currentStatus;

        if (request.Status is not null)
        {
            var targetStatus = request.Status.Trim().ToUpperInvariant();
            if (!ApplicationStatusWorkflow.CanTransition(currentStatus, targetStatus))
            {
                return new(
                    null,
                    "INVALID_STATUS_TRANSITION",
                    $"Status transition from '{currentStatus}' to '{targetStatus}' is not allowed.");
            }
            effectiveStatus = targetStatus;
        }

        var targetPublicationStatus = request.PublicationStatus?.Trim().ToUpperInvariant();
        if (targetPublicationStatus == "PUBLISHED" && !ApplicationStatusWorkflow.CanPublish(effectiveStatus))
        {
            return new(
                null,
                "INVALID_PUBLICATION_STATUS_STATE",
                "Application status must be ACTIVE before it can be published.");
        }

        if (request.IsPubliclyVisible == true && !ApplicationStatusWorkflow.CanPublish(effectiveStatus))
        {
            return new(
                null,
                "INVALID_PUBLICATION_STATUS_STATE",
                "Application status must be ACTIVE before it can be made publicly visible.");
        }

        IReadOnlySet<string>? permittedUserIds = null;
        string? normalizedOwnerId = null;
        if (request.OwnerId is not null)
        {
            var candidateOwnerId = request.OwnerId.Trim();
            if (!string.Equals(candidateOwnerId, resolved.Context.Application.OwnerId, StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(candidateOwnerId) || !Guid.TryParse(candidateOwnerId, out _))
                    return new(null, "INVALID_OWNER_ID", "Application owner must be a valid active user.");

                permittedUserIds ??= await ResolvePermittedUserIdsAsync(resolved.Context, resolved.Scope!, resolved.AdminRoleIds!, cancellationToken);
                if (!permittedUserIds.Contains(candidateOwnerId))
                    return new(null, "UNAUTHORIZED_OWNER_SELECTION", "Selected owner is not active or is outside your permitted scope for this application.");

                normalizedOwnerId = candidateOwnerId;
            }
        }

        IReadOnlyCollection<string>? userIdsToAdd = null;
        IReadOnlyCollection<string>? userIdsToRemove = null;

        if (request.UserIds is not null)
        {
            var normalizedUserIds = new List<string>();
            var requestedSet = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rawUserId in request.UserIds)
            {
                if (string.IsNullOrWhiteSpace(rawUserId) || !Guid.TryParse(rawUserId.Trim(), out _))
                    return new(null, "INVALID_USER_IDS", "One or more selected user IDs are invalid.");

                var trimmed = rawUserId.Trim();
                if (requestedSet.Add(trimmed))
                    normalizedUserIds.Add(trimmed);
            }

            permittedUserIds ??= await ResolvePermittedUserIdsAsync(resolved.Context!, resolved.Scope!, resolved.AdminRoleIds!, cancellationToken);
            var unauthorizedIds = normalizedUserIds
                .Where(userId => !permittedUserIds.Contains(userId))
                .ToArray();

            if (unauthorizedIds.Length > 0)
                return new(null, "UNAUTHORIZED_APPLICATION_USER_SELECTION", "One or more selected users are outside your permitted scope for this application.");

            var existingInScope = resolved.Context!.ExistingUsers
                .Select(user => user.NexaAuthUserId)
                .Where(permittedUserIds.Contains)
                .ToHashSet(StringComparer.Ordinal);

            userIdsToAdd = normalizedUserIds
                .Where(userId => !existingInScope.Contains(userId))
                .ToArray();

            userIdsToRemove = existingInScope
                .Where(userId => !requestedSet.Contains(userId))
                .ToArray();
        }

        string? auditTenantId = resolved.Scope!.ScopeKind == ApplicationAdminScopeKind.ApplicationAdmin &&
                                resolved.Scope.PermittedTenantIds.Count == 1
            ? resolved.Scope.PermittedTenantIds.First()
            : null;

        var normalizedRequest = request with
        {
            Name = request.Name?.Trim(),
            Type = request.Type is null ? null : (string.IsNullOrWhiteSpace(request.Type) ? string.Empty : request.Type.Trim().ToUpperInvariant()),
            Category = request.Category?.Trim(),
            ApplicationCategoryId = request.ApplicationCategoryId?.Trim(),
            ApplicationTypeId = request.ApplicationTypeId?.Trim(),
            InitiativeTypeId = request.InitiativeTypeId?.Trim(),
            ShortDescription = request.ShortDescription?.Trim(),
            Description = request.Description?.Trim(),
            Url = request.Url?.Trim(),
            Logo = request.Logo?.Trim(),
            Status = request.Status?.Trim().ToUpperInvariant(),
            PublicationStatus = targetPublicationStatus,
            OwnerId = normalizedOwnerId
        };

        var updated = await applications.UpdateWithUsersAsync(
            applicationId,
            normalizedRequest,
            actorId.Trim(),
            userIdsToAdd,
            userIdsToRemove,
            auditTenantId,
            cancellationToken);

        if (updated is null)
            return new(null, "APPLICATION_NOT_FOUND", "Application not found.");

        return new(await EnrichOwnerAsync(updated, cancellationToken), null);
    }

    private async Task<ResolvedScopeContext> ResolveScopeAndContextAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, null, null, "UNAUTHORIZED", "Authentication required.");

        if (string.IsNullOrWhiteSpace(applicationId))
            return new(null, null, null, "APPLICATION_ID_REQUIRED", "Application ID is required.");

        var context = await applications.GetApplicationContextAsync(applicationId.Trim(), cancellationToken);
        if (context is null)
            return new(null, null, null, "APPLICATION_NOT_FOUND", "Application not found.");

        var activeSubscribedTenantIds = context.ActiveSubscriptions
            .Select(subscription => subscription.TenantId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var initialScope = await authScope.ResolveActorScopeAsync(
            actorId.Trim(),
            jwtRoles,
            context.Application.Id,
            context.Application.Code,
            activeSubscribedTenantIds,
            Array.Empty<string>(),
            cancellationToken);

        var adminRoleIds = await authScope.ResolveApplicationAdminRoleIdsAsync(initialScope.MatchedAuthApplicationIds, cancellationToken);
        var adminRoleIdSet = adminRoleIds.ToHashSet(StringComparer.Ordinal);

        var actorAdminAllocationTenantIds = context.ActiveAllocations
            .Where(allocation =>
                string.Equals(allocation.UserId, actorId.Trim(), StringComparison.Ordinal) &&
                IsApplicationAdminRole(allocation.RoleId, adminRoleIdSet))
            .Select(allocation => allocation.TenantId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var scope = initialScope;
        if (scope.ScopeKind == ApplicationAdminScopeKind.None && actorAdminAllocationTenantIds.Length > 0)
        {
            scope = await authScope.ResolveActorScopeAsync(
                actorId.Trim(),
                jwtRoles,
                context.Application.Id,
                context.Application.Code,
                activeSubscribedTenantIds,
                actorAdminAllocationTenantIds,
                cancellationToken);
        }

        if (scope.ScopeKind == ApplicationAdminScopeKind.None)
            return new(null, null, null, "FORBIDDEN", "You do not have permission to manage this application.");

        return new(context, scope, adminRoleIdSet, null, null);
    }

    private Task<IReadOnlySet<string>> ResolvePermittedUserIdsAsync(
        ApplicationScopeContextDto context,
        ActorApplicationScopeDto scope,
        HashSet<string> adminRoleIdSet,
        CancellationToken cancellationToken)
    {
        if (scope.ScopeKind == ApplicationAdminScopeKind.PlatformAdmin)
        {
            var subscribedTenantIds = context.ActiveSubscriptions
                .Select(subscription => subscription.TenantId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var subscriptionIds = context.ActiveSubscriptions
                .Select(subscription => subscription.Id)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var subscriberUserIds = context.ActiveSubscriptions
                .Where(subscription => !string.IsNullOrWhiteSpace(subscription.SubscriberUserId))
                .Select(subscription => subscription.SubscriberUserId!)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var appAdminAllocationUserIds = context.ActiveAllocations
                .Where(allocation => IsApplicationAdminRole(allocation.RoleId, adminRoleIdSet))
                .Select(allocation => allocation.UserId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            return authScope.ResolvePlatformEligibleUserIdsAsync(
                scope.MatchedAuthApplicationIds,
                subscribedTenantIds,
                subscriptionIds,
                subscriberUserIds,
                appAdminAllocationUserIds,
                cancellationToken);
        }

        var permittedTenantSet = scope.PermittedTenantIds.ToHashSet(StringComparer.Ordinal);
        if (permittedTenantSet.Count == 0)
            return Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));

        var scopedSubscriptions = context.ActiveSubscriptions
            .Where(subscription => permittedTenantSet.Contains(subscription.TenantId))
            .ToArray();

        var scopedSubscriptionIds = scopedSubscriptions
            .Select(subscription => subscription.Id)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var scopedSubscriberUserIds = scopedSubscriptions
            .Where(subscription => !string.IsNullOrWhiteSpace(subscription.SubscriberUserId))
            .Select(subscription => subscription.SubscriberUserId!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var allocatedUserIds = context.ActiveAllocations
            .Where(allocation => permittedTenantSet.Contains(allocation.TenantId))
            .Select(allocation => allocation.UserId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var existingApplicationUserIds = context.ExistingUsers
            .Select(user => user.NexaAuthUserId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return authScope.ResolveApplicationAdminEligibleUserIdsAsync(
            scope.MatchedAuthApplicationIds,
            scope.PermittedTenantIds,
            scopedSubscriptionIds,
            scopedSubscriberUserIds,
            allocatedUserIds,
            existingApplicationUserIds,
            cancellationToken);
    }

    private static bool IsApplicationAdminRole(string? roleIdOrCode, HashSet<string> adminRoleIdSet)
    {
        if (string.IsNullOrWhiteSpace(roleIdOrCode))
            return false;

        var trimmed = roleIdOrCode.Trim();
        return adminRoleIdSet.Contains(trimmed) || ApplicationAdminRoleCodes.Contains(trimmed.ToUpperInvariant());
    }

    private static (string Code, string Message)? ValidateUpdateRequest(UpdateApplicationRequest request)
    {
        if (request.Name is not null && (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200))
            return ("INVALID_NAME", "Application name is required and must not exceed 200 characters.");

        if (request.Type is not null && request.Type.Trim().Length > 100)
            return ("INVALID_TYPE", "Application type must not exceed 100 characters.");

        if (request.Category is not null && request.Category.Trim().Length > 200)
            return ("INVALID_CATEGORY", "Application category must not exceed 200 characters.");

        if (request.ShortDescription is not null && request.ShortDescription.Trim().Length > 1000)
            return ("INVALID_DESCRIPTION", "Short description must not exceed 1000 characters.");

        if (request.Description is not null && request.Description.Length > 4000)
            return ("INVALID_DESCRIPTION", "Description must not exceed 4000 characters.");

        foreach (var lookupId in new[] { request.ApplicationCategoryId, request.ApplicationTypeId, request.InitiativeTypeId })
        {
            if (!string.IsNullOrWhiteSpace(lookupId) && !Guid.TryParse(lookupId.Trim(), out _))
                return ("INVALID_LOOKUP_ID", "One or more application lookup IDs are invalid.");
        }

        if (!string.IsNullOrWhiteSpace(request.Url) &&
            (!Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var uri) ||
             uri.Scheme is not ("http" or "https") || uri.Host.Length == 0))
            return ("INVALID_URL", "Application URL must be a valid http or https address.");

        if (!string.IsNullOrWhiteSpace(request.Logo) &&
            (request.Logo.Trim().Length > 2048 ||
             !Uri.TryCreate(request.Logo.Trim(), UriKind.Absolute, out var logo) ||
             logo.Scheme is not ("http" or "https") || logo.Host.Length == 0))
            return ("INVALID_LOGO_URL", "Logo URL must be a valid http or https address.");

        if (request.Status is not null && !ApplicationStatusWorkflow.IsKnownStatus(request.Status))
            return ("INVALID_STATUS", "Application status is invalid.");

        if (request.PublicationStatus is not null &&
            (string.IsNullOrWhiteSpace(request.PublicationStatus) || !AllowedPublicationStatuses.Contains(request.PublicationStatus.Trim().ToUpperInvariant())))
            return ("INVALID_PUBLICATION_STATUS", "Application publication status is invalid.");

        return null;
    }

    private async Task<ApplicationDetailsDto> EnrichOwnerAsync(
        ApplicationDetailsDto application,
        CancellationToken cancellationToken)
    {
        var enriched = await EnrichOwnersAsync(new[] { application }, cancellationToken);
        return enriched.First();
    }

    private async Task<IReadOnlyCollection<ApplicationDetailsDto>> EnrichOwnersAsync(
        IReadOnlyCollection<ApplicationDetailsDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
            return items;

        var ownerIds = items
            .Where(item => !string.IsNullOrWhiteSpace(item.OwnerId))
            .Select(item => item.OwnerId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (ownerIds.Length == 0)
            return items;

        var profiles = await authScope.GetUsersByIdsAsync(ownerIds, cancellationToken);
        return items.Select(item =>
        {
            if (!profiles.TryGetValue(item.OwnerId, out var profile))
                return item;

            return item with
            {
                OwnerEmail = profile.Email,
                OwnerDisplayName = profile.DisplayName,
                OwnerFirstName = profile.FirstName,
                OwnerLastName = profile.LastName
            };
        }).ToArray();
    }

    private sealed record ResolvedScopeContext(
        ApplicationScopeContextDto? Context,
        ActorApplicationScopeDto? Scope,
        HashSet<string>? AdminRoleIds,
        string? ErrorCode,
        string? ErrorMessage);
}
