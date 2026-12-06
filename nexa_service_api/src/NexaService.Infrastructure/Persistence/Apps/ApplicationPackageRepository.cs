using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationPackageRepository : IApplicationPackageRepository
{
    private readonly AppsDbContext db;
    private readonly ICodeSequenceGenerator sequenceGenerator;

    public ApplicationPackageRepository(AppsDbContext db, ICodeSequenceGenerator sequenceGenerator)
    {
        this.db = db;
        this.sequenceGenerator = sequenceGenerator;
    }

    public async Task<IReadOnlyCollection<ApplicationPackageDto>> ListByApplicationAsync(string applicationId, CancellationToken cancellationToken)
    {
        var rows = await db.ApplicationPackages
            .AsNoTracking()
            .Where(value => value.ApplicationId == applicationId)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(ToDto).ToArray();
    }

    public async Task<ApplicationPackageDto?> GetByIdAsync(string packageId, CancellationToken cancellationToken)
    {
        var row = await db.ApplicationPackages
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == packageId, cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<ApplicationPackageMutationResult> CreateAsync(
        CreateApplicationPackageRequest request,
        string packageTypeCode,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var application = await db.Applications
                .AsNoTracking()
                .Where(value => value.Id == request.ApplicationId)
                .Select(value => new { value.Id, value.Code })
                .SingleOrDefaultAsync(cancellationToken);

            if (application is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "APPLICATION_NOT_FOUND", "Registered application not found.");
            }

            if (string.IsNullOrWhiteSpace(application.Code))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "APPLICATION_CODE_MISSING", "Registered application does not have a valid application code.");
            }

            var prefix = PackageCodeGenerator.BuildPrefix(application.Code, packageTypeCode);
            var existingCodes = await db.ApplicationPackages
                .AsNoTracking()
                .Where(value => value.ApplicationId == application.Id)
                .Select(value => value.PackageCode)
                .ToListAsync(cancellationToken);

            var maxExisting = PackageCodeGenerator.ExtractMaxSequence(prefix, existingCodes);
            var scopeKey = $"PKG:{application.Id}";

            for (var attempt = 0; attempt < 25; attempt++)
            {
                var sequence = await sequenceGenerator.AllocateNextAsync(scopeKey, packageTypeCode, maxExisting, cancellationToken);
                var generatedCode = PackageCodeGenerator.FormatCode(application.Code, packageTypeCode, sequence);

                var inserted = await TryInsertPackageAsync(request, generatedCode, cancellationToken);
                if (inserted is not null)
                {
                    await InsertAuditAsync(actorId, inserted.Id, "PACKAGE_CREATED", new
                    {
                        applicationId = inserted.ApplicationId,
                        packageCode = inserted.PackageCode,
                        tier = inserted.Tier,
                        packageTypeCode
                    }, cancellationToken);

                    if (transaction is not null)
                        await transaction.CommitAsync(cancellationToken);

                    return new(inserted, null);
                }
            }

            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            return new(null, "PACKAGE_CODE_CONFLICT", "Unable to allocate a unique package code.");
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ApplicationPackageMutationResult> UpdateAsync(
        string packageId,
        UpdateApplicationPackageRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var entity = await db.ApplicationPackages
                .SingleOrDefaultAsync(value => value.Id == packageId, cancellationToken);

            if (entity is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "PACKAGE_NOT_FOUND", "Package not found.");
            }

            if (!string.IsNullOrWhiteSpace(request.PackageCode) &&
                !string.Equals(request.PackageCode.Trim(), entity.PackageCode, StringComparison.OrdinalIgnoreCase))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, "PACKAGE_CODE_IMMUTABLE", "Package code is immutable and cannot be modified.");
            }

            if (request.PackageName is not null) entity.PackageName = request.PackageName;
            if (request.Tier is not null) entity.Tier = request.Tier;
            if (request.Description is not null) entity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            if (request.ShortDescription is not null) entity.ShortDescription = string.IsNullOrWhiteSpace(request.ShortDescription) ? null : request.ShortDescription.Trim();
            if (request.DisplayOrder.HasValue) entity.DisplayOrder = request.DisplayOrder.Value;
            if (request.IsHighlighted.HasValue) entity.IsHighlighted = request.IsHighlighted.Value;
            if (request.MinimumUsers.HasValue) entity.MinimumUsers = request.MinimumUsers.Value;
            if (request.MaximumUsers.HasValue) entity.MaximumUsers = request.MaximumUsers.Value;
            if (request.TrialDays.HasValue) entity.TrialDays = request.TrialDays.Value;
            if (request.Status is not null) entity.Status = request.Status;
            if (request.PublicationStatus is not null)
            {
                entity.PublicationStatus = request.PublicationStatus;
                if (request.PublicationStatus == "PUBLISHED" && entity.PublishedAt is null)
                    entity.PublishedAt = DateTime.UtcNow;
            }
            if (request.MonthlyPrice.HasValue)
            {
                entity.MonthlyPrice = request.MonthlyPrice.Value;
                entity.Price = request.MonthlyPrice.Value;
            }
            if (request.AnnualPrice.HasValue) entity.AnnualPrice = request.AnnualPrice.Value;
            if (request.Currency is not null) entity.Currency = request.Currency;
            if (request.BillingCycle is not null) entity.BillingCycle = request.BillingCycle;
            if (request.PricingModel is not null) entity.PricingModel = request.PricingModel;

            entity.UpdatedAt = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, entity.Id, "PACKAGE_UPDATED", new
            {
                applicationId = entity.ApplicationId,
                packageCode = entity.PackageCode,
                tier = entity.Tier,
                status = entity.Status
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(ToDto(entity), null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(string packageId, string actorId, CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var entity = await db.ApplicationPackages
                .SingleOrDefaultAsync(value => value.Id == packageId, cancellationToken);
            if (entity is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            db.ApplicationPackages.Remove(entity);
            await db.SaveChangesAsync(cancellationToken);
            await InsertAuditAsync(actorId, entity.Id, "PACKAGE_DELETED", new
            {
                applicationId = entity.ApplicationId,
                packageCode = entity.PackageCode
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return true;
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PublishPackagesResult> PublishSnapshotAsync(
        string applicationId,
        string? changeNote,
        string actorId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var app = await db.Applications.AsNoTracking()
                .Where(value => value.Id == applicationId)
                .Select(value => new { value.Id, value.Code, value.Name })
                .SingleOrDefaultAsync(cancellationToken);
            if (app is null)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                return new(null, 0, null, "APPLICATION_NOT_FOUND", "Application not found.");
            }

            var packages = await db.ApplicationPackages
                .Where(value => value.ApplicationId == applicationId && value.Status == "ACTIVE")
                .OrderBy(value => value.DisplayOrder)
                .ThenBy(value => value.CreatedAt)
                .ToListAsync(cancellationToken);

            var features = await db.ApplicationFeatures.AsNoTracking()
                .Where(value => value.ApplicationId == applicationId && value.IsActive && value.Status != "RETIRED")
                .OrderBy(value => value.DisplayOrder)
                .ToListAsync(cancellationToken);

            var currentPublications = await db.PackagePublications
                .Where(value => value.ApplicationId == applicationId && value.IsCurrent)
                .ToListAsync(cancellationToken);

            var nextVersion = (await db.PackagePublications.AsNoTracking()
                .Where(value => value.ApplicationId == applicationId)
                .MaxAsync(value => (int?)value.Version, cancellationToken) ?? 0) + 1;

            var nowUnspecified = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            var nowUtc = DateTime.UtcNow;

            foreach (var previous in currentPublications)
            {
                previous.IsCurrent = false;
                previous.UpdatedAt = nowUnspecified;
            }

            foreach (var pkg in packages)
            {
                pkg.PublicationStatus = "PUBLISHED";
                pkg.PublishedAt = nowUtc;
                pkg.UpdatedAt = nowUnspecified;
            }

            var snapshot = JsonSerializer.SerializeToElement(new
            {
                application = new { id = app.Id, code = app.Code, name = app.Name },
                tiers = packages.Select(item => item.Tier).Distinct(StringComparer.Ordinal).ToArray(),
                packages = packages.Select(item => new
                {
                    id = item.Id,
                    packageCode = item.PackageCode,
                    packageName = item.PackageName,
                    description = item.Description,
                    shortDescription = item.ShortDescription,
                    tier = item.Tier,
                    status = item.Status,
                    publicationStatus = item.PublicationStatus,
                    displayOrder = item.DisplayOrder,
                    isHighlighted = item.IsHighlighted,
                    minimumUsers = item.MinimumUsers,
                    maximumUsers = item.MaximumUsers,
                    trialDays = item.TrialDays,
                    monthlyPrice = item.MonthlyPrice,
                    annualPrice = item.AnnualPrice,
                    currency = item.Currency ?? "USD",
                    billingCycle = item.BillingCycle,
                    pricingModel = item.PricingModel
                }).ToArray(),
                features = features.Select(item => new
                {
                    id = item.Id,
                    featureCode = item.FeatureCode,
                    featureName = item.FeatureName,
                    featureType = item.FeatureType,
                    category = item.Category,
                    description = item.Description,
                    displayOrder = item.DisplayOrder
                }).ToArray()
            });

            var publication = new PackagePublication
            {
                Id = Guid.NewGuid().ToString(),
                ApplicationId = applicationId,
                Version = nextVersion,
                PublishedBy = actorId,
                SnapshotData = snapshot,
                IsCurrent = true,
                PublishedAt = nowUnspecified,
                CreatedAt = nowUnspecified,
                UpdatedAt = nowUnspecified,
                Status = "PUBLISHED",
                ChangeNote = string.IsNullOrWhiteSpace(changeNote) ? null : changeNote.Trim()
            };

            db.PackagePublications.Add(publication);
            await db.SaveChangesAsync(cancellationToken);

            await InsertAuditAsync(actorId, publication.Id, "PACKAGES_PUBLISHED", new
            {
                applicationId,
                version = nextVersion,
                packageCount = packages.Count
            }, cancellationToken);

            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new(publication.Id, nextVersion, nowUtc, null);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<ApplicationPackageDto?> TryInsertPackageAsync(
        CreateApplicationPackageRequest request,
        string packageCode,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString();
        var nowUnspecified = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var publishedAt = string.Equals(request.PublicationStatus, "PUBLISHED", StringComparison.Ordinal)
            ? DateTime.UtcNow
            : (DateTime?)null;

        var displayOrder = request.DisplayOrder ?? 1;
        var isHighlighted = request.IsHighlighted ?? false;
        var minimumUsers = request.MinimumUsers ?? 1;
        var maximumUsers = request.MaximumUsers ?? 0;
        var trialDays = request.TrialDays ?? 0;
        var monthlyPrice = request.MonthlyPrice ?? 0m;
        var annualPrice = request.AnnualPrice ?? 0m;
        var currency = request.Currency ?? "USD";
        var billingCycle = request.BillingCycle ?? "MONTHLY";
        var pricingModel = request.PricingModel ?? "FLAT_RATE";
        var tier = request.Tier ?? "CUSTOM";
        var status = request.Status ?? "ACTIVE";
        var publicationStatus = request.PublicationStatus ?? "DRAFT";

        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "nexa_app_manager"."ApplicationPackage"
              ("id", "applicationId", "packageCode", "packageName", "description", "shortDescription",
               "featuresCsv", "displayOrder", "isHighlighted", "minimumUsers", "maximumUsers",
               "minimumVessels", "trialDays", "status", "price", "currency", "billingCycle",
               "monthlyPrice", "annualPrice", "pricingModel", "annualDiscountPercent", "minimumSeats",
               "createdAt", "updatedAt", "tier", "publicationStatus", "publishedAt")
            VALUES
              (@id, @applicationId, @packageCode, @packageName, @description, @shortDescription,
               '', @displayOrder, @isHighlighted, @minimumUsers, @maximumUsers,
               0, @trialDays, @status, @price, @currency, @billingCycle,
               @monthlyPrice, @annualPrice, @pricingModel, 0, @minimumSeats,
               @createdAt, @updatedAt, @tier, @publicationStatus, @publishedAt)
            ON CONFLICT ("applicationId", "packageCode") DO NOTHING
            """;

        AddParameter(command, "id", id);
        AddParameter(command, "applicationId", request.ApplicationId);
        AddParameter(command, "packageCode", packageCode);
        AddParameter(command, "packageName", request.PackageName);
        AddParameter(command, "description", (object?)request.Description ?? DBNull.Value);
        AddParameter(command, "shortDescription", (object?)request.ShortDescription ?? DBNull.Value);
        AddParameter(command, "displayOrder", displayOrder);
        AddParameter(command, "isHighlighted", isHighlighted);
        AddParameter(command, "minimumUsers", minimumUsers);
        AddParameter(command, "maximumUsers", maximumUsers);
        AddParameter(command, "trialDays", trialDays);
        AddParameter(command, "status", status);
        AddParameter(command, "price", monthlyPrice);
        AddParameter(command, "currency", currency);
        AddParameter(command, "billingCycle", billingCycle);
        AddParameter(command, "monthlyPrice", monthlyPrice);
        AddParameter(command, "annualPrice", annualPrice);
        AddParameter(command, "pricingModel", pricingModel);
        AddParameter(command, "minimumSeats", Math.Max(1, minimumUsers));
        AddParameter(command, "createdAt", nowUnspecified);
        AddParameter(command, "updatedAt", nowUnspecified);
        AddParameter(command, "tier", tier);
        AddParameter(command, "publicationStatus", publicationStatus);
        AddParameter(command, "publishedAt", (object?)publishedAt ?? DBNull.Value);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
            return null;

        return new ApplicationPackageDto(
            id,
            request.ApplicationId,
            packageCode,
            request.PackageName,
            request.Description,
            request.ShortDescription,
            tier,
            publicationStatus,
            status,
            displayOrder,
            isHighlighted,
            minimumUsers,
            maximumUsers,
            trialDays,
            monthlyPrice,
            annualPrice,
            currency,
            billingCycle,
            pricingModel,
            nowUnspecified,
            nowUnspecified,
            publishedAt);
    }

    private async Task InsertAuditAsync(
        string actorId,
        string entityId,
        string action,
        object detailsObject,
        CancellationToken cancellationToken)
    {
        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var details = JsonSerializer.Serialize(detailsObject);

        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "nexa_app_manager"."catalog_audit_logs"
              ("id", "actorId", "tenantId", "action", "entityType", "entityId", "details", "createdAt")
            VALUES (@id, @actorId, NULL, @action, 'APPLICATION_PACKAGE', @entityId, CAST(@details AS jsonb), @createdAt)
            """;

        var idParam = command.CreateParameter();
        idParam.ParameterName = "id";
        idParam.Value = Guid.NewGuid();
        idParam.DbType = DbType.Guid;
        command.Parameters.Add(idParam);

        AddParameter(command, "actorId", actorId);
        AddParameter(command, "action", action);
        AddParameter(command, "entityId", entityId);
        AddParameter(command, "details", details);
        AddParameter(command, "createdAt", now);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddParameter(IDbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static ApplicationPackageDto ToDto(ApplicationPackage row) => new(
        row.Id,
        row.ApplicationId,
        row.PackageCode,
        row.PackageName,
        row.Description,
        row.ShortDescription,
        row.Tier,
        row.PublicationStatus,
        row.Status,
        row.DisplayOrder,
        row.IsHighlighted,
        row.MinimumUsers,
        row.MaximumUsers,
        row.TrialDays,
        row.MonthlyPrice,
        row.AnnualPrice,
        row.Currency,
        row.BillingCycle,
        row.PricingModel,
        row.CreatedAt,
        row.UpdatedAt,
        row.PublishedAt);
}
