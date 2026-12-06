using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class PublicCatalogRepository : IPublicCatalogRepository
{
    private readonly AppsDbContext db;

    public PublicCatalogRepository(AppsDbContext db)
    {
        this.db = db;
    }

    private static readonly string[] EligiblePublicAppStatuses = ["ACTIVE", "PUBLISHED"];
    private static readonly string[] IneligiblePackagePublicationStatuses = ["UNPUBLISHED", "ARCHIVED", "DISABLED", "RETIRED"];
    private static DateTime UtcNowUnspecified() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

    public async Task<PublicCatalogResult> GetCatalogAsync(PublicCatalogQuery query, CancellationToken cancellationToken)
    {
        var now = UtcNowUnspecified();
        var applications = await db.Applications
            .AsNoTracking()
            .Where(value =>
                EligiblePublicAppStatuses.Contains(value.Status) &&
                value.PublicationStatus == "PUBLISHED" &&
                value.IsPubliclyVisible)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(query.Category))
            applications = applications.Where(value => value.Category == query.Category).ToList();
        if (!string.IsNullOrWhiteSpace(query.ProductType))
            applications = applications.Where(value => value.Type == query.ProductType).ToList();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            applications = applications.Where(value =>
                (value.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) == true) ||
                (value.Code?.Contains(term, StringComparison.OrdinalIgnoreCase) == true) ||
                (value.ShortDescription?.Contains(term, StringComparison.OrdinalIgnoreCase) == true) ||
                (value.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)).ToList();
        }

        applications = (query.Sort ?? "name") switch
        {
            "newest" => applications.OrderByDescending(value => value.ReleaseDate).ThenBy(value => value.Name).ToList(),
            "name-desc" => applications.OrderByDescending(value => value.Name).ToList(),
            "category" => applications.OrderBy(value => value.Category).ThenBy(value => value.Name).ToList(),
            _ => applications.OrderBy(value => value.Name).ToList()
        };

        var total = applications.Count;
        var pageApplications = applications.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        var products = new List<PublicCatalogProduct>(pageApplications.Count);

        foreach (var application in pageApplications)
        {
            var publication = await db.PackagePublications.AsNoTracking()
                .Where(value => value.ApplicationId == application.Id && value.IsCurrent && value.Status == "PUBLISHED")
                .OrderByDescending(value => value.Version)
                .FirstOrDefaultAsync(cancellationToken);

            var release = await db.ApplicationReleases.AsNoTracking()
                .Where(value => value.ApplicationId == application.Id && value.Status == "RELEASED" && value.IsPublic)
                .OrderByDescending(value => value.ActualReleaseDate)
                .FirstOrDefaultAsync(cancellationToken);

            decimal? startingPrice = null;
            string? currency = null;
            bool hasPricing = publication is not null;
            if (publication is not null)
            {
                var snapshot = publication.SnapshotData;
                var packages = GetSnapshotPackages(snapshot);
                var priceable = packages
                    .Where(value => GetString(value, "pricingModel") is not "CUSTOM" and not "CUSTOM_QUOTE")
                    .Select(value => new
                    {
                        MonthlyPrice = GetNullableDecimal(value, "monthlyPrice") ?? GetNullableDecimal(value, "price"),
                        Currency = GetString(value, "currency")
                    })
                    .Where(value => value.MonthlyPrice.HasValue)
                    .ToList();

                currency = priceable.FirstOrDefault()?.Currency ?? "USD";
                startingPrice = priceable
                    .Where(value => (value.Currency ?? "USD") == currency)
                    .Select(value => value.MonthlyPrice!.Value)
                    .Where(value => value >= 0)
                    .OrderBy(value => value)
                    .Cast<decimal?>()
                    .FirstOrDefault();
            }
            else
            {
                var livePackages = await db.ApplicationPackages.AsNoTracking()
                    .Where(value =>
                        value.ApplicationId == application.Id &&
                        value.Status == "ACTIVE" &&
                        !IneligiblePackagePublicationStatuses.Contains(value.PublicationStatus) &&
                        (value.EffectiveFrom == null || value.EffectiveFrom <= now) &&
                        (value.EffectiveUntil == null || value.EffectiveUntil >= now))
                    .ToListAsync(cancellationToken);

                if (livePackages.Count > 0)
                {
                    hasPricing = true;
                    var priceable = livePackages
                        .Where(value => value.PricingModel is not "CUSTOM" and not "CUSTOM_QUOTE")
                        .Select(value => new
                        {
                            MonthlyPrice = value.MonthlyPrice ?? value.Price,
                            Currency = value.Currency
                        })
                        .Where(value => value.MonthlyPrice.HasValue)
                        .ToList();

                    currency = priceable.FirstOrDefault()?.Currency ?? "USD";
                    startingPrice = priceable
                        .Where(value => (value.Currency ?? "USD") == currency)
                        .Select(value => value.MonthlyPrice!.Value)
                        .Where(value => value >= 0)
                        .OrderBy(value => value)
                        .Cast<decimal?>()
                        .FirstOrDefault();
                }
            }

            products.Add(new PublicCatalogProduct(
                application.Id,
                application.Code,
                application.Name,
                application.Logo,
                application.ShortDescription ?? application.Description,
                application.Category,
                application.Type,
                release?.Version,
                release?.ActualReleaseDate,
                hasPricing,
                startingPrice,
                startingPrice.HasValue ? currency : null));
        }

        var allPublished = await db.Applications.AsNoTracking()
            .Where(value =>
                EligiblePublicAppStatuses.Contains(value.Status) &&
                value.PublicationStatus == "PUBLISHED" &&
                value.IsPubliclyVisible)
            .Select(value => new { value.Category, value.Type })
            .ToListAsync(cancellationToken);

        var categories = allPublished.Where(value => !string.IsNullOrWhiteSpace(value.Category))
            .Select(value => value.Category!).Distinct().OrderBy(value => value).ToArray();
        var productTypes = allPublished.Where(value => !string.IsNullOrWhiteSpace(value.Type))
            .Select(value => value.Type!).Distinct().OrderBy(value => value).ToArray();

        return new PublicCatalogResult(
            products,
            categories,
            productTypes,
            query.Page,
            query.PageSize,
            total,
            (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<PublicApplicationDetail?> GetApplicationAsync(string applicationId, CancellationToken cancellationToken)
    {
        var now = UtcNowUnspecified();
        var application = await db.Applications.AsNoTracking()
            .FirstOrDefaultAsync(value => value.Id == applicationId &&
                                          EligiblePublicAppStatuses.Contains(value.Status) &&
                                          value.PublicationStatus == "PUBLISHED" &&
                                          value.IsPubliclyVisible, cancellationToken);
        if (application is null)
            return null;

        var release = await db.ApplicationReleases.AsNoTracking()
            .Where(value => value.ApplicationId == application.Id && value.Status == "RELEASED" && value.IsPublic)
            .OrderByDescending(value => value.ActualReleaseDate)
            .FirstOrDefaultAsync(cancellationToken);

        var features = await db.ApplicationFeatures.AsNoTracking()
            .Where(value => value.ApplicationId == application.Id && value.IsActive && value.Status == "ACTIVE" && value.IsPubliclyVisible)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.FeatureName)
            .Select(value => (object)new
            {
                id = value.Id,
                parentFeatureId = value.ParentFeatureId,
                featureCode = value.FeatureCode,
                featureName = value.FeatureName,
                description = value.Description,
                category = value.Category,
                displayOrder = value.DisplayOrder,
                referencedApplication = (object?)null
            }).ToListAsync(cancellationToken);

        var services = await db.CatalogServices.AsNoTracking()
            .Where(value => value.ApplicationId == application.Id && value.Status == "ACTIVE" && value.IsPubliclyVisible)
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.ServiceName)
            .Select(value => (object)new
            {
                id = value.Id,
                serviceCode = value.ServiceCode,
                serviceName = value.ServiceName,
                description = value.Description,
                category = value.Category,
                pricingModel = value.PricingModel,
                basePrice = value.BasePrice,
                currency = value.Currency,
                billingUnit = value.BillingUnit
            }).ToListAsync(cancellationToken);

        var publication = await db.PackagePublications.AsNoTracking()
            .Where(value => value.ApplicationId == application.Id && value.IsCurrent && value.Status == "PUBLISHED")
            .OrderByDescending(value => value.Version)
            .FirstOrDefaultAsync(cancellationToken);

        var livePackagesExist = await db.ApplicationPackages.AsNoTracking()
            .AnyAsync(value =>
                value.ApplicationId == application.Id &&
                value.Status == "ACTIVE" &&
                !IneligiblePackagePublicationStatuses.Contains(value.PublicationStatus) &&
                (value.EffectiveFrom == null || value.EffectiveFrom <= now) &&
                (value.EffectiveUntil == null || value.EffectiveUntil >= now), cancellationToken);

        var bundledApplications = ExtractBundledApplications(publication?.SnapshotData);

        return new PublicApplicationDetail(
            application.Id,
            application.Code,
            application.Name,
            application.Logo,
            application.ShortDescription ?? application.Description,
            application.Overview,
            application.Category,
            application.Type,
            release?.Version,
            release?.ActualReleaseDate,
            release?.ReleaseNotes,
            application.Screenshots,
            application.DocumentationLinks,
            application.AllowSelfSubscribe,
            publication is not null || livePackagesExist,
            features,
            services,
            bundledApplications);
    }

    public async Task<PublicPricingResult?> GetPricingAsync(string applicationId, CancellationToken cancellationToken)
    {
        var now = UtcNowUnspecified();
        var application = await db.Applications.AsNoTracking()
            .FirstOrDefaultAsync(value =>
                value.Id == applicationId &&
                EligiblePublicAppStatuses.Contains(value.Status) &&
                value.PublicationStatus == "PUBLISHED" &&
                value.IsPubliclyVisible, cancellationToken);
        if (application is null)
            return null;

        var publication = await db.PackagePublications.AsNoTracking()
            .Where(value => value.ApplicationId == applicationId && value.IsCurrent && value.Status == "PUBLISHED")
            .OrderByDescending(value => value.Version)
            .FirstOrDefaultAsync(cancellationToken);

        var livePackages = await db.ApplicationPackages.AsNoTracking()
            .Where(value =>
                value.ApplicationId == applicationId &&
                value.Status == "ACTIVE" &&
                !IneligiblePackagePublicationStatuses.Contains(value.PublicationStatus) &&
                (value.EffectiveFrom == null || value.EffectiveFrom <= now) &&
                (value.EffectiveUntil == null || value.EffectiveUntil >= now))
            .OrderBy(value => value.DisplayOrder)
            .ThenBy(value => value.MonthlyPrice ?? value.Price)
            .ThenBy(value => value.PackageName)
            .ToListAsync(cancellationToken);

        if (publication is null && livePackages.Count == 0)
            return null;

        IReadOnlyCollection<JsonElement> snapshotPackages;
        IReadOnlyCollection<JsonElement> snapshotFeatures;
        if (publication is not null)
        {
            snapshotPackages = GetSnapshotPackages(publication.SnapshotData);
            snapshotFeatures = GetSnapshotFeatures(publication.SnapshotData);
        }
        else
        {
            snapshotPackages = Array.Empty<JsonElement>();
            snapshotFeatures = Array.Empty<JsonElement>();
        }

        IReadOnlyCollection<object> packageObjects;
        IReadOnlyCollection<object> featureObjects;

        if (snapshotPackages.Count > 0)
        {
            packageObjects = snapshotPackages.Cast<object>().ToArray();
            featureObjects = snapshotFeatures.Count > 0
                ? snapshotFeatures.Cast<object>().ToArray()
                : Array.Empty<object>();
        }
        else
        {
            var publicFeatures = await db.ApplicationFeatures.AsNoTracking()
                .Where(value =>
                    value.ApplicationId == applicationId &&
                    value.IsActive &&
                    value.Status == "ACTIVE" &&
                    value.IsPubliclyVisible)
                .OrderBy(value => value.DisplayOrder)
                .ThenBy(value => value.FeatureName)
                .ToListAsync(cancellationToken);

            var publicFeaturesById = publicFeatures.ToDictionary(f => f.Id, StringComparer.Ordinal);
            var livePackageIds = livePackages.Select(p => p.Id).ToArray();

            var entitlements = livePackageIds.Length == 0
                ? new List<PackageFeatureEntitlement>()
                : await db.PackageFeatureEntitlements.AsNoTracking()
                    .Where(ent => livePackageIds.Contains(ent.PackageId) && ent.Enabled)
                    .OrderBy(ent => ent.DisplayOrder)
                    .ToListAsync(cancellationToken);

            var entitlementsByPackage = entitlements
                .Where(ent => publicFeaturesById.ContainsKey(ent.FeatureId))
                .GroupBy(ent => ent.PackageId, StringComparer.Ordinal)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyCollection<object>)g.Select(ent =>
                    {
                        var feat = publicFeaturesById[ent.FeatureId];
                        return (object)new
                        {
                            featureId = feat.Id,
                            featureCode = feat.FeatureCode,
                            featureName = feat.FeatureName,
                            description = feat.Description,
                            category = feat.Category,
                            included = !string.Equals(ent.InclusionStatus, "EXCLUDED", StringComparison.OrdinalIgnoreCase),
                            inclusionStatus = ent.InclusionStatus,
                            limitValue = ent.LimitValue,
                            limitUnit = ent.LimitUnit,
                            displayValue = ent.DisplayValue,
                            notes = ent.Notes
                        };
                    }).ToArray(),
                    StringComparer.Ordinal);

            packageObjects = livePackages.Select(value => (object)new
            {
                id = value.Id,
                code = value.PackageCode,
                name = value.PackageName,
                tier = value.Tier,
                displayOrder = value.DisplayOrder,
                monthlyPrice = value.MonthlyPrice ?? value.Price,
                annualPrice = value.AnnualPrice,
                currency = value.Currency,
                pricingModel = value.PricingModel,
                billingCycle = value.BillingCycle,
                annualDiscountPercent = value.AnnualDiscountPercent,
                description = value.Description,
                shortDescription = value.ShortDescription,
                featuresCsv = value.FeaturesCsv,
                minimumUsers = value.MinimumUsers,
                maximumUsers = value.MaximumUsers,
                minimumSeats = value.MinimumSeats,
                setupFee = value.SetupFee,
                taxConfigReference = value.TaxConfigReference,
                isHighlighted = value.IsHighlighted,
                trialDays = value.TrialDays,
                entitlements = entitlementsByPackage.TryGetValue(value.Id, out var pkgEnts)
                    ? pkgEnts
                    : Array.Empty<object>()
            }).ToArray();

            featureObjects = publicFeatures.Select(value => (object)new
            {
                id = value.Id,
                code = value.FeatureCode,
                name = value.FeatureName,
                description = value.Description,
                category = value.Category
            }).ToArray();
        }

        return new PublicPricingResult(
            new { application.Id, application.Code, application.Name },
            publication is null ? null : new { publication.Version, publication.PublishedAt },
            new[] { "BASIC", "ADVANCED", "PREMIUM", "ENTERPRISE", "CUSTOM" },
            packageObjects,
            featureObjects);
    }

    public async Task<PublicPackageMatrixResult?> GetPackageMatrixAsync(string applicationId, CancellationToken cancellationToken)
    {
        var pricing = await GetPricingAsync(applicationId, cancellationToken);
        if (pricing is null)
            return null;

        var application = await db.Applications.AsNoTracking()
            .FirstOrDefaultAsync(value =>
                value.Id == applicationId &&
                EligiblePublicAppStatuses.Contains(value.Status) &&
                value.PublicationStatus == "PUBLISHED" &&
                value.IsPubliclyVisible, cancellationToken);
        if (application is null)
            return null;

        var publication = await db.PackagePublications.AsNoTracking()
            .Where(value => value.ApplicationId == applicationId && value.IsCurrent && value.Status == "PUBLISHED")
            .OrderByDescending(value => value.Version)
            .FirstOrDefaultAsync(cancellationToken);

        var snapshotPackages = publication is null ? Array.Empty<JsonElement>() : GetSnapshotPackages(publication.SnapshotData);
        var snapshotFeatures = publication is null ? Array.Empty<JsonElement>() : GetSnapshotFeatures(publication.SnapshotData);

        return new PublicPackageMatrixResult(
            application.Id,
            application.Name,
            publication?.Version ?? 1,
            publication?.PublishedAt ?? application.UpdatedAt,
            pricing.Tiers,
            snapshotPackages.Cast<object>().ToArray(),
            snapshotFeatures.Cast<object>().ToArray());
    }

    private static IReadOnlyCollection<JsonElement> GetSnapshotPackages(JsonElement snapshot)
    {
        if (snapshot.ValueKind == JsonValueKind.Object && snapshot.TryGetProperty("packages", out var packages) && packages.ValueKind == JsonValueKind.Array)
            return packages.EnumerateArray().ToArray();
        return Array.Empty<JsonElement>();
    }

    private static IReadOnlyCollection<JsonElement> GetSnapshotFeatures(JsonElement snapshot)
    {
        if (snapshot.ValueKind == JsonValueKind.Object && snapshot.TryGetProperty("features", out var features) && features.ValueKind == JsonValueKind.Array)
            return features.EnumerateArray().ToArray();
        return Array.Empty<JsonElement>();
    }

    private static string? GetString(JsonElement value, string property)
    {
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(property, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
    }

    private static decimal? GetNullableDecimal(JsonElement value, string property)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(property, out var element))
            return null;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var number))
            return number;
        if (element.ValueKind == JsonValueKind.String && decimal.TryParse(element.GetString(), out var parsed))
            return parsed;
        return null;
    }

    private static IReadOnlyCollection<object> ExtractBundledApplications(JsonElement? snapshot)
    {
        if (!snapshot.HasValue)
            return Array.Empty<object>();

        var applications = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var package in GetSnapshotPackages(snapshot.Value))
        {
            if (!package.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var item in items.EnumerateArray())
            {
                if (GetString(item, "itemType") != "APPLICATION" || !item.TryGetProperty("application", out var application) || application.ValueKind != JsonValueKind.Object)
                    continue;
                var id = GetString(application, "id");
                if (!string.IsNullOrWhiteSpace(id) && !applications.ContainsKey(id))
                    applications[id] = application;
            }
        }
        return applications.Values.ToArray();
    }

    public async Task<IReadOnlyCollection<HelpRegistryProjectDto>> GetHelpRegistryAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.Applications.AsNoTracking();
        if (includeArchived)
        {
            query = query.Where(item =>
                item.Status == "ACTIVE" || item.Status == "PUBLISHED" ||
                item.Status == "ARCHIVED" || item.Status == "RETIRED");
        }
        else
        {
            query = query.Where(item => item.Status == "ACTIVE" || item.Status == "PUBLISHED");
        }

        var rows = await query
            .OrderBy(item => item.Name)
            .Select(item => new HelpRegistryProjectDto(
                item.Code,
                item.Name,
                item.ShortDescription ?? item.Description,
                item.Status,
                item.Status == "ARCHIVED" || item.Status == "RETIRED",
                item.Logo,
                item.UpdatedAt))
            .ToListAsync(cancellationToken);

        return rows;
    }
}
