using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class DashboardContextAuthRepository : IDashboardContextAuthRepository
{
    private static readonly HashSet<string> PlatformAdminRoleCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PLATFORM_SUPER_ADMIN", "SUPER_ADMIN", "ADMIN", "NEXA_ADMIN", "NEXA_APPS_ADMIN"
    };

    private static readonly HashSet<string> ApplicationAdminRoleCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "APPLICATION_ADMIN", "NEXA_APPS_ADMIN"
    };

    private static readonly HashSet<string> TenantAdminRoleCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "TENANT_OWNER", "TENANT_ADMIN"
    };

    private static readonly HashSet<string> ExplicitBillingRoleCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "BILLING_ADMIN", "SUBSCRIPTION_ADMIN", "SUBSCRIPTION_MANAGER"
    };

    private static readonly HashSet<string> ExplicitBillingPermissionCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "SUBSCRIPTION_MANAGE", "BILLING_MANAGE", "SUBSCRIPTION_RENEW"
    };

    private readonly AuthDbContext db;

    public DashboardContextAuthRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<DashboardAuthContextSnapshot> GetAuthContextAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.DisplayName,
                u.FirstName,
                u.LastName,
                u.Status
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            return EmptySnapshot();
        }

        var displayName = !string.IsNullOrWhiteSpace(user.DisplayName)
            ? user.DisplayName
            : $"{user.FirstName} {user.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = user.Email;

        var identity = new DashboardUserIdentityDto(user.Id, user.Email, displayName, user.Status);
        if (!string.Equals(user.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return EmptySnapshot(identity);
        }

        var now = DateTime.UtcNow;
        var jwtRoleSet = jwtRoles.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var scopedAssignments = await db.UserRoleAssignments.AsNoTracking()
            .Where(a =>
                a.UserId == userId &&
                a.Status == "ACTIVE" &&
                a.RevokedAt == null &&
                a.EffectiveAt <= now &&
                (a.ExpiresAt == null || a.ExpiresAt > now))
            .Join(db.Roles, a => a.RoleId, r => r.Id, (a, r) => new
            {
                a.RoleId,
                a.ScopeType,
                a.ApplicationId,
                a.TenantId,
                RoleCode = r.Code,
                RoleScope = r.Scope,
                r.IsActive
            })
            .Where(x => x.IsActive && x.RoleScope == x.ScopeType)
            .ToListAsync(cancellationToken);

        var legacyAssignments = await db.UserRoles.AsNoTracking()
            .Where(a => a.UserId == userId)
            .Join(db.Roles, a => a.RoleId, r => r.Id, (a, r) => new
            {
                a.RoleId,
                ScopeType = r.Scope,
                ApplicationId = (string?)a.ApplicationId,
                TenantId = (Guid?)null,
                RoleCode = r.Code,
                RoleScope = r.Scope,
                r.IsActive
            })
            .Where(x => x.IsActive)
            .ToListAsync(cancellationToken);

        var allAssignments = scopedAssignments.Concat(legacyAssignments).ToList();
        var roleIds = allAssignments.Select(a => a.RoleId).Distinct(StringComparer.Ordinal).ToArray();

        var permissions = roleIds.Length == 0
            ? new List<string>()
            : await db.RolePermissions.AsNoTracking()
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Join(db.Permissions, rp => rp.PermissionId, p => p.Id, (_, p) => p.Code)
                .Distinct()
                .ToListAsync(cancellationToken);

        var permissionSet = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roleCodes = allAssignments
            .Select(a => a.RoleCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var isPlatformAdmin = allAssignments.Any(a =>
            a.ScopeType == "PLATFORM" &&
            PlatformAdminRoleCodes.Contains(a.RoleCode) &&
            (jwtRoleSet.Count == 0 || jwtRoleSet.Contains(a.RoleCode)));

        var activeAccessAppIds = (await db.UserApplicationAccess.AsNoTracking()
            .Where(x => x.UserId == userId && x.Status == "ACTIVE")
            .Select(x => x.ApplicationId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var adminAuthAppIds = allAssignments
            .Where(a =>
                a.ScopeType == "APPLICATION" &&
                ApplicationAdminRoleCodes.Contains(a.RoleCode) &&
                !string.IsNullOrWhiteSpace(a.ApplicationId) &&
                activeAccessAppIds.Contains(a.ApplicationId))
            .Select(a => a.ApplicationId!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var adminAuthAppCodes = adminAuthAppIds.Length == 0
            ? Array.Empty<string>()
            : await db.Applications.AsNoTracking()
                .Where(a => adminAuthAppIds.Contains(a.Id))
                .Select(a => a.ApplicationCode)
                .Distinct()
                .ToArrayAsync(cancellationToken);

        var memberships = await db.TenantUsers.AsNoTracking()
            .Where(tu => tu.UserId == userId && (tu.Status == "ACTIVE" || tu.Status == "PENDING"))
            .ToListAsync(cancellationToken);

        var memberTenantIds = memberships.Select(m => m.TenantId).Distinct().ToArray();

        var tenants = await db.Tenants.AsNoTracking()
            .Where(t => memberTenantIds.Contains(t.Id) || t.OwnerUserId == userId)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var hasGlobalBillingPermission =
            isPlatformAdmin ||
            permissionSet.Any(ExplicitBillingPermissionCodes.Contains) ||
            allAssignments.Any(a => a.ScopeType is "PLATFORM" or "SUBSCRIPTION" && ExplicitBillingRoleCodes.Contains(a.RoleCode));

        var adminTenantIds = new HashSet<Guid>();
        var tenantDtos = new List<DashboardTenantMembershipDto>();
        var onboardingTenants = new List<OnboardingTenantDto>();

        foreach (var tenant in tenants)
        {
            var tenantIdStr = tenant.Id.ToString();
            var tenantScopedRoles = scopedAssignments
                .Where(a => a.ScopeType == "TENANT" && a.TenantId == tenant.Id)
                .Select(a => a.RoleCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var isOwner = string.Equals(tenant.OwnerUserId, userId, StringComparison.Ordinal) ||
                          tenantScopedRoles.Contains("TENANT_OWNER", StringComparer.OrdinalIgnoreCase);

            var isTenantAdmin = isOwner ||
                                tenantScopedRoles.Any(TenantAdminRoleCodes.Contains) ||
                                permissionSet.Contains("TENANT_MANAGE_USERS");

            var canManageSubsInTenant =
                hasGlobalBillingPermission ||
                tenantScopedRoles.Any(ExplicitBillingRoleCodes.Contains) ||
                (isOwner && permissionSet.Any(ExplicitBillingPermissionCodes.Contains));

            if (isTenantAdmin)
            {
                adminTenantIds.Add(tenant.Id);
            }

            tenantDtos.Add(new DashboardTenantMembershipDto(
                tenantIdStr,
                tenant.Code,
                tenant.Name,
                tenant.Status,
                isOwner,
                isTenantAdmin,
                isPlatformAdmin || isTenantAdmin,
                canManageSubsInTenant,
                tenantScopedRoles));

            onboardingTenants.Add(new OnboardingTenantDto(
                tenant.Id,
                tenant.SubscriberId,
                tenant.OwnerUserId,
                null,
                null,
                tenant.Code,
                tenant.Name,
                tenant.Status,
                tenant.ReviewedBy,
                tenant.ReviewedAt,
                tenant.ReviewNotes,
                tenant.CreatedAt,
                tenant.UpdatedAt));
        }

        return new DashboardAuthContextSnapshot(
            identity,
            isPlatformAdmin,
            hasGlobalBillingPermission,
            roleCodes,
            permissions.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(),
            adminAuthAppIds,
            adminAuthAppCodes,
            tenantDtos,
            onboardingTenants,
            adminTenantIds);
    }

    private static DashboardAuthContextSnapshot EmptySnapshot(DashboardUserIdentityDto? user = null) => new(
        user,
        false,
        false,
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<DashboardTenantMembershipDto>(),
        Array.Empty<OnboardingTenantDto>(),
        new HashSet<Guid>());
}
