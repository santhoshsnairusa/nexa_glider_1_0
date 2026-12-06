using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationReleaseRepository : IApplicationReleaseRepository
{
    private readonly AppsDbContext db;

    public ApplicationReleaseRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<ApplicationReleaseDto>> ListAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationReleases
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderByDescending(value => value.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToArray();
    }

    public async Task<ApplicationReleaseDto?> GetAsync(string applicationId, string releaseId, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationReleases.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == releaseId, cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public async Task<ReleaseOperationResult> CreateAsync(string applicationId, RegisterReleaseRequest request, string creatorId, CancellationToken cancellationToken)
    {
        var application = await db.Applications.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == applicationId, cancellationToken);
        if (application is null)
            return new(null, "APPLICATION_NOT_FOUND");

        if (await db.ApplicationReleases.AsNoTracking()
            .AnyAsync(value => value.ApplicationId == applicationId && value.Version == request.Version, cancellationToken))
            return new(null, "RELEASE_ALREADY_EXISTS");

        var hasExistingTransaction = db.Database.CurrentTransaction is not null;
        await using var transaction = hasExistingTransaction
            ? null
            : await db.Database.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var row = new ApplicationRelease
        {
            Id = Guid.NewGuid().ToString(),
            ApplicationId = applicationId,
            Version = request.Version,
            PlannedReleaseDate = NormalizeDateTime(request.PlannedReleaseDate),
            ActualReleaseDate = null,
            Status = "PLANNED",
            Description = request.Description?.Trim(),
            ReleaseNotes = request.ReleaseNotes?.Trim(),
            CreatedByUserId = creatorId,
            CreatedAt = now,
            UpdatedAt = now,
            Environment = "PRODUCTION",
            IsPublic = false
        };

        db.ApplicationReleases.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
                await transaction.RollbackAsync(cancellationToken);
            return new(null, "RELEASE_ALREADY_EXISTS");
        }
        await InsertAuditAsync(creatorId, applicationId, row.Id, "RELEASE_CREATED", row.Id, cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return new(ToDto(row), null);
    }

    public async Task<ReleaseOperationResult> UpdateAsync(string applicationId, string releaseId, UpdateReleaseRequest request, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationReleases
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == releaseId, cancellationToken);
        if (row is null)
            return new(null, "RELEASE_NOT_FOUND");

        var hasExistingTransaction = db.Database.CurrentTransaction is not null;
        await using var transaction = hasExistingTransaction
            ? null
            : await db.Database.BeginTransactionAsync(cancellationToken);
        if (request.PlannedReleaseDate.HasValue)
            row.PlannedReleaseDate = NormalizeDateTime(request.PlannedReleaseDate);
        else if (request.PlannedReleaseDate == null)
            row.PlannedReleaseDate = null;

        if (!string.IsNullOrWhiteSpace(request.Status))
            row.Status = request.Status.Trim().ToUpperInvariant();
        if (request.Description is not null)
            row.Description = request.Description.Trim();
        if (request.ReleaseNotes is not null)
            row.ReleaseNotes = request.ReleaseNotes.Trim();
        row.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
        return new(ToDto(row), null);
    }

    public async Task<ReleaseOperationResult> PublishAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.ApplicationReleases
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == releaseId, cancellationToken);
        if (row is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "RELEASE_NOT_FOUND");
        }
        if (row.Status == "RELEASED")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "RELEASE_ALREADY_PUBLISHED");
        }

        var application = await db.Applications.SingleOrDefaultAsync(value => value.Id == applicationId, cancellationToken);
        if (application is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "APPLICATION_NOT_FOUND");
        }

        var now = DateTime.UtcNow;
        row.Status = "RELEASED";
        row.ActualReleaseDate = now;
        row.UpdatedAt = now;
        application.CurrentVersion = row.Version;
        application.ReleaseDate = now;
        application.UpdatedBy = editorId;
        application.UpdatedAt = now;

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(editorId, applicationId, row.Id, "RELEASE_PUBLISHED", row.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToDto(row), null);
    }

    public async Task<ReleaseOperationResult> RollbackAsync(string applicationId, string releaseId, string editorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.ApplicationReleases
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == releaseId, cancellationToken);
        if (row is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "RELEASE_NOT_FOUND");
        }
        if (row.Status == "ROLLED_BACK")
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, "RELEASE_ALREADY_ROLLBACKED");
        }

        var now = DateTime.UtcNow;
        row.Status = "ROLLED_BACK";
        row.UpdatedAt = now;

        var application = await db.Applications.SingleOrDefaultAsync(value => value.Id == applicationId, cancellationToken);
        if (application is not null)
        {
            application.UpdatedBy = editorId;
            application.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(editorId, applicationId, row.Id, "RELEASE_ROLLBACK", row.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToDto(row), null);
    }

    public async Task<IReadOnlyCollection<ApplicationUserDto>> ListUsersAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationUsers
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderByDescending(value => value.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(value => new ApplicationUserDto(
            value.Id,
            value.ApplicationId,
            value.NexaAuthUserId,
            value.CreatedBy,
            value.CreatedAt,
            value.UpdatedAt)).ToArray();
    }

    private static DateTime? NormalizeDateTime(DateTime? value)
    {
        if (!value.HasValue)
            return null;

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static ApplicationReleaseDto ToDto(ApplicationRelease value) => new(
        value.Id,
        value.ApplicationId,
        value.Version,
        value.PlannedReleaseDate,
        value.ActualReleaseDate,
        value.Status,
        value.Description,
        value.ReleaseNotes,
        value.CreatedByUserId,
        value.CreatedAt,
        value.UpdatedAt,
        value.Environment,
        value.IsPublic);

    private async Task InsertAuditAsync(string actorId, string applicationId, string releaseId, string action, string entityId, CancellationToken cancellationToken)
    {
        var details = JsonSerializer.SerializeToElement(new
        {
            applicationId,
            releaseId,
            action
        });

        await db.CatalogAuditLogs.AddAsync(new CatalogAuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TenantId = null,
            Action = action,
            EntityType = "APPLICATION_RELEASE",
            EntityId = entityId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        }, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
