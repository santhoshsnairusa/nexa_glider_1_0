namespace NexaService.Application.Features.Apps;

public sealed record UpdateServiceFulfillmentRequest(string Status, string? Notes);

public sealed record CatalogServiceRequest(
    string? ApplicationId,
    string ServiceCode,
    string ServiceName,
    string? Description,
    string? Category,
    string? DeliveryMode,
    string? PricingModel,
    decimal BasePrice,
    string? Currency,
    string? BillingUnit,
    string? EstimatedDuration,
    string? Availability,
    string? Status,
    bool? IsPubliclyVisible,
    int? DisplayOrder);

public sealed record CatalogServiceDto(
    Guid Id,
    string? ApplicationId,
    string ServiceCode,
    string ServiceName,
    string? Description,
    string Category,
    string DeliveryMode,
    string PricingModel,
    decimal BasePrice,
    string Currency,
    string BillingUnit,
    string? EstimatedDuration,
    string Availability,
    string Status,
    bool IsPubliclyVisible,
    int DisplayOrder,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record PackageBundleRequest(
    string PackageId,
    string ItemType,
    string? FeatureId,
    string? BundledApplicationId,
    Guid? ServiceId,
    Guid? ParentItemId,
    string? InclusionMode,
    bool IsOptional,
    decimal? MonthlyPriceOverride,
    decimal? AnnualPriceOverride,
    decimal? OneTimePriceOverride,
    decimal? LimitValue,
    string? LimitUnit,
    string? DisplayValue,
    int? UserLimit,
    int? DisplayOrder);

public sealed record PackageBundleDto(
    Guid Id,
    string PackageId,
    string ItemType,
    string? FeatureId,
    string? BundledApplicationId,
    Guid? ServiceId,
    Guid? ParentItemId,
    string? InclusionMode,
    bool IsOptional,
    decimal? MonthlyPriceOverride,
    decimal? AnnualPriceOverride,
    decimal? OneTimePriceOverride,
    decimal? LimitValue,
    string? LimitUnit,
    string? DisplayValue,
    int? UserLimit,
    int DisplayOrder,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateServiceOrderRequest(
    string? SubscriptionId,
    string TenantId,
    Guid ServiceId,
    string OrderedByUserId,
    int Quantity,
    decimal? UnitPrice,
    string? Currency,
    string? Status);

public sealed record ServiceOrderDto(
    Guid Id,
    string? SubscriptionId,
    string TenantId,
    Guid ServiceId,
    string OrderedByUserId,
    string ServiceName,
    string PricingModel,
    bool IsIncluded,
    int Quantity,
    decimal UnitPrice,
    decimal TotalPrice,
    string Currency,
    string Status,
    string FulfillmentStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record ServiceFulfillmentDto(
    Guid Id,
    Guid ServiceOrderId,
    string Status,
    string? Notes,
    string UpdatedBy,
    DateTime CreatedAt);

public sealed record SubscriptionItemDto(
    Guid Id,
    string SubscriptionId,
    string ItemType,
    string ReferenceId,
    string? PackageItemId,
    string ItemName,
    string Source,
    bool IsOptional,
    int Quantity,
    decimal UnitPrice,
    decimal RecurringTotal,
    decimal OneTimeTotal,
    string BillingCycle,
    string Status,
    object? Snapshot,
    DateTime CreatedAt);

public sealed record ServiceOperationResult(CatalogServiceDto? Service, PackageBundleDto? Bundle, string? ErrorCode);
public sealed record ServiceOrderOperationResult(ServiceOrderDto? Order, ServiceFulfillmentDto? Fulfillment, string? ErrorCode);

public interface IApplicationServiceRepository
{
    Task<IReadOnlyCollection<CatalogServiceDto>> ListServicesAsync(string? applicationId, CancellationToken cancellationToken);
    Task<ServiceOperationResult> CreateServiceAsync(CatalogServiceRequest request, CancellationToken cancellationToken);
    Task<ServiceOperationResult> CreateBundleAsync(PackageBundleRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<PackageBundleDto>> ListBundlesAsync(string packageId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ServiceOrderDto>> ListOrdersAsync(string? tenantId, string? subscriptionId, CancellationToken cancellationToken);
    Task<ServiceOrderOperationResult> CreateOrderAsync(CreateServiceOrderRequest request, string actorId, CancellationToken cancellationToken);
    Task<ServiceOrderOperationResult> AddFulfillmentAsync(Guid orderId, string status, string? notes, string actorId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<SubscriptionItemDto>> ListSubscriptionItemsAsync(string subscriptionId, CancellationToken cancellationToken);
}

public sealed class ApplicationServiceCommand
{
    private readonly IApplicationServiceRepository repository;

    private static readonly HashSet<string> BundleTypes = new(StringComparer.Ordinal) { "FEATURE", "APPLICATION", "SERVICE" };
    private static readonly HashSet<string> OrderStatuses = new(StringComparer.Ordinal) { "PENDING", "QUOTE_REQUESTED", "CONFIRMED", "CANCELLED" };

    public ApplicationServiceCommand(IApplicationServiceRepository repository)
    {
        this.repository = repository;
    }

    public Task<IReadOnlyCollection<CatalogServiceDto>> ListServicesAsync(string? applicationId, CancellationToken cancellationToken)
        => repository.ListServicesAsync(applicationId, cancellationToken);

    public Task<ServiceOperationResult> CreateServiceAsync(CatalogServiceRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ServiceCode) || request.ServiceCode.Trim().Length > 100)
            return Task.FromResult(new ServiceOperationResult(null, null, "INVALID_SERVICE_CODE"));
        if (string.IsNullOrWhiteSpace(request.ServiceName) || request.ServiceName.Trim().Length > 200)
            return Task.FromResult(new ServiceOperationResult(null, null, "INVALID_SERVICE_NAME"));
        if (request.BasePrice < 0)
            return Task.FromResult(new ServiceOperationResult(null, null, "INVALID_BASE_PRICE"));
        if (request.ApplicationId is not null && !Guid.TryParse(request.ApplicationId, out _))
            return Task.FromResult(new ServiceOperationResult(null, null, "INVALID_APPLICATION_ID"));

        return repository.CreateServiceAsync(request, cancellationToken);
    }

    public Task<ServiceOperationResult> CreateBundleAsync(PackageBundleRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PackageId))
            return Task.FromResult(new ServiceOperationResult(null, null, "PACKAGE_REQUIRED"));
        if (!BundleTypes.Contains(request.ItemType.Trim().ToUpperInvariant()))
            return Task.FromResult(new ServiceOperationResult(null, null, "INVALID_ITEM_TYPE"));
        if (request.ItemType.Trim().Equals("SERVICE", StringComparison.OrdinalIgnoreCase) && !request.ServiceId.HasValue)
            return Task.FromResult(new ServiceOperationResult(null, null, "SERVICE_REQUIRED"));

        return repository.CreateBundleAsync(request with { ItemType = request.ItemType.Trim().ToUpperInvariant() }, cancellationToken);
    }

    public Task<IReadOnlyCollection<PackageBundleDto>> ListBundlesAsync(string packageId, CancellationToken cancellationToken)
        => repository.ListBundlesAsync(packageId, cancellationToken);

    public Task<IReadOnlyCollection<ServiceOrderDto>> ListOrdersAsync(string? tenantId, string? subscriptionId, CancellationToken cancellationToken)
        => repository.ListOrdersAsync(tenantId, subscriptionId, cancellationToken);

    public Task<ServiceOrderOperationResult> CreateOrderAsync(CreateServiceOrderRequest request, string actorId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TenantId) || !Guid.TryParse(request.TenantId, out _))
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "INVALID_TENANT_ID"));
        if (request.Quantity < 1)
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "INVALID_QUANTITY"));
        if (request.UnitPrice.HasValue && request.UnitPrice.Value < 0)
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "INVALID_UNIT_PRICE"));
        if (!string.IsNullOrWhiteSpace(request.Status) && !OrderStatuses.Contains(request.Status.Trim().ToUpperInvariant()))
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "INVALID_STATUS"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "ACTOR_REQUIRED"));

        return repository.CreateOrderAsync(request, actorId, cancellationToken);
    }

    public Task<ServiceOrderOperationResult> AddFulfillmentAsync(Guid orderId, string status, string? notes, string actorId, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "ORDER_NOT_FOUND"));
        if (string.IsNullOrWhiteSpace(status))
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "INVALID_FULFILLMENT_STATUS"));
        if (string.IsNullOrWhiteSpace(actorId))
            return Task.FromResult(new ServiceOrderOperationResult(null, null, "ACTOR_REQUIRED"));

        return repository.AddFulfillmentAsync(orderId, status.Trim().ToUpperInvariant(), notes, actorId, cancellationToken);
    }

    public Task<IReadOnlyCollection<SubscriptionItemDto>> ListSubscriptionItemsAsync(string subscriptionId, CancellationToken cancellationToken)
        => repository.ListSubscriptionItemsAsync(subscriptionId, cancellationToken);
}
