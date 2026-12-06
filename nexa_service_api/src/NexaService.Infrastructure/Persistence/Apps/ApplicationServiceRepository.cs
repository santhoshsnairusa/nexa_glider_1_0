using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaService.Application.Features.Apps;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class ApplicationServiceRepository : IApplicationServiceRepository
{
    private readonly AppsDbContext db;

    public ApplicationServiceRepository(AppsDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyCollection<CatalogServiceDto>> ListServicesAsync(string? applicationId, CancellationToken cancellationToken)
    {
        var query = db.CatalogServices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(applicationId))
            query = query.Where(value => value.ApplicationId == applicationId);
        var rows = await query.OrderBy(value => value.DisplayOrder).ThenBy(value => value.ServiceName).ToListAsync(cancellationToken);
        return rows.Select(ToServiceDto).ToArray();
    }

    public async Task<ServiceOperationResult> CreateServiceAsync(CatalogServiceRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.ApplicationId))
        {
            var applicationExists = await db.Applications.AsNoTracking()
                .AnyAsync(value => value.Id == request.ApplicationId, cancellationToken);
            if (!applicationExists)
                return new(null, null, "APPLICATION_NOT_FOUND");
        }

        var code = request.ServiceCode.Trim().ToUpperInvariant();
        var duplicate = await db.CatalogServices.AsNoTracking()
            .AnyAsync(value => value.ApplicationId == request.ApplicationId && value.ServiceCode == code, cancellationToken);
        if (duplicate)
            return new(null, null, "SERVICE_ALREADY_EXISTS");

        var now = DateTime.UtcNow;
        var row = new CatalogService
        {
            Id = Guid.NewGuid(),
            ApplicationId = request.ApplicationId,
            ServiceCode = code,
            ServiceName = request.ServiceName.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Category = string.IsNullOrWhiteSpace(request.Category) ? "TECHNICAL_SUPPORT" : request.Category.Trim().ToUpperInvariant(),
            DeliveryMode = string.IsNullOrWhiteSpace(request.DeliveryMode) ? "REMOTE" : request.DeliveryMode.Trim().ToUpperInvariant(),
            PricingModel = string.IsNullOrWhiteSpace(request.PricingModel) ? "ONE_TIME" : request.PricingModel.Trim().ToUpperInvariant(),
            BasePrice = request.BasePrice,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency.Trim().ToUpperInvariant(),
            BillingUnit = string.IsNullOrWhiteSpace(request.BillingUnit) ? "ONE_TIME" : request.BillingUnit.Trim().ToUpperInvariant(),
            EstimatedDuration = request.EstimatedDuration,
            Availability = string.IsNullOrWhiteSpace(request.Availability) ? "ANY" : request.Availability.Trim().ToUpperInvariant(),
            Status = string.IsNullOrWhiteSpace(request.Status) ? "DRAFT" : request.Status.Trim().ToUpperInvariant(),
            IsPubliclyVisible = request.IsPubliclyVisible ?? true,
            DisplayOrder = request.DisplayOrder ?? 0,
            CreatedAt = now,
            UpdatedAt = now
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.CatalogServices.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(request.ApplicationId ?? "GLOBAL", row.Id.ToString(), "CATALOG_SERVICE_CREATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToServiceDto(row), null, null);
    }

    public async Task<ServiceOperationResult> CreateBundleAsync(PackageBundleRequest request, CancellationToken cancellationToken)
    {
        var package = await db.ApplicationPackages.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == request.PackageId, cancellationToken);
        if (package is null)
            return new(null, null, "PACKAGE_NOT_FOUND");

        if (request.FeatureId is not null)
        {
            var validFeature = await db.ApplicationFeatures.AsNoTracking()
                .AnyAsync(value => value.Id == request.FeatureId && value.ApplicationId == package.ApplicationId, cancellationToken);
            if (!validFeature)
                return new(null, null, "FEATURE_NOT_FOUND");
        }
        if (!string.IsNullOrWhiteSpace(request.BundledApplicationId))
        {
            var validApplication = await db.Applications.AsNoTracking()
                .AnyAsync(value => value.Id == request.BundledApplicationId, cancellationToken);
            if (!validApplication)
                return new(null, null, "BUNDLED_APPLICATION_NOT_FOUND");
        }
        if (request.ServiceId.HasValue)
        {
            var validService = await db.CatalogServices.AsNoTracking()
                .AnyAsync(value => value.Id == request.ServiceId.Value, cancellationToken);
            if (!validService)
                return new(null, null, "SERVICE_NOT_FOUND");
        }
        if (request.ParentItemId.HasValue)
        {
            var validParent = await db.PackageItems.AsNoTracking()
                .AnyAsync(value => value.Id == request.ParentItemId.Value && value.PackageId == request.PackageId, cancellationToken);
            if (!validParent)
                return new(null, null, "PARENT_ITEM_NOT_FOUND");
        }

        var now = DateTime.UtcNow;
        var maxOrder = await db.PackageItems.AsNoTracking()
            .Where(value => value.PackageId == request.PackageId)
            .MaxAsync(value => (int?)value.DisplayOrder, cancellationToken);

        var row = new PackageItem
        {
            Id = Guid.NewGuid(),
            PackageId = request.PackageId,
            ItemType = request.ItemType.Trim().ToUpperInvariant(),
            FeatureId = request.FeatureId,
            BundledApplicationId = request.BundledApplicationId,
            ServiceId = request.ServiceId,
            ParentItemId = request.ParentItemId,
            InclusionMode = request.InclusionMode,
            IsOptional = request.IsOptional,
            MonthlyPriceOverride = request.MonthlyPriceOverride,
            AnnualPriceOverride = request.AnnualPriceOverride,
            OneTimePriceOverride = request.OneTimePriceOverride,
            LimitValue = request.LimitValue,
            LimitUnit = request.LimitUnit,
            DisplayValue = request.DisplayValue,
            UserLimit = request.UserLimit,
            DisplayOrder = request.DisplayOrder ?? (maxOrder ?? 0) + 1,
            CreatedAt = now,
            UpdatedAt = now
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.PackageItems.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(package.ApplicationId, row.Id.ToString(), "PACKAGE_ITEM_CREATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(null, ToBundleDto(row), null);
    }

    public async Task<IReadOnlyCollection<PackageBundleDto>> ListBundlesAsync(string packageId, CancellationToken cancellationToken)
    {
        var rows = await db.PackageItems.AsNoTracking()
            .Where(value => value.PackageId == packageId)
            .OrderBy(value => value.DisplayOrder)
            .ToListAsync(cancellationToken);
        return rows.Select(ToBundleDto).ToArray();
    }

    public async Task<IReadOnlyCollection<ServiceOrderDto>> ListOrdersAsync(string? tenantId, string? subscriptionId, CancellationToken cancellationToken)
    {
        var query = db.ServiceOrders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(tenantId))
            query = query.Where(value => value.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(subscriptionId))
            query = query.Where(value => value.SubscriptionId == subscriptionId);

        var rows = await query.OrderByDescending(value => value.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(ToOrderDto).ToArray();
    }

    public async Task<ServiceOrderOperationResult> CreateOrderAsync(CreateServiceOrderRequest request, string actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var service = await db.CatalogServices.SingleOrDefaultAsync(value => value.Id == request.ServiceId, cancellationToken);
        if (service is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, null, "SERVICE_NOT_FOUND");
        }

        if (!string.IsNullOrWhiteSpace(request.SubscriptionId))
        {
            var subscription = await db.ApplicationSubscriptions.AsNoTracking()
                .SingleOrDefaultAsync(value => value.Id == request.SubscriptionId, cancellationToken);
            if (subscription is null || subscription.TenantId != request.TenantId)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new(null, null, "SUBSCRIPTION_CONTEXT_MISMATCH");
            }
        }

        var unitPrice = request.UnitPrice ?? service.BasePrice;
        var now = DateTime.UtcNow;
        var row = new ServiceOrder
        {
            Id = Guid.NewGuid(),
            SubscriptionId = request.SubscriptionId,
            TenantId = request.TenantId,
            ServiceId = service.Id,
            OrderedByUserId = request.OrderedByUserId,
            ServiceName = service.ServiceName,
            PricingModel = service.PricingModel,
            IsIncluded = service.PricingModel == "INCLUDED",
            Quantity = request.Quantity,
            UnitPrice = unitPrice,
            TotalPrice = unitPrice * request.Quantity,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? service.Currency : request.Currency.Trim().ToUpperInvariant(),
            Status = string.IsNullOrWhiteSpace(request.Status) ? "PENDING" : request.Status.Trim().ToUpperInvariant(),
            FulfillmentStatus = "NOT_STARTED",
            CreatedAt = now,
            UpdatedAt = now
        };

        db.ServiceOrders.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        var snapshot = JsonSerializer.SerializeToElement(new
        {
            itemType = "SERVICE",
            referenceId = service.Id.ToString(),
            itemName = service.ServiceName,
            quantity = request.Quantity,
            unitPrice,
            totalPrice = row.TotalPrice,
            currency = row.Currency,
            capturedAt = now
        });

        if (!string.IsNullOrWhiteSpace(request.SubscriptionId))
        {
            db.SubscriptionItems.Add(new SubscriptionItem
            {
                Id = Guid.NewGuid(),
                SubscriptionId = request.SubscriptionId,
                ItemType = "SERVICE",
                ReferenceId = service.Id.ToString(),
                PackageItemId = null,
                ItemName = service.ServiceName,
                Source = "ADDON",
                IsOptional = true,
                Quantity = request.Quantity,
                UnitPrice = unitPrice,
                RecurringTotal = service.PricingModel is "MONTHLY" or "YEARLY" or "PER_USER" ? row.TotalPrice : 0m,
                OneTimeTotal = service.PricingModel is "ONE_TIME" or "FREE" or "CUSTOM_QUOTE" ? row.TotalPrice : 0m,
                BillingCycle = service.PricingModel == "MONTHLY" || service.PricingModel == "PER_USER" ? "MONTHLY" : "ONE_TIME",
                Status = "ACTIVE",
                Snapshot = snapshot,
                CreatedAt = now
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await InsertAuditAsync(request.OrderedByUserId, row.Id.ToString(), "SERVICE_ORDER_CREATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(row == null ? null : ToOrderDto(row), null, null);
    }

    public async Task<ServiceOrderOperationResult> AddFulfillmentAsync(Guid orderId, string status, string? notes, string actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var order = await db.ServiceOrders.SingleOrDefaultAsync(value => value.Id == orderId, cancellationToken);
        if (order is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, null, "ORDER_NOT_FOUND");
        }

        var allowed = new[] { "NOT_STARTED", "SCHEDULED", "IN_PROGRESS", "COMPLETED", "CANCELLED" };
        if (!allowed.Contains(status, StringComparer.Ordinal))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new(null, null, "INVALID_FULFILLMENT_STATUS");
        }

        var now = DateTime.UtcNow;
        var fulfillment = new ServiceFulfillment
        {
            Id = Guid.NewGuid(),
            ServiceOrderId = order.Id,
            Status = status,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            UpdatedBy = actorId,
            CreatedAt = now
        };
        order.FulfillmentStatus = status;
        order.UpdatedAt = now;

        db.ServiceFulfillments.Add(fulfillment);
        await db.SaveChangesAsync(cancellationToken);
        await InsertAuditAsync(actorId, order.Id.ToString(), "SERVICE_FULFILLMENT_UPDATED", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ToOrderDto(order), ToFulfillmentDto(fulfillment), null);
    }

    public async Task<IReadOnlyCollection<SubscriptionItemDto>> ListSubscriptionItemsAsync(string subscriptionId, CancellationToken cancellationToken)
    {
        var rows = await db.SubscriptionItems.AsNoTracking()
            .Where(value => value.SubscriptionId == subscriptionId)
            .OrderByDescending(value => value.CreatedAt)
            .ToListAsync(cancellationToken);
        return rows.Select(ToSubscriptionItemDto).ToArray();
    }

    private async Task InsertAuditAsync(string actorId, string entityId, string action, CancellationToken cancellationToken)
    {
        db.CatalogAuditLogs.Add(new CatalogAuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            TenantId = null,
            Action = action,
            EntityType = action.StartsWith("PACKAGE") ? "PACKAGE_ITEM" : action.Contains("FULFILLMENT") ? "SERVICE_FULFILLMENT" : action.Contains("ORDER") ? "SERVICE_ORDER" : "CATALOG_SERVICE",
            EntityId = entityId,
            Details = JsonSerializer.SerializeToElement(new { entityId, action }),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static CatalogServiceDto ToServiceDto(CatalogService value) => new(
        value.Id, value.ApplicationId, value.ServiceCode, value.ServiceName,
        value.Description, value.Category, value.DeliveryMode, value.PricingModel,
        value.BasePrice, value.Currency, value.BillingUnit, value.EstimatedDuration,
        value.Availability, value.Status, value.IsPubliclyVisible, value.DisplayOrder,
        value.CreatedAt, value.UpdatedAt);

    private static PackageBundleDto ToBundleDto(PackageItem value) => new(
        value.Id, value.PackageId, value.ItemType, value.FeatureId,
        value.BundledApplicationId, value.ServiceId, value.ParentItemId,
        value.InclusionMode, value.IsOptional, value.MonthlyPriceOverride,
        value.AnnualPriceOverride, value.OneTimePriceOverride, value.LimitValue,
        value.LimitUnit, value.DisplayValue, value.UserLimit, value.DisplayOrder,
        value.CreatedAt, value.UpdatedAt);

    private static ServiceOrderDto ToOrderDto(ServiceOrder value) => new(
        value.Id, value.SubscriptionId, value.TenantId, value.ServiceId,
        value.OrderedByUserId, value.ServiceName, value.PricingModel,
        value.IsIncluded, value.Quantity, value.UnitPrice, value.TotalPrice,
        value.Currency, value.Status, value.FulfillmentStatus,
        value.CreatedAt, value.UpdatedAt);

    private static ServiceFulfillmentDto ToFulfillmentDto(ServiceFulfillment value) => new(
        value.Id, value.ServiceOrderId, value.Status, value.Notes,
        value.UpdatedBy, value.CreatedAt);

    private static SubscriptionItemDto ToSubscriptionItemDto(SubscriptionItem value) =>
        new(value.Id, value.SubscriptionId, value.ItemType, value.ReferenceId,
            value.PackageItemId, value.ItemName, value.Source, value.IsOptional,
            value.Quantity, value.UnitPrice, value.RecurringTotal, value.OneTimeTotal,
            value.BillingCycle, value.Status, value.Snapshot, value.CreatedAt);
}
