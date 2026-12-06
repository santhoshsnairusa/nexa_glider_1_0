using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;
using NexaService.Application.Features.Auth.DTOs;
using NexaService.Application.Features.Auth.Interfaces;

namespace NexaService.Infrastructure.Persistence.Auth;

public sealed class LookupRepository(AuthDbContext db) : ILookupRepository
{
    public Task<LookupCategoryDto?> GetActiveCategoryAsync(string code, CancellationToken cancellationToken)
        => GetCategoryAsync(code, false, cancellationToken);

    public Task<LookupCategoryDto?> GetManagedCategoryAsync(string code, CancellationToken cancellationToken)
        => GetCategoryAsync(code, true, cancellationToken);

    private async Task<LookupCategoryDto?> GetCategoryAsync(string code, bool includeInactive, CancellationToken cancellationToken)
    {
        var category = await db.LookupCategories.AsNoTracking()
            .Where(item => item.Code == code && (includeInactive || item.IsActive))
            .Select(item => new { item.Id, item.Code })
            .SingleOrDefaultAsync(cancellationToken);

        if (category is null) return null;

        var values = await db.LookupValues.AsNoTracking()
            .Where(item => item.CategoryId == category.Id && (includeInactive || item.IsActive))
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.DisplayName)
            .ThenBy(item => item.Code)
            .Select(item => new LookupValueDto(item.Id, item.Code, item.DisplayName, item.SortOrder, item.IsActive, item.IsSystem))
            .ToListAsync(cancellationToken);

        return new LookupCategoryDto(category.Code, values);
    }

    public async Task<LookupWriteResult> CreateValueAsync(string categoryCode, CreateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
    {
        var category = await db.LookupCategories.SingleOrDefaultAsync(item => item.Code == categoryCode, cancellationToken);
        if (category is null) return new(null, "NOT_FOUND");

        var now = DateTime.UtcNow;
        var value = new LookupValue
        {
            Id = Guid.NewGuid(), CategoryId = category.Id, Code = request.Code,
            DisplayName = request.DisplayName, SortOrder = request.SortOrder,
            IsActive = request.IsActive, IsDefault = false, IsSystem = false,
            CreatedAt = now, UpdatedAt = now
        };
        db.LookupValues.Add(value);
        AddAudit(actorId, "CREATE", categoryCode, value, now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new(null, "DUPLICATE");
        }

        return new(ToDto(value), null);
    }

    public async Task<LookupWriteResult> UpdateValueAsync(string categoryCode, Guid id, UpdateLookupValueRequest request, string actorId, CancellationToken cancellationToken)
    {
        var value = await db.LookupValues
            .Join(db.LookupCategories, item => item.CategoryId, category => category.Id, (item, category) => new { item, category.Code })
            .Where(row => row.Code == categoryCode && row.item.Id == id)
            .Select(row => row.item)
            .SingleOrDefaultAsync(cancellationToken);
        if (value is null) return new(null, "NOT_FOUND");
        if (value.IsSystem && value.IsActive && !request.IsActive) return new(null, "PROTECTED");

        var now = DateTime.UtcNow;
        value.DisplayName = request.DisplayName;
        value.SortOrder = request.SortOrder;
        value.IsActive = request.IsActive;
        value.UpdatedAt = now;
        AddAudit(actorId, "UPDATE", categoryCode, value, now);
        await db.SaveChangesAsync(cancellationToken);
        return new(ToDto(value), null);
    }

    private void AddAudit(string actorId, string action, string categoryCode, LookupValue value, DateTime now)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid().ToString(), ActorUserId = actorId, EventType = "LOOKUP_MANAGEMENT",
            Action = action, ResourceType = "LOOKUP_VALUE", ResourceId = value.Id.ToString(),
            Metadata = JsonSerializer.Serialize(new { categoryCode, value.Code, value.DisplayName, value.SortOrder, value.IsActive }),
            CreatedAt = now
        });
    }

    private static LookupValueDto ToDto(LookupValue value)
        => new(value.Id, value.Code, value.DisplayName, value.SortOrder, value.IsActive, value.IsSystem);
}