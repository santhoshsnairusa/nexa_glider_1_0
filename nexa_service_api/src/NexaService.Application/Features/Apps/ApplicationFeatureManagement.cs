namespace NexaService.Application.Features.Apps;

public sealed record FeatureCategoryRequest(string CategoryCode, string CategoryName, string? Description, int DisplayOrder);

public sealed record FeatureCategoryDto(string Id, string ApplicationId, string CategoryCode, string CategoryName, string? Description, int DisplayOrder, DateTime CreatedAt, DateTime UpdatedAt);

public sealed record CreateApplicationFeatureRequest(
    string? FeatureCode,
    string FeatureName,
    string? Description,
    string? Category,
    string? CategoryId,
    string? FeatureType,
    string? ParentFeatureId,
    int? DisplayOrder,
    string? Icon,
    string? Status,
    bool? IsPubliclyVisible,
    bool? IsAvailableForSubscription,
    bool? IsIndependentlySellable,
    bool? IsOptionalAddon,
    string? DefaultUnit,
    bool? IsActive);

public sealed record FeatureSuggestionDto(
    string FeatureName,
    string? Description,
    string FeatureType,
    string Category,
    string? DefaultUnit);

public static class FeatureCodeGenerator
{
    private static readonly Dictionary<string, string> TypePrefixes = new(StringComparer.Ordinal)
    {
        ["BOOLEAN"] = "BOOL",
        ["NUMERIC_LIMIT"] = "NUM",
        ["STORAGE_LIMIT"] = "STOR",
        ["USER_LIMIT"] = "USER",
        ["USAGE_LIMIT"] = "USAG",
        ["TEXT_VALUE"] = "TEXT",
        ["UNLIMITED"] = "UNLM",
        ["FEATURE"] = "FEAT",
        ["MODULE"] = "MOD",
        ["SUB_FEATURE"] = "SUBF",
        ["SERVICE"] = "SERV",
        ["APPLICATION"] = "APP",
        ["CATEGORY"] = "CAT"
    };

    public static string GetPrefix(string? featureType)
    {
        var normalized = (featureType ?? "BOOLEAN").Trim().ToUpperInvariant();
        if (TypePrefixes.TryGetValue(normalized, out var prefix))
            return prefix;

        var letters = new string(normalized.Where(char.IsLetter).ToArray());
        if (letters.Length >= 4)
            return letters[..4];
        if (letters.Length >= 3)
            return letters;
        return "FEAT";
    }

    public static string GenerateNextCode(string? featureType, IEnumerable<string> existingCodes)
    {
        var prefix = GetPrefix(featureType);
        var prefixWithDash = prefix + "-";
        var maxNumber = 0;

        foreach (var existing in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(existing))
                continue;

            var candidate = existing.Trim().ToUpperInvariant();
            if (!candidate.StartsWith(prefixWithDash, StringComparison.Ordinal))
                continue;

            var suffix = candidate[prefixWithDash.Length..];
            if (int.TryParse(suffix, out var number) && number > maxNumber)
                maxNumber = number;
        }

        return $"{prefix}-{(maxNumber + 1):D4}";
    }
}

public sealed class UpdateApplicationFeatureRequest
{
    public string? FeatureName { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }

    private string? categoryId;
    public string? CategoryId
    {
        get => categoryId;
        set { categoryId = value; CategoryIdSpecified = true; }
    }
    public bool CategoryIdSpecified { get; private set; }

    private string? parentFeatureId;
    public string? ParentFeatureId
    {
        get => parentFeatureId;
        set { parentFeatureId = value; ParentFeatureIdSpecified = true; }
    }
    public bool ParentFeatureIdSpecified { get; private set; }

    public string? FeatureType { get; set; }
    public int? DisplayOrder { get; set; }
    public string? Icon { get; set; }
    public string? Status { get; set; }
    public bool? IsPubliclyVisible { get; set; }
    public bool? IsAvailableForSubscription { get; set; }
    public bool? IsIndependentlySellable { get; set; }
    public bool? IsOptionalAddon { get; set; }
    public string? DefaultUnit { get; set; }
    public bool? IsActive { get; set; }
}

public sealed record ApplicationFeatureDto(
    string Id,
    string ApplicationId,
    string FeatureCode,
    string FeatureName,
    string? Description,
    string Category,
    string? CategoryId,
    string FeatureType,
    int DisplayOrder,
    string? Icon,
    bool IsPubliclyVisible,
    bool IsAvailableForSubscription,
    bool IsIndependentlySellable,
    bool IsOptionalAddon,
    string? DefaultUnit,
    bool IsActive,
    string? ParentFeatureId,
    string? ReferencedApplicationId,
    string SaleMode,
    string Status,
    string CreatedBy,
    string UpdatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record FeatureOperationResult(ApplicationFeatureDto? Feature, FeatureCategoryDto? Category, string? ErrorCode);

public interface IApplicationFeatureRepository
{
    Task<IReadOnlyCollection<ApplicationFeatureDto>> ListFeaturesAsync(string applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<FeatureCategoryDto>> ListCategoriesAsync(string applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<FeatureSuggestionDto>> ListSuggestionsByTypeAsync(string featureType, CancellationToken cancellationToken);
    Task<ApplicationFeatureDto?> GetFeatureAsync(string applicationId, string featureId, CancellationToken cancellationToken);
    Task<FeatureOperationResult> CreateCategoryAsync(string applicationId, FeatureCategoryRequest request, string actorId, CancellationToken cancellationToken);
    Task<FeatureOperationResult> CreateFeatureAsync(string applicationId, CreateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken);
    Task<FeatureOperationResult> UpdateFeatureAsync(string applicationId, string featureId, UpdateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken);
    Task<FeatureOperationResult> RetireFeatureAsync(string applicationId, string featureId, string actorId, CancellationToken cancellationToken);
}

public sealed class ApplicationFeatureCommand
{
    private readonly IApplicationFeatureRepository repository;

    private static readonly HashSet<string> FeatureTypes = new(StringComparer.Ordinal)
    {
        "MODULE", "FEATURE", "SUB_FEATURE", "SERVICE", "USAGE_LIMIT", "APPLICATION",
        "BOOLEAN", "NUMERIC_LIMIT", "STORAGE_LIMIT", "USER_LIMIT", "TEXT_VALUE", "UNLIMITED",
        "CATEGORY"
    };

    private static readonly HashSet<string> FeatureStatuses = new(StringComparer.Ordinal)
    {
        "DRAFT", "ACTIVE", "INACTIVE", "DEPRECATED", "RETIRED"
    };

    public ApplicationFeatureCommand(IApplicationFeatureRepository repository)
    {
        this.repository = repository;
    }

    public Task<IReadOnlyCollection<ApplicationFeatureDto>> ListFeaturesAsync(string applicationId, CancellationToken cancellationToken)
        => repository.ListFeaturesAsync(applicationId, cancellationToken);

    public Task<IReadOnlyCollection<FeatureCategoryDto>> ListCategoriesAsync(string applicationId, CancellationToken cancellationToken)
        => repository.ListCategoriesAsync(applicationId, cancellationToken);

    public Task<IReadOnlyCollection<FeatureSuggestionDto>> ListSuggestionsByTypeAsync(string? featureType, CancellationToken cancellationToken)
    {
        var normalized = (featureType ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !FeatureTypes.Contains(normalized))
            return Task.FromResult<IReadOnlyCollection<FeatureSuggestionDto>>(Array.Empty<FeatureSuggestionDto>());

        return repository.ListSuggestionsByTypeAsync(normalized, cancellationToken);
    }

    public Task<ApplicationFeatureDto?> GetFeatureAsync(string applicationId, string featureId, CancellationToken cancellationToken)
        => repository.GetFeatureAsync(applicationId, featureId, cancellationToken);

    public Task<FeatureOperationResult> CreateCategoryAsync(string applicationId, FeatureCategoryRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "APPLICATION_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(request.CategoryCode) || request.CategoryCode.Trim().Length > 60)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_CATEGORY_CODE"));
        if (string.IsNullOrWhiteSpace(request.CategoryName) || request.CategoryName.Trim().Length > 120)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_CATEGORY_NAME"));
        if (request.DisplayOrder < 0)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_DISPLAY_ORDER"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "ACTOR_REQUIRED"));

        return repository.CreateCategoryAsync(applicationId, request, actorId, cancellationToken);
    }

    public Task<FeatureOperationResult> CreateFeatureAsync(string applicationId, CreateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "APPLICATION_NOT_FOUND"));
        if (request.FeatureCode is not null && (string.IsNullOrWhiteSpace(request.FeatureCode) || request.FeatureCode.Trim().Length > 100))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_FEATURE_CODE"));
        if (string.IsNullOrWhiteSpace(request.FeatureName) || request.FeatureName.Trim().Length > 200)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_FEATURE_NAME"));
        if (request.DisplayOrder.HasValue && request.DisplayOrder.Value < 0)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_DISPLAY_ORDER"));

        var featureType = (request.FeatureType ?? "BOOLEAN").Trim().ToUpperInvariant();
        if (!FeatureTypes.Contains(featureType))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_FEATURE_TYPE"));

        var status = (request.Status ?? "ACTIVE").Trim().ToUpperInvariant();
        if (!FeatureStatuses.Contains(status))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_STATUS"));

        return repository.CreateFeatureAsync(applicationId,
            request with { FeatureType = featureType, Status = status }, actorId, cancellationToken);
    }

    public Task<FeatureOperationResult> UpdateFeatureAsync(string applicationId, string featureId, UpdateApplicationFeatureRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(featureId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "FEATURE_NOT_FOUND"));
        if (!string.IsNullOrWhiteSpace(request.FeatureName) && request.FeatureName.Trim().Length > 200)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_FEATURE_NAME"));
        if (request.DisplayOrder.HasValue && request.DisplayOrder.Value < 0)
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_DISPLAY_ORDER"));
        if (!string.IsNullOrWhiteSpace(request.FeatureType) &&
            !FeatureTypes.Contains(request.FeatureType.Trim().ToUpperInvariant()))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_FEATURE_TYPE"));
        if (!string.IsNullOrWhiteSpace(request.Status) &&
            !FeatureStatuses.Contains(request.Status.Trim().ToUpperInvariant()))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "INVALID_STATUS"));

        return repository.UpdateFeatureAsync(applicationId, featureId, request, actorId, cancellationToken);
    }

    public Task<FeatureOperationResult> RetireFeatureAsync(string applicationId, string featureId, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrWhiteSpace(featureId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "FEATURE_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult<FeatureOperationResult>(new(null, null, "ACTOR_REQUIRED"));

        return repository.RetireFeatureAsync(applicationId, featureId, actorId, cancellationToken);
    }
}
