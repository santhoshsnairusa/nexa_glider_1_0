using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class HelpAccessAppsRepository : IHelpAccessAppsRepository
{
    private readonly AppsDbContext db;

    public HelpAccessAppsRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<HelpRegistryProjectDto>> ListAuthorizedApplicationsAsync(
        string userId,
        HelpAuthContextDto authContext,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var allowedStatuses = includeArchived
            ? new[] { "ACTIVE", "PUBLISHED", "ARCHIVED", "RETIRED" }
            : new[] { "ACTIVE", "PUBLISHED" };

        var query = db.Applications.AsNoTracking()
            .Where(app => allowedStatuses.Contains(app.Status));

        if (!authContext.IsPlatformAdmin)
        {
            var authorizedIds = await ResolveAuthorizedApplicationIdsAsync(userId, authContext, cancellationToken);
            var upperCodes = authContext.AuthApplicationCodes
                .Select(code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            query = query.Where(app =>
                app.OwnerId == userId ||
                authorizedIds.Contains(app.Id) ||
                upperCodes.Contains(app.Code.ToUpper()));
        }

        var rows = await query
            .OrderBy(app => app.Name)
            .Select(app => new HelpRegistryProjectDto(
                app.Code,
                app.Name,
                app.ShortDescription ?? app.Description,
                app.Status,
                app.Status == "ARCHIVED" || app.Status == "RETIRED",
                app.Logo,
                app.UpdatedAt))
            .ToListAsync(cancellationToken);

        return rows;
    }

    public async Task<bool> HasApplicationAccessAsync(
        string userId,
        HelpAuthContextDto authContext,
        string projectCode,
        CancellationToken cancellationToken)
    {
        var normalizedUpper = projectCode.Trim().ToUpperInvariant();
        var app = await db.Applications.AsNoTracking()
            .Where(item => item.Code.ToUpper() == normalizedUpper)
            .Select(item => new { item.Id, item.Code, item.OwnerId, item.Status })
            .SingleOrDefaultAsync(cancellationToken);

        if (app is null)
            return false;

        if (authContext.IsPlatformAdmin)
            return true;

        if (string.Equals(app.OwnerId, userId, StringComparison.Ordinal))
            return true;

        if (authContext.AuthApplicationIds.Contains(app.Id, StringComparer.Ordinal) ||
            authContext.AuthApplicationCodes.Contains(app.Code, StringComparer.OrdinalIgnoreCase))
            return true;

        var isAssignedAppUser = await db.ApplicationUsers.AsNoTracking()
            .AnyAsync(item => item.ApplicationId == app.Id && item.NexaAuthUserId == userId, cancellationToken);
        if (isAssignedAppUser)
            return true;

        if (authContext.ActiveTenantIds.Count == 0)
            return false;

        var now = DateTime.UtcNow;
        var activeTenantIds = authContext.ActiveTenantIds.ToArray();

        return await db.ApplicationUserAllocations.AsNoTracking()
            .Where(alloc =>
                alloc.ApplicationId == app.Id &&
                alloc.UserId == userId &&
                activeTenantIds.Contains(alloc.TenantId) &&
                alloc.ApprovalStatus == "APPROVED" &&
                alloc.AllocationStatus == "ACTIVE" &&
                alloc.AllocationStart <= now &&
                (alloc.AllocationEnd == null || alloc.AllocationEnd > now))
            .Join(
                db.ApplicationSubscriptions.AsNoTracking()
                    .Where(sub =>
                        sub.ApplicationId == app.Id &&
                        activeTenantIds.Contains(sub.TenantId) &&
                        sub.Status == "ACTIVE" &&
                        (sub.ApprovalStatus == "APPROVED" || sub.ApprovalStatus == "NOT_REQUIRED") &&
                        (sub.SubscriptionEnd == null || sub.SubscriptionEnd > now)),
                alloc => alloc.SubscriptionId,
                sub => sub.Id,
                (alloc, sub) => alloc.Id)
            .AnyAsync(cancellationToken);
    }

    private async Task<HashSet<string>> ResolveAuthorizedApplicationIdsAsync(
        string userId,
        HelpAuthContextDto authContext,
        CancellationToken cancellationToken)
    {
        var authorizedIds = new HashSet<string>(authContext.AuthApplicationIds, StringComparer.Ordinal);

        var assignedAppIds = await db.ApplicationUsers.AsNoTracking()
            .Where(item => item.NexaAuthUserId == userId)
            .Select(item => item.ApplicationId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var id in assignedAppIds)
            authorizedIds.Add(id);

        if (authContext.ActiveTenantIds.Count > 0)
        {
            var now = DateTime.UtcNow;
            var activeTenantIds = authContext.ActiveTenantIds.ToArray();

            var allocatedAppIds = await db.ApplicationUserAllocations.AsNoTracking()
                .Where(alloc =>
                    alloc.UserId == userId &&
                    activeTenantIds.Contains(alloc.TenantId) &&
                    alloc.ApprovalStatus == "APPROVED" &&
                    alloc.AllocationStatus == "ACTIVE" &&
                    alloc.AllocationStart <= now &&
                    (alloc.AllocationEnd == null || alloc.AllocationEnd > now))
                .Join(
                    db.ApplicationSubscriptions.AsNoTracking()
                        .Where(sub =>
                            activeTenantIds.Contains(sub.TenantId) &&
                            sub.Status == "ACTIVE" &&
                            (sub.ApprovalStatus == "APPROVED" || sub.ApprovalStatus == "NOT_REQUIRED") &&
                            (sub.SubscriptionEnd == null || sub.SubscriptionEnd > now)),
                    alloc => alloc.SubscriptionId,
                    sub => sub.Id,
                    (alloc, sub) => alloc.ApplicationId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var id in allocatedAppIds)
                authorizedIds.Add(id);
        }

        return authorizedIds;
    }
}
