namespace NexaService.Application.Features.Apps;

public sealed record PublicCatalogQuery(
    string? Search,
    string? Category,
    string? ProductType,
    string? Sort,
    int Page,
    int PageSize);

public sealed record PublicCatalogProduct(
    string Id,
    string Code,
    string Name,
    string? Logo,
    string? Description,
    string? Category,
    string? ProductType,
    string? PublicVersion,
    DateTime? ReleaseDate,
    bool PricingPublished,
    decimal? StartingPrice,
    string? Currency);

public sealed record PublicCatalogResult(
    IReadOnlyCollection<PublicCatalogProduct> Products,
    IReadOnlyCollection<string> Categories,
    IReadOnlyCollection<string> ProductTypes,
    int Page,
    int PageSize,
    int Total,
    int TotalPages);

public sealed record PublicApplicationDetail(
    string Id,
    string Code,
    string Name,
    string? Logo,
    string? Description,
    string? Overview,
    string? Category,
    string? ProductType,
    string? CurrentVersion,
    DateTime? ReleaseDate,
    string? ReleaseNotes,
    object? Screenshots,
    object? DocumentationLinks,
    bool AllowSelfSubscribe,
    bool HasPublishedPricing,
    IReadOnlyCollection<object> Features,
    IReadOnlyCollection<object> Services,
    IReadOnlyCollection<object> BundledApplications);

public sealed record PublicPricingResult(
    object Application,
    object? Publication,
    IReadOnlyCollection<string> Tiers,
    IReadOnlyCollection<object> Packages,
    IReadOnlyCollection<object> Features);

public sealed record PublicPackageMatrixResult(
    string ApplicationId,
    string ApplicationName,
    int PublishedVersion,
    DateTime PublishedAt,
    IReadOnlyCollection<string> Tiers,
    IReadOnlyCollection<object> Columns,
    IReadOnlyCollection<object> Rows);

public sealed record HelpRegistryProjectDto(
    string ProjectCode,
    string Name,
    string? Description,
    string Status,
    bool IsArchived,
    string? IconUrl,
    DateTime UpdatedAt);

public interface IPublicCatalogRepository
{
    Task<PublicCatalogResult> GetCatalogAsync(PublicCatalogQuery query, CancellationToken cancellationToken);
    Task<PublicApplicationDetail?> GetApplicationAsync(string applicationId, CancellationToken cancellationToken);
    Task<PublicPricingResult?> GetPricingAsync(string applicationId, CancellationToken cancellationToken);
    Task<PublicPackageMatrixResult?> GetPackageMatrixAsync(string applicationId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<HelpRegistryProjectDto>> GetHelpRegistryAsync(bool includeArchived, CancellationToken cancellationToken);
}

public sealed class PublicCatalogCommand
{
    private readonly IPublicCatalogRepository repository;

    public PublicCatalogCommand(IPublicCatalogRepository repository)
    {
        this.repository = repository;
    }

    public Task<PublicCatalogResult> GetCatalogAsync(PublicCatalogQuery query, CancellationToken cancellationToken)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize < 1 ? 9 : Math.Min(24, query.PageSize);
        return repository.GetCatalogAsync(query with { Page = page, PageSize = pageSize }, cancellationToken);
    }

    public Task<PublicApplicationDetail?> GetApplicationAsync(string applicationId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(applicationId)
            ? Task.FromResult<PublicApplicationDetail?>(null)
            : repository.GetApplicationAsync(applicationId, cancellationToken);

    public Task<PublicPricingResult?> GetPricingAsync(string applicationId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(applicationId)
            ? Task.FromResult<PublicPricingResult?>(null)
            : repository.GetPricingAsync(applicationId, cancellationToken);

    public Task<PublicPackageMatrixResult?> GetPackageMatrixAsync(string applicationId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(applicationId)
            ? Task.FromResult<PublicPackageMatrixResult?>(null)
            : repository.GetPackageMatrixAsync(applicationId, cancellationToken);

    public Task<IReadOnlyCollection<HelpRegistryProjectDto>> GetHelpRegistryAsync(bool includeArchived, CancellationToken cancellationToken)
        => repository.GetHelpRegistryAsync(includeArchived, cancellationToken);
}
