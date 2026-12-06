using NexaService.Application.Features.Auth.Commands;

namespace NexaService.Application.Features.Apps;

public sealed record CreateApplicationPackageRequest(
    string ApplicationId,
    string? PackageCode,
    string PackageName,
    string? Tier,
    string? Description,
    string? ShortDescription,
    int? DisplayOrder,
    bool? IsHighlighted,
    int? MinimumUsers,
    int? MaximumUsers,
    int? TrialDays,
    string? Status,
    string? PublicationStatus,
    decimal? MonthlyPrice,
    decimal? AnnualPrice,
    string? Currency,
    string? BillingCycle,
    string? PricingModel);

public sealed record UpdateApplicationPackageRequest(
    string? PackageCode,
    string? PackageName,
    string? Tier,
    string? Description,
    string? ShortDescription,
    int? DisplayOrder,
    bool? IsHighlighted,
    int? MinimumUsers,
    int? MaximumUsers,
    int? TrialDays,
    string? Status,
    string? PublicationStatus,
    decimal? MonthlyPrice,
    decimal? AnnualPrice,
    string? Currency,
    string? BillingCycle,
    string? PricingModel);

public sealed record ApplicationPackageDto(
    string Id,
    string ApplicationId,
    string PackageCode,
    string PackageName,
    string? Description,
    string? ShortDescription,
    string Tier,
    string PublicationStatus,
    string Status,
    int DisplayOrder,
    bool IsHighlighted,
    int MinimumUsers,
    int MaximumUsers,
    int TrialDays,
    decimal? MonthlyPrice,
    decimal? AnnualPrice,
    string? Currency,
    string BillingCycle,
    string PricingModel,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? PublishedAt);

public sealed record PublishPackagesRequest(string? ChangeNote);

public sealed record PublishPackagesResult(
    string? PublicationId,
    int Version,
    DateTime? PublishedAt,
    string? ErrorCode,
    string? ErrorMessage = null);

public sealed record ApplicationPackageMutationResult(
    ApplicationPackageDto? Package,
    string? ErrorCode,
    string? ErrorMessage = null);

public interface IApplicationPackageRepository
{
    Task<IReadOnlyCollection<ApplicationPackageDto>> ListByApplicationAsync(string applicationId, CancellationToken cancellationToken);
    Task<ApplicationPackageDto?> GetByIdAsync(string packageId, CancellationToken cancellationToken);
    Task<ApplicationPackageMutationResult> CreateAsync(CreateApplicationPackageRequest request, string packageTypeCode, string actorId, CancellationToken cancellationToken);
    Task<ApplicationPackageMutationResult> UpdateAsync(string packageId, UpdateApplicationPackageRequest request, string actorId, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(string packageId, string actorId, CancellationToken cancellationToken);
    Task<PublishPackagesResult> PublishSnapshotAsync(string applicationId, string? changeNote, string actorId, CancellationToken cancellationToken);
}

public sealed class ApplicationPackageCommand
{
    private readonly IApplicationPackageRepository repository;
    private readonly LookupQuery lookups;

    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
    {
        "DRAFT", "ACTIVE", "INACTIVE", "ARCHIVED"
    };

    private static readonly HashSet<string> AllowedPublicationStatuses = new(StringComparer.Ordinal)
    {
        "DRAFT", "IN_REVIEW", "PUBLISHED", "UNPUBLISHED", "ARCHIVED"
    };

    private static readonly HashSet<string> AllowedBillingCycles = new(StringComparer.Ordinal)
    {
        "MONTHLY", "ANNUAL", "YEARLY", "QUARTERLY", "ONE_TIME", "CUSTOM"
    };

    private static readonly HashSet<string> AllowedPricingModels = new(StringComparer.Ordinal)
    {
        "FLAT_RATE", "PER_USER", "TIERED", "USAGE_BASED", "CUSTOM", "CUSTOM_QUOTE", "FREE"
    };

    public ApplicationPackageCommand(IApplicationPackageRepository repository, LookupQuery lookups)
    {
        this.repository = repository;
        this.lookups = lookups;
    }

    public Task<IReadOnlyCollection<ApplicationPackageDto>> ListByApplicationAsync(string applicationId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(applicationId)
            ? Task.FromResult<IReadOnlyCollection<ApplicationPackageDto>>(Array.Empty<ApplicationPackageDto>())
            : repository.ListByApplicationAsync(applicationId.Trim(), cancellationToken);

    public Task<ApplicationPackageDto?> GetByIdAsync(string packageId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(packageId)
            ? Task.FromResult<ApplicationPackageDto?>(null)
            : repository.GetByIdAsync(packageId.Trim(), cancellationToken);

    public async Task<ApplicationPackageMutationResult> CreateAsync(
        CreateApplicationPackageRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (string.IsNullOrWhiteSpace(request.ApplicationId))
            return new(null, "INVALID_APPLICATION_ID", "Application ID is required.");
        if (string.IsNullOrWhiteSpace(request.PackageName) || request.PackageName.Trim().Length > 200)
            return new(null, "INVALID_PACKAGE_NAME", "Package name must be between 1 and 200 characters.");

        var status = string.IsNullOrWhiteSpace(request.Status) ? "ACTIVE" : request.Status.Trim().ToUpperInvariant();
        if (!AllowedStatuses.Contains(status))
            return new(null, "INVALID_STATUS", "Package status is invalid.");

        var publicationStatus = string.IsNullOrWhiteSpace(request.PublicationStatus)
            ? "DRAFT"
            : request.PublicationStatus.Trim().ToUpperInvariant();
        if (!AllowedPublicationStatuses.Contains(publicationStatus))
            return new(null, "INVALID_PUBLICATION_STATUS", "Package publication status is invalid.");

        var billingCycle = string.IsNullOrWhiteSpace(request.BillingCycle)
            ? "MONTHLY"
            : request.BillingCycle.Trim().ToUpperInvariant();
        if (!AllowedBillingCycles.Contains(billingCycle))
            return new(null, "INVALID_BILLING_CYCLE", "Billing cycle is invalid.");

        var pricingModel = string.IsNullOrWhiteSpace(request.PricingModel)
            ? "FLAT_RATE"
            : request.PricingModel.Trim().ToUpperInvariant();
        if (!AllowedPricingModels.Contains(pricingModel))
            return new(null, "INVALID_PRICING_MODEL", "Pricing model is invalid.");

        if ((request.DisplayOrder ?? 1) < 0 || (request.MinimumUsers ?? 1) < 0 || (request.MaximumUsers ?? 0) < 0 || (request.TrialDays ?? 0) < 0)
            return new(null, "INVALID_PACKAGE_LIMITS", "Package display order, user limits, and trial days must be non-negative.");
        if ((request.MonthlyPrice ?? 0m) < 0m || (request.AnnualPrice ?? 0m) < 0m)
            return new(null, "INVALID_PRICE", "Package prices must be non-negative.");

        var requestedTier = string.IsNullOrWhiteSpace(request.Tier) ? "CUSTOM" : request.Tier.Trim().ToUpperInvariant();
        var resolvedLookup = await ResolveActivePackageTypeAsync(requestedTier, cancellationToken);
        if (resolvedLookup is null)
            return new(null, "INVALID_PACKAGE_TYPE", $"Package type '{requestedTier}' is not an active lookup value.");

        var packageTypeCode = PackageCodeGenerator.ResolvePackageTypeCode(resolvedLookup.Value.Code);
        if (string.IsNullOrWhiteSpace(packageTypeCode))
            return new(null, "INVALID_PACKAGE_TYPE", "Package type lookup code is invalid.");

        var normalizedRequest = request with
        {
            ApplicationId = request.ApplicationId.Trim(),
            PackageCode = null,
            PackageName = request.PackageName.Trim(),
            Tier = resolvedLookup.Value.Code,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            ShortDescription = string.IsNullOrWhiteSpace(request.ShortDescription) ? null : request.ShortDescription.Trim(),
            Status = status,
            PublicationStatus = publicationStatus,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency.Trim().ToUpperInvariant(),
            BillingCycle = billingCycle,
            PricingModel = pricingModel
        };

        return await repository.CreateAsync(normalizedRequest, packageTypeCode, actorId, cancellationToken);
    }

    public async Task<ApplicationPackageMutationResult> UpdateAsync(
        string packageId,
        UpdateApplicationPackageRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return new(null, "UNAUTHORIZED", "Authentication required.");
        if (string.IsNullOrWhiteSpace(packageId))
            return new(null, "PACKAGE_NOT_FOUND", "Package not found.");

        if (request.PackageName is not null && (string.IsNullOrWhiteSpace(request.PackageName) || request.PackageName.Trim().Length > 200))
            return new(null, "INVALID_PACKAGE_NAME", "Package name must be between 1 and 200 characters.");

        string? normalizedStatus = null;
        if (request.Status is not null)
        {
            normalizedStatus = request.Status.Trim().ToUpperInvariant();
            if (!AllowedStatuses.Contains(normalizedStatus))
                return new(null, "INVALID_STATUS", "Package status is invalid.");
        }

        string? normalizedPublicationStatus = null;
        if (request.PublicationStatus is not null)
        {
            normalizedPublicationStatus = request.PublicationStatus.Trim().ToUpperInvariant();
            if (!AllowedPublicationStatuses.Contains(normalizedPublicationStatus))
                return new(null, "INVALID_PUBLICATION_STATUS", "Package publication status is invalid.");
        }

        string? normalizedBillingCycle = null;
        if (request.BillingCycle is not null)
        {
            normalizedBillingCycle = request.BillingCycle.Trim().ToUpperInvariant();
            if (!AllowedBillingCycles.Contains(normalizedBillingCycle))
                return new(null, "INVALID_BILLING_CYCLE", "Billing cycle is invalid.");
        }

        string? normalizedPricingModel = null;
        if (request.PricingModel is not null)
        {
            normalizedPricingModel = request.PricingModel.Trim().ToUpperInvariant();
            if (!AllowedPricingModels.Contains(normalizedPricingModel))
                return new(null, "INVALID_PRICING_MODEL", "Pricing model is invalid.");
        }

        if ((request.DisplayOrder ?? 0) < 0 || (request.MinimumUsers ?? 0) < 0 || (request.MaximumUsers ?? 0) < 0 || (request.TrialDays ?? 0) < 0)
            return new(null, "INVALID_PACKAGE_LIMITS", "Package display order, user limits, and trial days must be non-negative.");
        if ((request.MonthlyPrice ?? 0m) < 0m || (request.AnnualPrice ?? 0m) < 0m)
            return new(null, "INVALID_PRICE", "Package prices must be non-negative.");

        string? normalizedTier = null;
        if (!string.IsNullOrWhiteSpace(request.Tier))
        {
            var resolvedLookup = await ResolveActivePackageTypeAsync(request.Tier.Trim().ToUpperInvariant(), cancellationToken);
            if (resolvedLookup is null)
                return new(null, "INVALID_PACKAGE_TYPE", $"Package type '{request.Tier.Trim()}' is not an active lookup value.");
            normalizedTier = resolvedLookup.Value.Code;
        }

        var normalizedRequest = request with
        {
            PackageName = request.PackageName?.Trim(),
            Tier = normalizedTier,
            Status = normalizedStatus,
            PublicationStatus = normalizedPublicationStatus,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? null : request.Currency.Trim().ToUpperInvariant(),
            BillingCycle = normalizedBillingCycle,
            PricingModel = normalizedPricingModel
        };

        return await repository.UpdateAsync(packageId.Trim(), normalizedRequest, actorId, cancellationToken);
    }

    public Task<bool> DeleteAsync(string packageId, string actorId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(packageId) || string.IsNullOrWhiteSpace(actorId)
            ? Task.FromResult(false)
            : repository.DeleteAsync(packageId.Trim(), actorId, cancellationToken);

    public Task<PublishPackagesResult> PublishSnapshotAsync(string applicationId, string? changeNote, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new PublishPackagesResult(null, 0, null, "UNAUTHORIZED", "Authentication required."));
        if (string.IsNullOrWhiteSpace(applicationId))
            return Task.FromResult(new PublishPackagesResult(null, 0, null, "INVALID_APPLICATION_ID", "Application ID is required."));

        return repository.PublishSnapshotAsync(applicationId.Trim(), changeNote, actorId, cancellationToken);
    }

    private async Task<(string Code, string DisplayName)?> ResolveActivePackageTypeAsync(string requestedCode, CancellationToken cancellationToken)
    {
        var category = await lookups.GetActiveCategoryAsync(PackageCodeGenerator.PackageTypeLookupCategory, cancellationToken);
        if (category is null)
            return null;

        var matched = category.Values.FirstOrDefault(value =>
            value.IsActive &&
            (string.Equals(value.Code, requestedCode, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(PackageCodeGenerator.ResolvePackageTypeCode(value.Code), requestedCode, StringComparison.OrdinalIgnoreCase)));

        return matched is null ? null : (matched.Code, matched.DisplayName);
    }
}
