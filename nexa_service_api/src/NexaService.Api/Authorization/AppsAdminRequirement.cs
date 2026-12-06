using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;
using NexaService.Infrastructure.Persistence.Auth;

namespace NexaService.Api.Authorization;

public sealed class AppsAdminRequirement : IAuthorizationRequirement
{
}

public sealed record AppsAdminRole(string Code, string Scope, string? ApplicationId);

public static class AppsAdminAuthorization
{
    public static bool IsAuthorized(
        IReadOnlyCollection<string> jwtRoles,
        IReadOnlyCollection<AppsAdminRole> liveRoles,
        string? applicationId,
        bool activeApplicationAccess)
    {
        var matchedIds = string.IsNullOrWhiteSpace(applicationId)
            ? Array.Empty<string>()
            : new[] { applicationId };

        return IsAuthorized(jwtRoles, liveRoles, matchedIds, activeApplicationAccess, allowApplicationCollectionList: false);
    }

    public static bool IsAuthorized(
        IReadOnlyCollection<string> jwtRoles,
        IReadOnlyCollection<AppsAdminRole> liveRoles,
        IReadOnlyCollection<string> matchedApplicationIds,
        bool activeApplicationAccess,
        bool allowApplicationCollectionList = false)
    {
        foreach (var role in liveRoles)
        {
            if (role.Code is "PLATFORM_SUPER_ADMIN" or "SUPER_ADMIN" or "ADMIN" or "NEXA_ADMIN" &&
                role.Scope == "PLATFORM" &&
                jwtRoles.Contains(role.Code, StringComparer.Ordinal))
            {
                return true;
            }

            if (role.Code is not ("NEXA_APPS_ADMIN" or "APPLICATION_ADMIN") ||
                !jwtRoles.Contains(role.Code, StringComparer.Ordinal))
            {
                continue;
            }

            if (role.Code == "NEXA_APPS_ADMIN" && role.Scope == "PLATFORM")
            {
                return true;
            }

            if (role.Scope == "APPLICATION")
            {
                if (allowApplicationCollectionList &&
                    !string.IsNullOrWhiteSpace(role.ApplicationId) &&
                    activeApplicationAccess)
                {
                    return true;
                }

                if (matchedApplicationIds.Count > 0 &&
                    !string.IsNullOrWhiteSpace(role.ApplicationId) &&
                    matchedApplicationIds.Contains(role.ApplicationId, StringComparer.Ordinal) &&
                    activeApplicationAccess)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

public sealed class AppsAdminHandler : AuthorizationHandler<AppsAdminRequirement>
{
    private readonly AuthDbContext db;
    private readonly IApplicationManagementRepository applications;

    public AppsAdminHandler(AuthDbContext db, IApplicationManagementRepository applications)
    {
        this.db = db;
        this.applications = applications;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AppsAdminRequirement requirement)
    {
        var principal = context.User;
        if (principal.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var userId = principal.FindFirstValue("sub");
        var authVersionText = principal.FindFirstValue("authVersion");
        if (string.IsNullOrWhiteSpace(userId) || !int.TryParse(authVersionText, out var authVersion))
        {
            return;
        }

        var jwtRoles = principal.FindAll("roles")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToHashSet(StringComparer.Ordinal);
        var liveRoles = new List<AppsAdminRole>();

        var user = await db.Users.AsNoTracking()
            .Where(value => value.Id == userId)
            .Select(value => new { value.Status, value.AuthVersion })
            .SingleOrDefaultAsync();

        if (user is null || user.Status != "ACTIVE" || user.AuthVersion != authVersion)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var scopedAssignments = await db.UserRoleAssignments
            .AsNoTracking()
            .Where(value => value.UserId == userId &&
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
            .ToListAsync();

        foreach (var assignment in scopedAssignments)
        {
            if (!assignment.IsActive || assignment.Scope != assignment.ScopeType)
            {
                continue;
            }

            if (assignment.Code is "PLATFORM_SUPER_ADMIN" or "SUPER_ADMIN" or "ADMIN" or "NEXA_ADMIN" or "NEXA_APPS_ADMIN" or "APPLICATION_ADMIN")
            {
                liveRoles.Add(new AppsAdminRole(assignment.Code, assignment.ScopeType, assignment.ApplicationId));
            }
        }

        var legacyRoles = await db.UserRoles
            .AsNoTracking()
            .Where(value => value.UserId == userId)
            .Join(db.Roles, assignment => assignment.RoleId, role => role.Id,
                (assignment, role) => new { assignment.ApplicationId, role.Code, role.Scope, role.IsActive })
            .ToListAsync();

        foreach (var role in legacyRoles)
        {
            if (!role.IsActive)
            {
                continue;
            }

            if (role.Code is "PLATFORM_SUPER_ADMIN" or "SUPER_ADMIN" or "ADMIN" or "NEXA_ADMIN" or "NEXA_APPS_ADMIN" or "APPLICATION_ADMIN")
            {
                liveRoles.Add(new AppsAdminRole(role.Code, role.Scope, role.ApplicationId));
            }
        }

        var routeApplicationId = GetApplicationId(context.Resource);
        var matchedApplicationIds = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(routeApplicationId))
        {
            matchedApplicationIds.Add(routeApplicationId);
            var appCode = await applications.GetCodeByIdAsync(routeApplicationId, CancellationToken.None);
            if (!string.IsNullOrWhiteSpace(appCode))
            {
                var authAppIds = await db.Applications
                    .AsNoTracking()
                    .Where(app => app.Status == "ACTIVE" && (app.Id == routeApplicationId || app.ApplicationCode == appCode))
                    .Select(app => app.Id)
                    .ToListAsync();
                matchedApplicationIds.UnionWith(authAppIds);
            }
        }

        var allowCollectionList = IsApplicationsCollectionListRequest(context.Resource);
        bool activeApplicationAccess;
        if (matchedApplicationIds.Count > 0)
        {
            var matchedArray = matchedApplicationIds.ToArray();
            activeApplicationAccess = await db.UserApplicationAccess
                .AsNoTracking()
                .AnyAsync(value => value.UserId == userId &&
                                   matchedArray.Contains(value.ApplicationId) &&
                                   value.Status == "ACTIVE");
        }
        else if (allowCollectionList)
        {
            var adminAppIds = liveRoles
                .Where(role => role.Scope == "APPLICATION" && !string.IsNullOrWhiteSpace(role.ApplicationId))
                .Select(role => role.ApplicationId!)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            activeApplicationAccess = adminAppIds.Length > 0 &&
                await db.UserApplicationAccess
                    .AsNoTracking()
                    .AnyAsync(value => value.UserId == userId &&
                                       adminAppIds.Contains(value.ApplicationId) &&
                                       value.Status == "ACTIVE");
        }
        else
        {
            activeApplicationAccess = false;
        }

        if (AppsAdminAuthorization.IsAuthorized(jwtRoles, liveRoles, matchedApplicationIds, activeApplicationAccess, allowCollectionList))
        {
            context.Succeed(requirement);
        }
    }

    private static bool IsApplicationsCollectionListRequest(object? resource)
    {
        if (resource is not HttpContext httpContext)
            return false;

        if (!HttpMethods.IsGet(httpContext.Request.Method))
            return false;

        var path = httpContext.Request.Path.Value?.TrimEnd('/') ?? string.Empty;
        return string.Equals(path, "/api/applications", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(path, "/api/apps", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetApplicationId(object? resource)
    {
        if (resource is not HttpContext httpContext)
        {
            return null;
        }

        if (httpContext.Request.RouteValues.TryGetValue("applicationId", out var applicationId) &&
            applicationId is not null)
        {
            return applicationId.ToString();
        }

        if (httpContext.Request.RouteValues.TryGetValue("id", out var id) &&
            id is not null)
        {
            return id.ToString();
        }

        return null;
    }
}
