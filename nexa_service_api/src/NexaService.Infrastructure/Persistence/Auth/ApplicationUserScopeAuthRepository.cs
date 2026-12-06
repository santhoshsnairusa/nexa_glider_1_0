using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class ApplicationUserScopeAuthRepository : IApplicationUserScopeAuthRepository
{
    private static readonly HashSet<string> PlatformAdminRoleCodes = new(StringComparer.Ordinal)
    {
        "PLATFORM_SUPER_ADMIN", "SUPER_ADMIN", "ADMIN", "NEXA_ADMIN", "NEXA_APPS_ADMIN"
    };

    private static readonly HashSet<string> LegacyNexaIdentityRoleCodes = new(StringComparer.Ordinal)
    {
        "PLATFORM_SUPER_ADMIN", "NEXA_ADMIN", "PLATFORM_SUPPORT", "SUPER_ADMIN", "ADMIN", "NEXA_APPS_ADMIN"
    };

    private static readonly HashSet<string> ApplicationAdminRoleCodes = new(StringComparer.Ordinal)
    {
        "APPLICATION_ADMIN", "NEXA_APPS_ADMIN"
    };

    private readonly AuthDbContext db;

    public ApplicationUserScopeAuthRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<AdministeredApplicationsDto> GetAdministeredApplicationsAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(value => value.Id == actorId)
            .Select(value => new { value.Status })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null || user.Status != "ACTIVE")
            return new(false, false, Array.Empty<string>(), Array.Empty<string>());

        var jwtRoleSet = jwtRoles.ToHashSet(StringComparer.Ordinal);
        var now = DateTime.UtcNow;

        var scopedAssignments = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value =>
                value.UserId == actorId &&
                value.Status == "ACTIVE" &&
                value.RevokedAt == null &&
                value.EffectiveAt <= now &&
                (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new
                {
                    assignment.ScopeType,
                    assignment.ApplicationId,
                    role.Code,
                    role.Scope,
                    role.IsActive
                })
            .Where(value => value.IsActive && value.Scope == value.ScopeType)
            .ToListAsync(cancellationToken);

        var legacyAssignments = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == actorId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new
                {
                    assignment.ApplicationId,
                    role.Code,
                    role.Scope,
                    role.IsActive
                })
            .Where(value => value.IsActive)
            .ToListAsync(cancellationToken);

        var isPlatformAdmin =
            scopedAssignments.Any(value =>
                value.ScopeType == "PLATFORM" &&
                PlatformAdminRoleCodes.Contains(value.Code) &&
                jwtRoleSet.Contains(value.Code)) ||
            legacyAssignments.Any(value =>
                value.Scope == "PLATFORM" &&
                PlatformAdminRoleCodes.Contains(value.Code) &&
                jwtRoleSet.Contains(value.Code));

        if (isPlatformAdmin)
            return new(true, true, Array.Empty<string>(), Array.Empty<string>());

        var activeAccessAppIds = (await db.UserApplicationAccess
            .AsNoTracking()
            .Where(value => value.UserId == actorId && value.Status == "ACTIVE")
            .Select(value => value.ApplicationId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var appIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assignment in scopedAssignments)
        {
            if (assignment.ScopeType == "APPLICATION" &&
                ApplicationAdminRoleCodes.Contains(assignment.Code) &&
                jwtRoleSet.Contains(assignment.Code) &&
                !string.IsNullOrWhiteSpace(assignment.ApplicationId) &&
                activeAccessAppIds.Contains(assignment.ApplicationId))
            {
                appIds.Add(assignment.ApplicationId);
            }
        }

        foreach (var assignment in legacyAssignments)
        {
            if (assignment.Scope == "APPLICATION" &&
                ApplicationAdminRoleCodes.Contains(assignment.Code) &&
                jwtRoleSet.Contains(assignment.Code) &&
                !string.IsNullOrWhiteSpace(assignment.ApplicationId) &&
                activeAccessAppIds.Contains(assignment.ApplicationId))
            {
                appIds.Add(assignment.ApplicationId);
            }
        }

        if (appIds.Count == 0)
            return new(true, false, Array.Empty<string>(), Array.Empty<string>());

        var appCodes = await db.Applications
            .AsNoTracking()
            .Where(app => appIds.Contains(app.Id) && app.Status == "ACTIVE")
            .Select(app => app.ApplicationCode)
            .ToListAsync(cancellationToken);

        return new(true, false, appIds.ToArray(), appCodes.ToArray());
    }

    public async Task<IReadOnlyCollection<string>> ResolveApplicationAdminRoleIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        CancellationToken cancellationToken)
    {
        var query = db.Roles
            .AsNoTracking()
            .Where(role => role.IsActive && ApplicationAdminRoleCodes.Contains(role.Code));

        if (matchedAuthApplicationIds.Count > 0)
        {
            var appIdArray = matchedAuthApplicationIds.ToArray();
            var identityAppId = await db.Applications
                .AsNoTracking()
                .Where(app => app.ApplicationCode == "NEX-IDENTITY")
                .Select(app => app.Id)
                .SingleOrDefaultAsync(cancellationToken);

            query = query.Where(role =>
                appIdArray.Contains(role.ApplicationId) ||
                (identityAppId != null && role.ApplicationId == identityAppId));
        }

        return await query
            .Select(role => role.Id)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<ActorApplicationScopeDto> ResolveActorScopeAsync(
        string actorId,
        IReadOnlyCollection<string> jwtRoles,
        string applicationId,
        string applicationCode,
        IReadOnlyCollection<string> activeSubscribedTenantIds,
        IReadOnlyCollection<string> actorAdminAllocationTenantIds,
        CancellationToken cancellationToken)
    {
        var matchedAuthAppIds = await ResolveMatchedAuthApplicationIdsAsync(applicationId, applicationCode, cancellationToken);

        var user = await db.Users
            .AsNoTracking()
            .Where(value => value.Id == actorId)
            .Select(value => new { value.Status })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null || user.Status != "ACTIVE")
            return new(ApplicationAdminScopeKind.None, Array.Empty<string>(), matchedAuthAppIds);

        var jwtRoleSet = jwtRoles.ToHashSet(StringComparer.Ordinal);
        var now = DateTime.UtcNow;

        var scopedAssignments = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value =>
                value.UserId == actorId &&
                value.Status == "ACTIVE" &&
                value.RevokedAt == null &&
                value.EffectiveAt <= now &&
                (value.ExpiresAt == null || value.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new
                {
                    assignment.ScopeType,
                    assignment.TenantId,
                    assignment.ApplicationId,
                    role.Code,
                    role.Scope,
                    role.IsActive
                })
            .Where(value => value.IsActive && value.Scope == value.ScopeType)
            .ToListAsync(cancellationToken);

        var legacyAssignments = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == actorId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new
                {
                    assignment.ApplicationId,
                    role.Code,
                    role.Scope,
                    role.IsActive
                })
            .Where(value => value.IsActive)
            .ToListAsync(cancellationToken);

        var isPlatformAdmin =
            scopedAssignments.Any(value =>
                value.ScopeType == "PLATFORM" &&
                PlatformAdminRoleCodes.Contains(value.Code) &&
                jwtRoleSet.Contains(value.Code)) ||
            legacyAssignments.Any(value =>
                value.Scope == "PLATFORM" &&
                PlatformAdminRoleCodes.Contains(value.Code) &&
                jwtRoleSet.Contains(value.Code));

        if (isPlatformAdmin)
            return new(ApplicationAdminScopeKind.PlatformAdmin, Array.Empty<string>(), matchedAuthAppIds);

        var matchedAppIdSet = matchedAuthAppIds.ToHashSet(StringComparer.Ordinal);
        var activeAccessAppIds = (await db.UserApplicationAccess
            .AsNoTracking()
            .Where(value =>
                value.UserId == actorId &&
                matchedAppIdSet.Contains(value.ApplicationId) &&
                value.Status == "ACTIVE")
            .Select(value => value.ApplicationId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var matchingScopedAppAdmin = scopedAssignments
            .Where(value =>
                value.ScopeType == "APPLICATION" &&
                ApplicationAdminRoleCodes.Contains(value.Code) &&
                jwtRoleSet.Contains(value.Code) &&
                !string.IsNullOrWhiteSpace(value.ApplicationId) &&
                matchedAppIdSet.Contains(value.ApplicationId) &&
                activeAccessAppIds.Contains(value.ApplicationId))
            .ToList();

        var hasLegacyAppAdmin = legacyAssignments.Any(value =>
            value.Scope == "APPLICATION" &&
            ApplicationAdminRoleCodes.Contains(value.Code) &&
            jwtRoleSet.Contains(value.Code) &&
            !string.IsNullOrWhiteSpace(value.ApplicationId) &&
            matchedAppIdSet.Contains(value.ApplicationId) &&
            activeAccessAppIds.Contains(value.ApplicationId));

        var allocationAdminTenantGuids = ParseGuids(actorAdminAllocationTenantIds);

        var isApplicationAdmin = matchingScopedAppAdmin.Count > 0 || hasLegacyAppAdmin || allocationAdminTenantGuids.Count > 0;
        if (!isApplicationAdmin)
            return new(ApplicationAdminScopeKind.None, Array.Empty<string>(), matchedAuthAppIds);

        var activeCallerTenantGuids = (await db.TenantUsers
            .AsNoTracking()
            .Where(membership => membership.UserId == actorId && membership.Status == "ACTIVE")
            .Join(db.Tenants, membership => membership.TenantId, tenant => tenant.Id,
                (membership, tenant) => new { membership.TenantId, tenant.Status })
            .Where(value => value.Status == "ACTIVE")
            .Select(value => value.TenantId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var subscribedTenantGuids = ParseGuids(activeSubscribedTenantIds);
        var permittedGuids = activeCallerTenantGuids
            .Where(tenantId => subscribedTenantGuids.Contains(tenantId))
            .ToHashSet();

        var explicitRoleTenantGuids = matchingScopedAppAdmin
            .Where(value => value.TenantId.HasValue)
            .Select(value => value.TenantId!.Value)
            .ToHashSet();

        if (explicitRoleTenantGuids.Count > 0)
        {
            permittedGuids.IntersectWith(explicitRoleTenantGuids);
        }
        else if (matchingScopedAppAdmin.Count == 0 && !hasLegacyAppAdmin && allocationAdminTenantGuids.Count > 0)
        {
            permittedGuids.IntersectWith(allocationAdminTenantGuids);
        }

        var permittedTenantStrings = activeSubscribedTenantIds
            .Where(id => Guid.TryParse(id, out var parsed) && permittedGuids.Contains(parsed))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new(ApplicationAdminScopeKind.ApplicationAdmin, permittedTenantStrings, matchedAuthAppIds);
    }

    public async Task<IReadOnlySet<string>> ResolvePlatformEligibleUserIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        IReadOnlyCollection<string> activeSubscribedTenantIds,
        IReadOnlyCollection<string> activeSubscriptionIds,
        IReadOnlyCollection<string> subscriberUserIds,
        IReadOnlyCollection<string> appAdminAllocationUserIds,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var eligible = new HashSet<string>(StringComparer.Ordinal);

        var userTypeCategoryId = await db.LookupCategories
            .AsNoTracking()
            .Where(category => category.Code == "USER_TYPE" && category.IsActive)
            .Select(category => (Guid?)category.Id)
            .SingleOrDefaultAsync(cancellationToken);

        Guid? nexaUserTypeId = null;
        Guid? subscriberUserTypeId = null;
        if (userTypeCategoryId.HasValue)
        {
            var typeValues = await db.LookupValues
                .AsNoTracking()
                .Where(value =>
                    value.CategoryId == userTypeCategoryId.Value &&
                    value.IsActive &&
                    (value.Code == "NEXA_USER" || value.Code == "SUBSCRIBER"))
                .Select(value => new { value.Id, value.Code })
                .ToListAsync(cancellationToken);

            nexaUserTypeId = typeValues.FirstOrDefault(value => value.Code == "NEXA_USER")?.Id;
            subscriberUserTypeId = typeValues.FirstOrDefault(value => value.Code == "SUBSCRIBER")?.Id;
        }

        // 1a. Nexa users via USER_TYPE = NEXA_USER
        if (nexaUserTypeId.HasValue)
        {
            var nexaTypeUsers = await db.Users
                .AsNoTracking()
                .Where(user => user.Status == "ACTIVE" && user.UserTypeId == nexaUserTypeId.Value)
                .Select(user => user.Id)
                .ToListAsync(cancellationToken);
            eligible.UnionWith(nexaTypeUsers);
        }

        // 1b. Nexa users via active PLATFORM-scoped role assignments
        var platformRoleUsers = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.ScopeType == "PLATFORM" &&
                assignment.Status == "ACTIVE" &&
                assignment.RevokedAt == null &&
                assignment.EffectiveAt <= now &&
                (assignment.ExpiresAt == null || assignment.ExpiresAt > now))
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new { assignment.UserId, role.Scope, role.IsActive })
            .Where(value => value.IsActive && value.Scope == "PLATFORM")
            .Select(value => value.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);
        eligible.UnionWith(platformRoleUsers);

        // 1c. Legacy Nexa internal administrators on NEX-IDENTITY (only when userTypeId is null or NEXA_USER)
        var identityAppId = await db.Applications
            .AsNoTracking()
            .Where(app => app.ApplicationCode == "NEX-IDENTITY" && app.Status == "ACTIVE")
            .Select(app => app.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (identityAppId is not null)
        {
            var legacyNexaAdmins = await db.UserRoles
                .AsNoTracking()
                .Where(link => link.ApplicationId == identityAppId)
                .Join(db.Roles, link => link.RoleId, role => role.Id,
                    (link, role) => new { link.UserId, role.Code, role.IsActive })
                .Where(value => value.IsActive && LegacyNexaIdentityRoleCodes.Contains(value.Code))
                .Join(db.Users, value => value.UserId, user => user.Id,
                    (value, user) => new { user.Id, user.Status, user.UserTypeId })
                .Where(value => value.Status == "ACTIVE" &&
                                (value.UserTypeId == null || (nexaUserTypeId.HasValue && value.UserTypeId == nexaUserTypeId.Value)))
                .Select(value => value.Id)
                .Distinct()
                .ToListAsync(cancellationToken);
            eligible.UnionWith(legacyNexaAdmins);
        }

        // 2. Application admins for this application (scoped role assignments, legacy roles, or admin allocations)
        if (matchedAuthApplicationIds.Count > 0)
        {
            var appIdArray = matchedAuthApplicationIds.ToArray();

            var scopedAppAdminUsers = await db.UserRoleAssignments
                .AsNoTracking()
                .Where(assignment =>
                    assignment.ScopeType == "APPLICATION" &&
                    assignment.ApplicationId != null &&
                    appIdArray.Contains(assignment.ApplicationId) &&
                    assignment.Status == "ACTIVE" &&
                    assignment.RevokedAt == null &&
                    assignment.EffectiveAt <= now &&
                    (assignment.ExpiresAt == null || assignment.ExpiresAt > now))
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                    (assignment, role) => new { assignment.UserId, assignment.ApplicationId, role.Code, role.Scope, role.IsActive })
                .Where(value => value.IsActive && value.Scope == "APPLICATION" && ApplicationAdminRoleCodes.Contains(value.Code))
                .Join(db.UserApplicationAccess,
                    value => new { value.UserId, ApplicationId = value.ApplicationId! },
                    access => new { access.UserId, access.ApplicationId },
                    (value, access) => new { value.UserId, access.Status })
                .Where(value => value.Status == "ACTIVE")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            eligible.UnionWith(scopedAppAdminUsers);

            var legacyAppAdminUsers = await db.UserRoles
                .AsNoTracking()
                .Where(link => appIdArray.Contains(link.ApplicationId))
                .Join(db.Roles, link => link.RoleId, role => role.Id,
                    (link, role) => new { link.UserId, link.ApplicationId, role.Code, role.IsActive })
                .Where(value => value.IsActive && ApplicationAdminRoleCodes.Contains(value.Code))
                .Join(db.UserApplicationAccess,
                    value => new { value.UserId, value.ApplicationId },
                    access => new { access.UserId, access.ApplicationId },
                    (value, access) => new { value.UserId, access.Status })
                .Where(value => value.Status == "ACTIVE")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            eligible.UnionWith(legacyAppAdminUsers);
        }

        if (appAdminAllocationUserIds.Count > 0)
        {
            eligible.UnionWith(appAdminAllocationUserIds);
        }

        // 3. Subscribers for this application
        if (subscriberUserIds.Count > 0)
        {
            eligible.UnionWith(subscriberUserIds);
        }

        if (activeSubscriptionIds.Count > 0)
        {
            var subscriptionIdArray = activeSubscriptionIds.ToArray();
            var subscriptionScopedUsers = await db.UserRoleAssignments
                .AsNoTracking()
                .Where(assignment =>
                    assignment.ScopeType == "SUBSCRIPTION" &&
                    assignment.SubscriptionId != null &&
                    subscriptionIdArray.Contains(assignment.SubscriptionId) &&
                    assignment.Status == "ACTIVE" &&
                    assignment.RevokedAt == null &&
                    assignment.EffectiveAt <= now &&
                    (assignment.ExpiresAt == null || assignment.ExpiresAt > now))
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                    (assignment, role) => new { assignment.UserId, role.Scope, role.IsActive })
                .Where(value => value.IsActive && value.Scope == "SUBSCRIPTION")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            eligible.UnionWith(subscriptionScopedUsers);
        }

        if (subscriberUserTypeId.HasValue && activeSubscribedTenantIds.Count > 0)
        {
            var subscribedTenantGuids = ParseGuids(activeSubscribedTenantIds);
            if (subscribedTenantGuids.Count > 0)
            {
                var tenantSubscribers = await db.TenantUsers
                    .AsNoTracking()
                    .Where(membership => membership.Status == "ACTIVE" && subscribedTenantGuids.Contains(membership.TenantId))
                    .Join(db.Tenants, membership => membership.TenantId, tenant => tenant.Id,
                        (membership, tenant) => new { membership.UserId, TenantStatus = tenant.Status })
                    .Where(value => value.TenantStatus == "ACTIVE")
                    .Join(db.Users, value => value.UserId, user => user.Id,
                        (value, user) => new { user.Id, user.Status, user.UserTypeId })
                    .Where(value => value.Status == "ACTIVE" && value.UserTypeId == subscriberUserTypeId.Value)
                    .Select(value => value.Id)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                eligible.UnionWith(tenantSubscribers);
            }
        }

        return await FilterToActiveUserIdsAsync(eligible, cancellationToken);
    }

    public async Task<IReadOnlySet<string>> ResolveApplicationAdminEligibleUserIdsAsync(
        IReadOnlyCollection<string> matchedAuthApplicationIds,
        IReadOnlyCollection<string> permittedTenantIds,
        IReadOnlyCollection<string> activeSubscriptionIds,
        IReadOnlyCollection<string> subscriberUserIds,
        IReadOnlyCollection<string> allocatedUserIdsInPermittedTenants,
        IReadOnlyCollection<string> existingApplicationUserIds,
        CancellationToken cancellationToken)
    {
        var permittedTenantGuids = ParseGuids(permittedTenantIds);
        if (permittedTenantGuids.Count == 0)
            return new HashSet<string>(StringComparer.Ordinal);

        // Step 1: Active users who belong to one of the admin's permitted active tenants.
        var activeTenantMemberIds = (await db.TenantUsers
            .AsNoTracking()
            .Where(membership => membership.Status == "ACTIVE" && permittedTenantGuids.Contains(membership.TenantId))
            .Join(db.Tenants, membership => membership.TenantId, tenant => tenant.Id,
                (membership, tenant) => new { membership.UserId, TenantStatus = tenant.Status })
            .Where(value => value.TenantStatus == "ACTIVE")
            .Join(db.Users, value => value.UserId, user => user.Id,
                (value, user) => new { user.Id, user.Status })
            .Where(value => value.Status == "ACTIVE")
            .Select(value => value.Id)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        if (activeTenantMemberIds.Count == 0)
            return new HashSet<string>(StringComparer.Ordinal);

        // Step 2: Users who belong to the current application (within the permitted tenant scope).
        var now = DateTime.UtcNow;
        var appLinkedUserIds = new HashSet<string>(StringComparer.Ordinal);
        appLinkedUserIds.UnionWith(allocatedUserIdsInPermittedTenants);
        appLinkedUserIds.UnionWith(subscriberUserIds);
        appLinkedUserIds.UnionWith(existingApplicationUserIds);

        var tenantMemberArray = activeTenantMemberIds.ToArray();

        if (matchedAuthApplicationIds.Count > 0)
        {
            var appIdArray = matchedAuthApplicationIds.ToArray();

            var appRoleUsers = await db.UserRoleAssignments
                .AsNoTracking()
                .Where(assignment =>
                    tenantMemberArray.Contains(assignment.UserId) &&
                    assignment.ScopeType == "APPLICATION" &&
                    assignment.ApplicationId != null &&
                    appIdArray.Contains(assignment.ApplicationId) &&
                    (assignment.TenantId == null || permittedTenantGuids.Contains(assignment.TenantId.Value)) &&
                    assignment.Status == "ACTIVE" &&
                    assignment.RevokedAt == null &&
                    assignment.EffectiveAt <= now &&
                    (assignment.ExpiresAt == null || assignment.ExpiresAt > now))
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                    (assignment, role) => new { assignment.UserId, assignment.ApplicationId, role.Scope, role.IsActive })
                .Where(value => value.IsActive && value.Scope == "APPLICATION")
                .Join(db.UserApplicationAccess,
                    value => new { value.UserId, ApplicationId = value.ApplicationId! },
                    access => new { access.UserId, access.ApplicationId },
                    (value, access) => new { value.UserId, access.Status })
                .Where(value => value.Status == "ACTIVE")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            appLinkedUserIds.UnionWith(appRoleUsers);

            var legacyAppUsers = await db.UserRoles
                .AsNoTracking()
                .Where(link => tenantMemberArray.Contains(link.UserId) && appIdArray.Contains(link.ApplicationId))
                .Join(db.Roles, link => link.RoleId, role => role.Id,
                    (link, role) => new { link.UserId, link.ApplicationId, role.IsActive })
                .Where(value => value.IsActive)
                .Join(db.UserApplicationAccess,
                    value => new { value.UserId, value.ApplicationId },
                    access => new { access.UserId, access.ApplicationId },
                    (value, access) => new { value.UserId, access.Status })
                .Where(value => value.Status == "ACTIVE")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            appLinkedUserIds.UnionWith(legacyAppUsers);
        }

        if (activeSubscriptionIds.Count > 0)
        {
            var subscriptionIdArray = activeSubscriptionIds.ToArray();
            var subscriptionRoleUsers = await db.UserRoleAssignments
                .AsNoTracking()
                .Where(assignment =>
                    tenantMemberArray.Contains(assignment.UserId) &&
                    assignment.ScopeType == "SUBSCRIPTION" &&
                    assignment.SubscriptionId != null &&
                    subscriptionIdArray.Contains(assignment.SubscriptionId) &&
                    assignment.Status == "ACTIVE" &&
                    assignment.RevokedAt == null &&
                    assignment.EffectiveAt <= now &&
                    (assignment.ExpiresAt == null || assignment.ExpiresAt > now))
                .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                    (assignment, role) => new { assignment.UserId, role.Scope, role.IsActive })
                .Where(value => value.IsActive && value.Scope == "SUBSCRIPTION")
                .Select(value => value.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            appLinkedUserIds.UnionWith(subscriptionRoleUsers);
        }

        activeTenantMemberIds.IntersectWith(appLinkedUserIds);
        return activeTenantMemberIds;
    }

    public async Task<PagedSelectableApplicationUsersDto> SearchUsersByIdsAsync(
        IReadOnlyCollection<string> allowedUserIds,
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (allowedUserIds.Count == 0)
            return new(Array.Empty<SelectableApplicationUserDto>(), page, pageSize, 0);

        var idArray = allowedUserIds.Distinct(StringComparer.Ordinal).ToArray();
        var usersQuery = db.Users
            .AsNoTracking()
            .Where(user => user.Status == "ACTIVE" && idArray.Contains(user.Id));

        if (!string.IsNullOrWhiteSpace(query))
        {
            var escaped = query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            usersQuery = usersQuery.Where(user =>
                EF.Functions.ILike(user.Email, pattern, "\\") ||
                EF.Functions.ILike(user.UserNumber, pattern, "\\") ||
                (user.DisplayName != null && EF.Functions.ILike(user.DisplayName, pattern, "\\")) ||
                (user.FirstName != null && EF.Functions.ILike(user.FirstName, pattern, "\\")) ||
                (user.LastName != null && EF.Functions.ILike(user.LastName, pattern, "\\")) ||
                EF.Functions.ILike((user.FirstName ?? "") + " " + (user.LastName ?? ""), pattern, "\\"));
        }

        var totalCount = await usersQuery.CountAsync(cancellationToken);

        var items = await usersQuery
            .OrderBy(user => user.DisplayName ?? user.Email)
            .ThenBy(user => user.Email)
            .ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(user => new SelectableApplicationUserDto(
                user.Id,
                user.UserNumber,
                user.Email,
                user.DisplayName,
                user.FirstName,
                user.LastName,
                user.Status))
            .ToListAsync(cancellationToken);

        return new(items, page, pageSize, totalCount);
    }

    public async Task<IReadOnlyDictionary<string, SelectableApplicationUserDto>> GetUsersByIdsAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
            return new Dictionary<string, SelectableApplicationUserDto>(StringComparer.Ordinal);

        var idArray = userIds.Distinct(StringComparer.Ordinal).ToArray();
        var rows = await db.Users
            .AsNoTracking()
            .Where(user => idArray.Contains(user.Id))
            .Select(user => new SelectableApplicationUserDto(
                user.Id,
                user.UserNumber,
                user.Email,
                user.DisplayName,
                user.FirstName,
                user.LastName,
                user.Status))
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(user => user.Id, StringComparer.Ordinal);
    }

    private async Task<IReadOnlyCollection<string>> ResolveMatchedAuthApplicationIdsAsync(
        string applicationId,
        string applicationCode,
        CancellationToken cancellationToken)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(applicationId))
            ids.Add(applicationId);

        if (!string.IsNullOrWhiteSpace(applicationCode))
        {
            var matchedByCode = await db.Applications
                .AsNoTracking()
                .Where(app => app.Status == "ACTIVE" && (app.Id == applicationId || app.ApplicationCode == applicationCode))
                .Select(app => app.Id)
                .ToListAsync(cancellationToken);
            ids.UnionWith(matchedByCode);
        }

        return ids.ToArray();
    }

    private async Task<IReadOnlySet<string>> FilterToActiveUserIdsAsync(
        HashSet<string> candidateUserIds,
        CancellationToken cancellationToken)
    {
        if (candidateUserIds.Count == 0)
            return new HashSet<string>(StringComparer.Ordinal);

        var candidateArray = candidateUserIds.ToArray();
        var activeIds = await db.Users
            .AsNoTracking()
            .Where(user => user.Status == "ACTIVE" && candidateArray.Contains(user.Id))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        return activeIds.ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<Guid> ParseGuids(IReadOnlyCollection<string> values)
    {
        var result = new HashSet<Guid>();
        foreach (var value in values)
        {
            if (Guid.TryParse(value, out var parsed))
                result.Add(parsed);
        }
        return result;
    }
}
