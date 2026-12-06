using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationFeatureRepository : IApplicationFeatureRepository
{
    private readonly AppsDbContext db;

    public ApplicationFeatureRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<ApplicationFeatureDto>> ListFeaturesAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationFeatures
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.CreatedAt)
            .ToListAsync(cancellationToken);
        return rows.Select(ToFeatureDto).ToArray();
    }

    public async Task<IReadOnlyCollection<FeatureCategoryDto>> ListCategoriesAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationFeatureCategories
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderBy(value => value.DisplayOrder)
            .ToListAsync(cancellationToken);
        return rows.Select(ToCategoryDto).ToArray();
    }

    public async Task<IReadOnlyCollection<FeatureSuggestionDto>> ListSuggestionsByTypeAsync(string featureType, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationFeatures
            .AsNoTracking()
            .Where(value => value.FeatureType == featureType && value.Status != "RETIRED")
            .OrderBy(value => value.FeatureName)
            .ThenBy(value => value.CreatedAt)
            .Select(value => new FeatureSuggestionDto(
                value.FeatureName,
                value.Description,
                value.FeatureType,
                value.Category,
                value.DefaultUnit))
            .ToListAsync(cancellationToken);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var distinct = new List<FeatureSuggestionDto>();
        foreach (var row in rows)
        {
            var trimmedName = row.FeatureName.Trim();
            if (trimmedName.Length > 0 && seen.Add(trimmedName))
                distinct.Add(row with { FeatureName = trimmedName });
        }

        return distinct;
    }

    public async Task<ApplicationFeatureDto?> GetFeatureAsync(string applicationId, string featureId, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationFeatures.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == featureId, cancellationToken);
        return row is null ? null : ToFeatureDto(row);
    }

    public async Task<FeatureOperationResult> CreateCategoryAsync(string applicationId, FeatureCategoryRequest request, string actorId, CancellationToken cancellationToken)
    {
        var applicationExists = await db.Applications.AsNoTracking()
            .AnyAsync(value => value.Id == applicationId, cancellationToken);
        if (!applicationExists)
            return new(null, null, "APPLICATION_NOT_FOUND");

        var code = request.CategoryCode.Trim().ToUpperInvariant();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.ApplicationFeatureCategories
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.CategoryCode == code, cancellationToken);
        var now = DateTime.UtcNow;

        if (existing is null)
        {
            existing = new ApplicationFeatureCategory
            {
                Id = Guid.NewGuid().ToString(),
                ApplicationId = applicationId,
                CategoryCode = code,
                CategoryName = request.CategoryName.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                DisplayOrder = request.DisplayOrder,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.ApplicationFeatureCategories.Add(existing);
        }
        else
        {
            existing.CategoryName = request.CategoryName.Trim();
            existing.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            existing.DisplayOrder = request.DisplayOrder;
            existing.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, applicationId, existing.Id, "FEATURE_CATEGORY_CREATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(null, ToCategoryDto(existing), null);
    }

    public async Task<FeatureOperationResult> CreateFeatureAsync(string applicationId, CreateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
    {
        var applicationExists = await db.Applications.AsNoTracking()
            .AnyAsync(value => value.Id == applicationId, cancellationToken);
        if (!applicationExists)
            return new(null, null, "APPLICATION_NOT_FOUND");

        var featureType = (request.FeatureType ?? "BOOLEAN").Trim().ToUpperInvariant();
        string code;
        if (request.FeatureCode is null)
        {
            var existingCodes = await db.ApplicationFeatures
                .AsNoTracking()
                .Where(value => value.ApplicationId == applicationId)
                .Select(value => value.FeatureCode)
                .ToListAsync(cancellationToken);
            code = FeatureCodeGenerator.GenerateNextCode(featureType, existingCodes);
        }
        else
        {
            code = request.FeatureCode.Trim().ToUpperInvariant();
            if (await db.ApplicationFeatures.AsNoTracking()
                .AnyAsync(value => value.ApplicationId == applicationId && value.FeatureCode == code, cancellationToken))
                return new(null, null, "FEATURE_ALREADY_EXISTS");
        }

        if (!await IsValidCategoryAsync(applicationId, request.CategoryId, cancellationToken))
            return new(null, null, "CATEGORY_NOT_FOUND");
        if (!await IsValidParentAsync(applicationId, request.ParentFeatureId, null, cancellationToken))
            return new(null, null, "PARENT_FEATURE_NOT_FOUND");

        var status = (request.Status ?? "ACTIVE").Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;
        var displayOrder = request.DisplayOrder;
        if (!displayOrder.HasValue)
        {
            var max = await db.ApplicationFeatures.AsNoTracking()
                .Where(value => value.ApplicationId == applicationId)
                .MaxAsync(value => (int?)value.DisplayOrder, cancellationToken);
            displayOrder = (max ?? 0) + 1;
        }

        var hasExistingTransaction = db.Database.CurrentTransaction is not null;
        await using var transaction = hasExistingTransaction
            ? null
            : await db.Database.BeginTransactionAsync(cancellationToken);
        var row = new ApplicationFeature
        {
            Id = Guid.NewGuid().ToString(),
            ApplicationId = applicationId,
            FeatureCode = code,
            FeatureName = request.FeatureName.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Category = string.IsNullOrWhiteSpace(request.Category) ? "CORE" : request.Category.Trim().ToUpperInvariant(),
            CategoryId = request.CategoryId,
            FeatureType = featureType,
            DisplayOrder = displayOrder.Value,
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim(),
            IsPubliclyVisible = request.IsPubliclyVisible ?? true,
            IsAvailableForSubscription = request.IsAvailableForSubscription ?? true,
            IsIndependentlySellable = request.IsIndependentlySellable ?? false,
            IsOptionalAddon = request.IsOptionalAddon ?? false,
            DefaultUnit = string.IsNullOrWhiteSpace(request.DefaultUnit) ? null : request.DefaultUnit.Trim(),
            IsActive = request.Status is null ? request.IsActive ?? true : status == "ACTIVE",
            CreatedBy = actorId,
            UpdatedBy = actorId,
            CreatedAt = now,
            UpdatedAt = now,
            ParentFeatureId = request.ParentFeatureId,
            ReferencedApplicationId = null,
            SaleMode = "INCLUDED",
            Status = status
        };

        db.ApplicationFeatures.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, applicationId, row.Id, "FEATURE_CREATED", cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
                await transaction.RollbackAsync(cancellationToken);
            return new(null, null, "FEATURE_ALREADY_EXISTS");
        }

        return new(ToFeatureDto(row), null, null);
    }

    public async Task<FeatureOperationResult> UpdateFeatureAsync(string applicationId, string featureId, UpdateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationFeatures
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == featureId, cancellationToken);
        if (row is null)
            return new(null, null, "FEATURE_NOT_FOUND");

        if (!await IsValidCategoryAsync(applicationId, request.CategoryId, cancellationToken))
            return new(null, null, "CATEGORY_NOT_FOUND");
        if (request.ParentFeatureId == featureId)
            return new(null, null, "INVALID_PARENT_FEATURE");
        if (request.ParentFeatureId is not null &&
            !await IsValidParentAsync(applicationId, request.ParentFeatureId, featureId, cancellationToken))
            return new(null, null, "INVALID_PARENT_FEATURE");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (request.FeatureName is not null) row.FeatureName = request.FeatureName.Trim();
        if (request.Description is not null) row.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.Category is not null) row.Category = request.Category.Trim().ToUpperInvariant();
        if (request.CategoryIdSpecified)
            row.CategoryId = string.IsNullOrWhiteSpace(request.CategoryId) ? null : request.CategoryId;
        if (request.FeatureType is not null) row.FeatureType = request.FeatureType.Trim().ToUpperInvariant();
        if (request.ParentFeatureIdSpecified)
            row.ParentFeatureId = string.IsNullOrWhiteSpace(request.ParentFeatureId) ? null : request.ParentFeatureId;
        if (request.DisplayOrder.HasValue) row.DisplayOrder = request.DisplayOrder.Value;
        if (request.Icon is not null) row.Icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim();
        if (request.Status is not null)
        {
            row.Status = request.Status.Trim().ToUpperInvariant();
            row.IsActive = row.Status == "ACTIVE";
        }
        if (request.IsActive.HasValue && request.Status is null) row.IsActive = request.IsActive.Value;
        if (request.IsPubliclyVisible.HasValue) row.IsPubliclyVisible = request.IsPubliclyVisible.Value;
        if (request.IsAvailableForSubscription.HasValue) row.IsAvailableForSubscription = request.IsAvailableForSubscription.Value;
        if (request.IsIndependentlySellable.HasValue) row.IsIndependentlySellable = request.IsIndependentlySellable.Value;
        if (request.IsOptionalAddon.HasValue) row.IsOptionalAddon = request.IsOptionalAddon.Value;
        if (request.DefaultUnit is not null) row.DefaultUnit = string.IsNullOrWhiteSpace(request.DefaultUnit) ? null : request.DefaultUnit.Trim();

        row.UpdatedBy = actorId;
        row.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, applicationId, row.Id, "FEATURE_UPDATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToFeatureDto(row), null, null);
    }

    public async Task<FeatureOperationResult> RetireFeatureAsync(string applicationId, string featureId, string actorId, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationFeatures
            .SingleOrDefaultAsync(value => value.ApplicationId == applicationId && value.Id == featureId, cancellationToken);
        if (row is null)
            return new(null, null, "FEATURE_NOT_FOUND");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        row.Status = "RETIRED";
        row.IsActive = false;
        row.IsAvailableForSubscription = false;
        row.UpdatedBy = actorId;
        row.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, applicationId, row.Id, "FEATURE_RETIRED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToFeatureDto(row), null, null);
    }

    private async Task<bool> IsValidCategoryAsync(string applicationId, string? categoryId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
            return true;
        return await db.ApplicationFeatureCategories.AsNoTracking()
            .AnyAsync(value => value.ApplicationId == applicationId && value.Id == categoryId, cancellationToken);
    }

    private async Task<bool> IsValidParentAsync(string applicationId, string? parentFeatureId, string? featureId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parentFeatureId))
            return true;
        if (parentFeatureId == featureId)
            return false;

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var currentId = parentFeatureId;
        while (!string.IsNullOrWhiteSpace(currentId))
        {
            if (currentId == featureId)
                return false;
            if (!visited.Add(currentId))
                return false;

            var parent = await db.ApplicationFeatures.AsNoTracking()
                .Where(value => value.ApplicationId == applicationId && value.Id == currentId)
                .Select(value => new { value.ParentFeatureId })
                .SingleOrDefaultAsync(cancellationToken);
            if (parent is null)
                return false;
            currentId = parent.ParentFeatureId;
        }
        return true;
    }

    private async Task InsertAuditAsync(string actorId, string applicationId, string entityId, string action, CancellationToken cancellationToken)
    {
        var details = JsonSerializer.SerializeToElement(new { applicationId, entityId, action });
        db.CatalogAuditLogs.Add(new CatalogAuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TenantId = null,
            Action = action,
            EntityType = "APPLICATION_FEATURE",
            EntityId = entityId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static FeatureCategoryDto ToCategoryDto(ApplicationFeatureCategory value) => new(
        value.Id, value.ApplicationId, value.CategoryCode, value.CategoryName,
        value.Description, value.DisplayOrder, value.CreatedAt, value.UpdatedAt);

    private static ApplicationFeatureDto ToFeatureDto(ApplicationFeature value) => new(
        value.Id, value.ApplicationId, value.FeatureCode, value.FeatureName,
        value.Description, value.Category, value.CategoryId, value.FeatureType,
        value.DisplayOrder, value.Icon, value.IsPubliclyVisible,
        value.IsAvailableForSubscription, value.IsIndependentlySellable,
        value.IsOptionalAddon, value.DefaultUnit, value.IsActive,
        value.ParentFeatureId, value.ReferencedApplicationId, value.SaleMode,
        value.Status, value.CreatedBy, value.UpdatedBy, value.CreatedAt, value.UpdatedAt);
}
