using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class HelpAccessAuthRepository : IHelpAccessAuthRepository
{
    private static readonly HashSet<string> PlatformAdminRoleCodes = new(StringComparer.Ordinal)
    {
        "PLATFORM_SUPER_ADMIN", "SUPER_ADMIN", "ADMIN", "NEXA_ADMIN", "NEXA_APPS_ADMIN"
    };

    private readonly AuthDbContext db;

    public HelpAccessAuthRepository(AuthDbContext db)
    {
        this.db = db;
    }

    public async Task<HelpAuthContextDto> GetUserHelpAuthContextAsync(
        string userId,
        IReadOnlyCollection<string> jwtRoles,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(item => item.Id == userId)
            .Select(item => new { item.Status })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null || !string.Equals(user.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            return new HelpAuthContextDto(
                false,
                false,
                Array.Empty<string>(),
                Array.Empty<string>(),
                Array.Empty<string>());
        }

        var now = DateTime.UtcNow;
        var jwtRoleSet = jwtRoles.ToHashSet(StringComparer.Ordinal);

        var scopedPlatformAdmin = await db.UserRoleAssignments.AsNoTracking()
            .Where(item =>
                item.UserId == userId &&
                item.Status == "ACTIVE" &&
                item.RevokedAt == null &&
                item.EffectiveAt <= now &&
                (item.ExpiresAt == null || item.ExpiresAt > now) &&
                item.ScopeType == "PLATFORM")
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new { role.Code, role.Scope, role.IsActive })
            .Where(item => item.IsActive && item.Scope == "PLATFORM")
            .Select(item => item.Code)
            .ToListAsync(cancellationToken);

        var legacyPlatformAdmin = await db.UserRoles.AsNoTracking()
            .Where(item => item.UserId == userId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new { role.Code, role.Scope, role.IsActive })
            .Where(item => item.IsActive && item.Scope == "PLATFORM")
            .Select(item => item.Code)
            .ToListAsync(cancellationToken);

        var isPlatformAdmin =
            scopedPlatformAdmin.Any(code => PlatformAdminRoleCodes.Contains(code) && (jwtRoleSet.Count == 0 || jwtRoleSet.Contains(code))) ||
            legacyPlatformAdmin.Any(code => PlatformAdminRoleCodes.Contains(code) && (jwtRoleSet.Count == 0 || jwtRoleSet.Contains(code)));

        var activeTenantIds = await db.TenantUsers.AsNoTracking()
            .Where(item => item.UserId == userId && item.Status == "ACTIVE")
            .Join(db.Tenants, membership => membership.TenantId, tenant => tenant.Id,
                (membership, tenant) => new { membership.TenantId, tenant.Status })
            .Where(item => item.Status == "ACTIVE")
            .Select(item => item.TenantId.ToString())
            .Distinct()
            .ToListAsync(cancellationToken);

        var activeAuthApps = await db.UserApplicationAccess.AsNoTracking()
            .Where(item => item.UserId == userId && item.Status == "ACTIVE")
            .Join(db.Applications, access => access.ApplicationId, app => app.Id,
                (access, app) => new { app.Id, app.ApplicationCode, app.Status })
            .Where(item => item.Status == "ACTIVE" || item.Status == "PUBLISHED")
            .ToListAsync(cancellationToken);

        var authAppIds = activeAuthApps.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        var authAppCodes = activeAuthApps.Select(item => item.ApplicationCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        return new HelpAuthContextDto(
            true,
            isPlatformAdmin,
            activeTenantIds,
            authAppIds,
            authAppCodes);
    }
}
