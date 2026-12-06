using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class DashboardContextAppsRepository : IDashboardContextAppsRepository
{
    private static readonly string[] ApplicationAdminAllocationRoles = ["APPLICATION_ADMIN", "NEXA_APPS_ADMIN"];

    private readonly AppsDbContext db;

    public DashboardContextAppsRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public Task<bool> HasSubscriberRecordAsync(string userId, CancellationToken cancellationToken)
    {
        return db.Subscribers.AsNoTracking()
            .AnyAsync(s => s.OwnerUserId == userId && (s.Status == "ACTIVE" || s.Status == "PENDING"), cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> ResolveAdministeredApplicationIdsAsync(
        string userId,
        IReadOnlyCollection<string> authApplicationIds,
        IReadOnlyCollection<string> authApplicationCodes,
        IReadOnlyCollection<string> activeTenantIds,
        CancellationToken cancellationToken)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        if (authApplicationIds.Count > 0 || authApplicationCodes.Count > 0)
        {
            var idArray = authApplicationIds.ToArray();
            var upperCodes = authApplicationCodes.Select(c => c.Trim().ToUpperInvariant()).ToArray();
            var matched = await db.Applications.AsNoTracking()
                .Where(app => idArray.Contains(app.Id) || upperCodes.Contains(app.Code.ToUpper()))
                .Select(app => app.Id)
                .ToListAsync(cancellationToken);

            foreach (var id in matched)
                result.Add(id);
        }

        if (activeTenantIds.Count > 0)
        {
            var now = DateTime.UtcNow;
            var tenantArray = activeTenantIds.ToArray();
            var adminAllocatedAppIds = await db.ApplicationUserAllocations.AsNoTracking()
                .Where(alloc =>
                    alloc.UserId == userId &&
                    tenantArray.Contains(alloc.TenantId) &&
                    alloc.ApprovalStatus == "APPROVED" &&
                    alloc.AllocationStatus == "ACTIVE" &&
                    alloc.AllocationStart <= now &&
                    (alloc.AllocationEnd == null || alloc.AllocationEnd > now) &&
                    alloc.RoleId != null &&
                    ApplicationAdminAllocationRoles.Contains(alloc.RoleId.ToUpper()))
                .Join(
                    db.ApplicationSubscriptions.AsNoTracking()
                        .Where(sub =>
                            tenantArray.Contains(sub.TenantId) &&
                            sub.Status == "ACTIVE" &&
                            (sub.ApprovalStatus == "APPROVED" || sub.ApprovalStatus == "NOT_REQUIRED") &&
                            (sub.SubscriptionEnd == null || sub.SubscriptionEnd > now)),
                    alloc => alloc.SubscriptionId,
                    sub => sub.Id,
                    (alloc, _) => alloc.ApplicationId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var id in adminAllocatedAppIds)
                result.Add(id);
        }

        return result.ToArray();
    }
}
