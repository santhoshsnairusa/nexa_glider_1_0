using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationManagementRepository : IApplicationManagementRepository
{
    private readonly AppsDbContext db;

    public ApplicationManagementRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<ApplicationDetailsDto>> ListApplicationsAsync(
        string? search,
        IReadOnlyCollection<string>? allowedApplicationIds,
        IReadOnlyCollection<string>? allowedApplicationCodes,
        CancellationToken cancellationToken)
    {
        var query = db.Applications.AsNoTracking();

        if (allowedApplicationIds is not null || allowedApplicationCodes is not null)
        {
            var idSet = allowedApplicationIds?.ToArray() ?? Array.Empty<string>();
            var codeSet = allowedApplicationCodes?.ToArray() ?? Array.Empty<string>();
            query = query.Where(application =>
                idSet.Contains(application.Id) ||
                codeSet.Contains(application.Code));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var escaped = EscapeLike(search.Trim());
            var pattern = $"%{escaped}%";
            query = query.Where(application =>
                EF.Functions.ILike(application.Name, pattern, "\\") ||
                EF.Functions.ILike(application.Code, pattern, "\\"));
        }

        var rows = await query
            .OrderByDescending(application => application.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToArray();
    }

    public async Task<ApplicationDetailsDto?> GetByIdAsync(string applicationId, CancellationToken cancellationToken)
    {
        var row = await db.Applications
            .AsNoTracking()
            .SingleOrDefaultAsync(application => application.Id == applicationId, cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public Task<string?> GetCodeByIdAsync(string applicationId, CancellationToken cancellationToken)
    {
        return db.Applications
            .AsNoTracking()
            .Where(application => application.Id == applicationId)
            .Select(application => application.Code)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ApplicationScopeContextDto?> GetApplicationContextAsync(
        string applicationId,
        CancellationToken cancellationToken)
    {
        var application = await db.Applications
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == applicationId, cancellationToken);

        if (application is null)
            return null;

        var now = DateTime.UtcNow;

        var activeSubscriptions = await db.ApplicationSubscriptions
            .AsNoTracking()
            .Where(subscription =>
                subscription.ApplicationId == applicationId &&
                subscription.Status == "ACTIVE" &&
                (subscription.SubscriptionEnd == null || subscription.SubscriptionEnd > now))
            .Select(subscription => new ApplicationActiveSubscriptionSummary(
                subscription.Id,
                subscription.TenantId,
                subscription.SubscriberUserId))
            .ToListAsync(cancellationToken);

        var activeSubscriptionIds = activeSubscriptions
            .Select(subscription => subscription.Id)
            .ToArray();

        var activeAllocations = activeSubscriptionIds.Length == 0
            ? new List<ApplicationActiveAllocationSummary>()
            : await db.ApplicationUserAllocations
                .AsNoTracking()
                .Where(allocation =>
                    allocation.ApplicationId == applicationId &&
                    activeSubscriptionIds.Contains(allocation.SubscriptionId) &&
                    allocation.AllocationStatus == "ACTIVE" &&
                    allocation.ApprovalStatus == "APPROVED" &&
                    allocation.AllocationStart <= now &&
                    (allocation.AllocationEnd == null || allocation.AllocationEnd > now))
                .Select(allocation => new ApplicationActiveAllocationSummary(
                    allocation.UserId,
                    allocation.TenantId,
                    allocation.SubscriptionId,
                    allocation.RoleId))
                .ToListAsync(cancellationToken);

        var existingUsers = await db.ApplicationUsers
            .AsNoTracking()
            .Where(user => user.ApplicationId == applicationId)
            .OrderByDescending(user => user.CreatedAt)
            .Select(user => new ApplicationUserDto(
                user.Id,
                user.ApplicationId,
                user.NexaAuthUserId,
                user.CreatedBy,
                user.CreatedAt,
                user.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new ApplicationScopeContextDto(
            ToDto(application),
            activeSubscriptions,
            activeAllocations,
            existingUsers);
    }

    public async Task<ApplicationDetailsDto?> UpdateWithUsersAsync(
        string applicationId,
        UpdateApplicationRequest request,
        string actorId,
        IReadOnlyCollection<string>? userIdsToAdd,
        IReadOnlyCollection<string>? userIdsToRemove,
        string? auditTenantId,
        CancellationToken cancellationToken)
    {
        var hasExistingTransaction = db.Database.CurrentTransaction is not null;
        await using var transaction = hasExistingTransaction
            ? null
            : await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var application = await db.Applications
                .SingleOrDefaultAsync(value => value.Id == applicationId, cancellationToken);
            if (application is null)
            {
                if (transaction is not null)
                    await transaction.RollbackAsync(cancellationToken);
                return null;
            }

            var now = DateTime.UtcNow;
            var previousStatus = application.Status;
            var previousOwnerId = application.OwnerId;

            if (request.Name is not null)
                application.Name = request.Name;
            if (request.Type is not null && !string.IsNullOrWhiteSpace(request.Type))
                application.Type = request.Type;
            if (request.Category is not null)
                application.Category = NullIfEmpty(request.Category);
            if (request.ApplicationCategoryId is not null)
                application.ApplicationCategoryId = NullIfEmpty(request.ApplicationCategoryId);
            if (request.ApplicationTypeId is not null)
                application.ApplicationTypeId = NullIfEmpty(request.ApplicationTypeId);
            if (request.InitiativeTypeId is not null)
                application.InitiativeTypeId = NullIfEmpty(request.InitiativeTypeId);
            if (request.ShortDescription is not null)
                application.ShortDescription = NullIfEmpty(request.ShortDescription);
            if (request.Description is not null)
                application.Description = NullIfEmpty(request.Description);
            if (request.Url is not null)
                application.Url = NullIfEmpty(request.Url);
            if (request.Logo is not null)
                application.Logo = NullIfEmpty(request.Logo);
            if (request.Status is not null)
                application.Status = request.Status;
            if (request.PublicationStatus is not null)
            {
                application.PublicationStatus = request.PublicationStatus;
                if (request.PublicationStatus == "PUBLISHED" && application.PublishedAt is null)
                    application.PublishedAt = now;
            }
            if (request.IsPubliclyVisible.HasValue)
                application.IsPubliclyVisible = request.IsPubliclyVisible.Value;
            if (!string.IsNullOrWhiteSpace(request.OwnerId))
                application.OwnerId = request.OwnerId;

            application.UpdatedBy = actorId;
            application.UpdatedAt = now;

            var addedIds = Array.Empty<string>();
            var removedIds = Array.Empty<string>();

            if (userIdsToAdd is not null || userIdsToRemove is not null)
            {
                var removeSet = (userIdsToRemove ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
                var addList = (userIdsToAdd ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray();

                if (removeSet.Count > 0)
                {
                    var rowsToRemove = await db.ApplicationUsers
                        .Where(row => row.ApplicationId == applicationId && removeSet.Contains(row.NexaAuthUserId))
                        .ToListAsync(cancellationToken);

                    if (rowsToRemove.Count > 0)
                    {
                        removedIds = rowsToRemove.Select(row => row.NexaAuthUserId).ToArray();
                        db.ApplicationUsers.RemoveRange(rowsToRemove);
                    }
                }

                if (addList.Length > 0)
                {
                    var alreadyPresent = await db.ApplicationUsers
                        .AsNoTracking()
                        .Where(row => row.ApplicationId == applicationId && addList.Contains(row.NexaAuthUserId))
                        .Select(row => row.NexaAuthUserId)
                        .ToListAsync(cancellationToken);
                    var presentSet = alreadyPresent.ToHashSet(StringComparer.Ordinal);

                    var toInsert = addList.Where(id => !presentSet.Contains(id)).ToArray();
                    foreach (var userId in toInsert)
                    {
                        db.ApplicationUsers.Add(new ApplicationUser
                        {
                            Id = Guid.NewGuid().ToString(),
                            ApplicationId = applicationId,
                            NexaAuthUserId = userId,
                            CreatedBy = actorId,
                            CreatedAt = now,
                            UpdatedAt = now
                        });
                    }

                    addedIds = toInsert;
                }
            }

            db.CatalogAuditLogs.Add(new CatalogAuditLog
            {
                Id = Guid.NewGuid(),
                ActorId = actorId,
                TenantId = auditTenantId,
                Action = "UPDATE",
                EntityType = "APPLICATION",
                EntityId = applicationId,
                Details = JsonSerializer.SerializeToElement(new
                {
                    applicationCode = application.Code,
                    previousStatus,
                    newStatus = application.Status,
                    previousOwnerId,
                    newOwnerId = application.OwnerId,
                    addedUserIds = addedIds,
                    removedUserIds = removedIds
                }),
                CreatedAt = now
            });

            if (!string.Equals(previousOwnerId, application.OwnerId, StringComparison.Ordinal))
            {
                db.CatalogAuditLogs.Add(new CatalogAuditLog
                {
                    Id = Guid.NewGuid(),
                    ActorId = actorId,
                    TenantId = auditTenantId,
                    Action = "OWNER_CHANGE",
                    EntityType = "APPLICATION",
                    EntityId = applicationId,
                    Details = JsonSerializer.SerializeToElement(new
                    {
                        applicationCode = application.Code,
                        previousOwnerId,
                        newOwnerId = application.OwnerId,
                        action = "APPLICATION_OWNER_CHANGED"
                    }),
                    CreatedAt = now
                });
            }

            if (!string.Equals(previousStatus, application.Status, StringComparison.Ordinal))
            {
                db.CatalogAuditLogs.Add(new CatalogAuditLog
                {
                    Id = Guid.NewGuid(),
                    ActorId = actorId,
                    TenantId = auditTenantId,
                    Action = "STATUS_CHANGE",
                    EntityType = "APPLICATION",
                    EntityId = applicationId,
                    Details = JsonSerializer.SerializeToElement(new
                    {
                        applicationCode = application.Code,
                        previousStatus,
                        newStatus = application.Status,
                        action = "APPLICATION_STATUS_CHANGED"
                    }),
                    CreatedAt = now
                });
            }

            await db.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return ToDto(application);
        }
        catch
        {
            if (transaction is not null)
                await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static ApplicationDetailsDto ToDto(AppApplication value) => new(
        value.Id,
        value.Code,
        value.Name,
        value.Description,
        value.ShortDescription,
        value.Url,
        value.Logo,
        value.Type,
        value.Category,
        value.ApplicationCategoryId,
        value.ApplicationTypeId,
        value.InitiativeTypeId,
        value.Status,
        value.PublicationStatus,
        value.IsPubliclyVisible,
        value.OwnerId,
        value.CreatedBy,
        value.UpdatedBy,
        value.CreatedAt,
        value.UpdatedAt);
}
