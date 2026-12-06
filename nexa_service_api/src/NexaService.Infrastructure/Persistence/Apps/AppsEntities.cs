using System.Text.Json;

namespace NexaService.Infrastructure.Persistence.Apps;

public sealed class AppApplication
{
    public string Id { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? Url { get; set; }
    public string? Logo { get; set; }
    public string? CurrentVersion { get; set; }
    public DateTime? ReleaseDate { get; set; }
    public string Status { get; set; } = "DRAFT";
    public string ClientId { get; set; } = null!;
    public string OwnerId { get; set; } = null!;
    public string CreatedBy { get; set; } = null!;
    public string UpdatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? Type { get; set; }
    public string? ApplicationCategoryId { get; set; }
    public string? ApplicationTypeId { get; set; }
    public string? InitiativeTypeId { get; set; }
    public string? DefaultPackageId { get; set; }
    public int? MaximumSupportedUsers { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveUntil { get; set; }
    public string? ShortDescription { get; set; }
    public string? Overview { get; set; }
    public string? Category { get; set; }
    public JsonElement? Screenshots { get; set; }
    public JsonElement? DocumentationLinks { get; set; }
    public string PublicationStatus { get; set; } = "DRAFT";
    public bool IsPubliclyVisible { get; set; }
    public bool AllowSelfSubscribe { get; set; } = true;
    public DateTime? PublishedAt { get; set; }
}

public sealed class ApplicationRelease { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string Version { get; set; } = null!; public DateTime? PlannedReleaseDate { get; set; } public DateTime? ActualReleaseDate { get; set; } public string Status { get; set; } = "PLANNED"; public string? Description { get; set; } public string? ReleaseNotes { get; set; } public string CreatedByUserId { get; set; } = null!; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public string Environment { get; set; } = "PRODUCTION"; public bool IsPublic { get; set; } }
public sealed class ApplicationUser { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string NexaAuthUserId { get; set; } = null!; public string CreatedBy { get; set; } = null!; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApplicationFeatureCategory { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string CategoryCode { get; set; } = null!; public string CategoryName { get; set; } = null!; public string? Description { get; set; } public int DisplayOrder { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApplicationFeature { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string FeatureCode { get; set; } = null!; public string FeatureName { get; set; } = null!; public string? Description { get; set; } public string Category { get; set; } = "CORE"; public string? CategoryId { get; set; } public string FeatureType { get; set; } = "BOOLEAN"; public int DisplayOrder { get; set; } public string? Icon { get; set; } public bool IsPubliclyVisible { get; set; } = true; public bool IsAvailableForSubscription { get; set; } = true; public bool IsIndependentlySellable { get; set; } public bool IsOptionalAddon { get; set; } public string? DefaultUnit { get; set; } public bool IsActive { get; set; } = true; public string CreatedBy { get; set; } = "system"; public string UpdatedBy { get; set; } = "system"; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public string? ParentFeatureId { get; set; } public string? ReferencedApplicationId { get; set; } public string SaleMode { get; set; } = "INCLUDED"; public string Status { get; set; } = "ACTIVE"; }
public sealed class ApplicationPackage { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string PackageCode { get; set; } = null!; public string PackageName { get; set; } = null!; public string? Description { get; set; } public string? ShortDescription { get; set; } public string FeaturesCsv { get; set; } = ""; public int DisplayOrder { get; set; } public bool IsHighlighted { get; set; } public int MinimumUsers { get; set; } = 1; public int MaximumUsers { get; set; } public int MinimumVessels { get; set; } public int? MaximumVessels { get; set; } public int TrialDays { get; set; } public string Status { get; set; } = "ACTIVE"; public decimal? Price { get; set; } public string? Currency { get; set; } public string BillingCycle { get; set; } = "MONTHLY"; public decimal? MonthlyPrice { get; set; } public decimal? AnnualPrice { get; set; } public string PricingModel { get; set; } = "FLAT_RATE"; public int AnnualDiscountPercent { get; set; } public int MinimumSeats { get; set; } = 1; public decimal? SetupFee { get; set; } public string? TaxConfigReference { get; set; } public DateTime? EffectiveFrom { get; set; } public DateTime? EffectiveUntil { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public string Tier { get; set; } = "CUSTOM"; public string PublicationStatus { get; set; } = "DRAFT"; public DateTime? PublishedAt { get; set; } }
public sealed class ApplicationPackageFeature { public string Id { get; set; } = null!; public string PackageId { get; set; } = null!; public string FeatureCode { get; set; } = null!; public string FeatureName { get; set; } = null!; public bool Enabled { get; set; } = true; }
public sealed class PackageFeatureEntitlement { public string Id { get; set; } = null!; public string PackageId { get; set; } = null!; public string FeatureId { get; set; } = null!; public bool Enabled { get; set; } = true; public string InclusionStatus { get; set; } = "INCLUDED"; public decimal? LimitValue { get; set; } public string? LimitUnit { get; set; } public decimal? AddonPrice { get; set; } public string? BillingCycle { get; set; } public string? DisplayValue { get; set; } public string? Notes { get; set; } public int DisplayOrder { get; set; } public string CreatedBy { get; set; } = "system"; public string UpdatedBy { get; set; } = "system"; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class PackagePrice { public string Id { get; set; } = null!; public string PackageId { get; set; } = null!; public string Currency { get; set; } = "USD"; public decimal MonthlyPrice { get; set; } public decimal AnnualPrice { get; set; } public string PricingModel { get; set; } = "FLAT_RATE"; public int AnnualDiscountPercent { get; set; } public int MinimumSeats { get; set; } = 1; public int? MaximumSeats { get; set; } public int TrialDays { get; set; } public decimal? SetupFee { get; set; } public string? TaxConfigReference { get; set; } public DateTime? EffectiveFrom { get; set; } public DateTime? EffectiveUntil { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class PackagePublication { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public int Version { get; set; } = 1; public string PublishedBy { get; set; } = "system"; public JsonElement SnapshotData { get; set; } public bool IsCurrent { get; set; } = true; public DateTime PublishedAt { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public string Status { get; set; } = "PUBLISHED"; public string? ChangeNote { get; set; } public DateTime? UnpublishedAt { get; set; } }
public sealed class SubscriptionFeatureUsage { public string Id { get; set; } = null!; public string SubscriptionId { get; set; } = null!; public string FeatureCode { get; set; } = null!; public int UsedCount { get; set; } public DateTime PeriodStart { get; set; } public DateTime? PeriodEnd { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApplicationSubscription { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string TenantId { get; set; } = null!; public string PackageId { get; set; } = null!; public DateTime SubscriptionStart { get; set; } public DateTime? SubscriptionEnd { get; set; } public int LicensedUserLimit { get; set; } public string Status { get; set; } = "PENDING"; public string? ExternalBillingReference { get; set; } public string? BillingPeriod { get; set; } public decimal? PriceAgreed { get; set; } public string? Currency { get; set; } public JsonElement? EntitlementsSnapshot { get; set; } public string? PackagePublicationId { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } public string? SubscriberUserId { get; set; } public int? UserCount { get; set; } public DateTime? RenewalDate { get; set; } public DateTime? TrialEndsAt { get; set; } public string PaymentStatus { get; set; } = "NOT_REQUIRED"; public string ApprovalStatus { get; set; } = "NOT_REQUIRED"; public JsonElement? PricingBreakdown { get; set; } }
public sealed class ApplicationUserAllocation { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string SubscriptionId { get; set; } = null!; public string TenantId { get; set; } = null!; public string UserId { get; set; } = null!; public string? RoleId { get; set; } public DateTime AllocationStart { get; set; } public DateTime? AllocationEnd { get; set; } public string ApprovalStatus { get; set; } = "PENDING"; public string AllocationStatus { get; set; } = "SCHEDULED"; public string? AllocatedBy { get; set; } public DateTime? AllocatedAt { get; set; } public string? ApprovedBy { get; set; } public DateTime? ApprovedAt { get; set; } public string? RevokedBy { get; set; } public DateTime? RevokedAt { get; set; } public string? Remarks { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApplicationAccessRequest { public string Id { get; set; } = null!; public string ApplicationId { get; set; } = null!; public string TenantId { get; set; } = null!; public string UserId { get; set; } = null!; public string? RequestedRole { get; set; } public DateTime RequestedStart { get; set; } public DateTime? RequestedEnd { get; set; } public string Status { get; set; } = "PENDING"; public DateTime RequestedAt { get; set; } public string? ReviewedBy { get; set; } public DateTime? ReviewedAt { get; set; } public string? ReviewNotes { get; set; } }
public sealed class CatalogService { public Guid Id { get; set; } public string? ApplicationId { get; set; } public string ServiceCode { get; set; } = null!; public string ServiceName { get; set; } = null!; public string? Description { get; set; } public string Category { get; set; } = "TECHNICAL_SUPPORT"; public string DeliveryMode { get; set; } = "REMOTE"; public string PricingModel { get; set; } = "ONE_TIME"; public decimal BasePrice { get; set; } public string Currency { get; set; } = "USD"; public string BillingUnit { get; set; } = "ONE_TIME"; public string? EstimatedDuration { get; set; } public string Availability { get; set; } = "ANY"; public string Status { get; set; } = "DRAFT"; public bool IsPubliclyVisible { get; set; } = true; public int DisplayOrder { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class PackageItem { public Guid Id { get; set; } public string PackageId { get; set; } = null!; public string ItemType { get; set; } = null!; public string? FeatureId { get; set; } public string? BundledApplicationId { get; set; } public Guid? ServiceId { get; set; } public Guid? ParentItemId { get; set; } public string? InclusionMode { get; set; } public bool IsOptional { get; set; } public decimal? MonthlyPriceOverride { get; set; } public decimal? AnnualPriceOverride { get; set; } public decimal? OneTimePriceOverride { get; set; } public decimal? LimitValue { get; set; } public string? LimitUnit { get; set; } public string? DisplayValue { get; set; } public int? UserLimit { get; set; } public int DisplayOrder { get; set; } public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class CatalogPrice { public Guid Id { get; set; } public string EntityType { get; set; } = null!; public string? FeatureId { get; set; } public string? ApplicationId { get; set; } public Guid? ServiceId { get; set; } public string Currency { get; set; } = "USD"; public string PricingModel { get; set; } = "FLAT_RATE"; public decimal? MonthlyPrice { get; set; } public decimal? AnnualPrice { get; set; } public decimal? OneTimePrice { get; set; } public DateTime EffectiveFrom { get; set; } public DateTime? EffectiveUntil { get; set; } public string CreatedBy { get; set; } = "system"; public DateTime CreatedAt { get; set; } }
public sealed class SubscriptionItem { public Guid Id { get; set; } public string SubscriptionId { get; set; } = null!; public string ItemType { get; set; } = null!; public string ReferenceId { get; set; } = null!; public string? PackageItemId { get; set; } public string ItemName { get; set; } = null!; public string Source { get; set; } = "PACKAGE"; public bool IsOptional { get; set; } public int Quantity { get; set; } = 1; public decimal UnitPrice { get; set; } public decimal RecurringTotal { get; set; } public decimal OneTimeTotal { get; set; } public string BillingCycle { get; set; } = "MONTHLY"; public string Status { get; set; } = "ACTIVE"; public JsonElement? Snapshot { get; set; } public DateTime CreatedAt { get; set; } }
public sealed class SubscriptionEntitlement { public Guid Id { get; set; } public string SubscriptionId { get; set; } = null!; public Guid? SubscriptionItemId { get; set; } public string ApplicationId { get; set; } = null!; public string? FeatureId { get; set; } public string? FeatureCode { get; set; } public string Scope { get; set; } = null!; public string Source { get; set; } = "PACKAGE"; public decimal? LimitValue { get; set; } public string? LimitUnit { get; set; } public bool IsActive { get; set; } public DateTime CreatedAt { get; set; } }
public sealed class ServiceOrder { public Guid Id { get; set; } public string? SubscriptionId { get; set; } public string TenantId { get; set; } = null!; public Guid ServiceId { get; set; } public string OrderedByUserId { get; set; } = null!; public string ServiceName { get; set; } = null!; public string PricingModel { get; set; } = null!; public bool IsIncluded { get; set; } public int Quantity { get; set; } = 1; public decimal UnitPrice { get; set; } public decimal TotalPrice { get; set; } public string Currency { get; set; } = "USD"; public string Status { get; set; } = "PENDING"; public string FulfillmentStatus { get; set; } = "NOT_STARTED"; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ServiceFulfillment { public Guid Id { get; set; } public Guid ServiceOrderId { get; set; } public string Status { get; set; } = null!; public string? Notes { get; set; } public string UpdatedBy { get; set; } = null!; public DateTime CreatedAt { get; set; } }
public sealed class CatalogAuditLog { public Guid Id { get; set; } public string ActorId { get; set; } = null!; public string? TenantId { get; set; } public string Action { get; set; } = null!; public string EntityType { get; set; } = null!; public string EntityId { get; set; } = null!; public JsonElement? Details { get; set; } public DateTime CreatedAt { get; set; } }
public sealed class ApplicationType { public string Id { get; set; } = null!; public string Code { get; set; } = null!; public string Name { get; set; } = null!; public string ShortCode { get; set; } = null!; public bool IsActive { get; set; } = true; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApplicationCodeSequence { public string CompanyCode { get; set; } = null!; public string TypeCode { get; set; } = null!; public int LastValue { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class SqlMigration { public string Name { get; set; } = null!; public DateTime AppliedAt { get; set; } }
public sealed class Subscriber { public string Id { get; set; } = null!; public string OwnerUserId { get; set; } = null!; public string SubscriberType { get; set; } = "INDIVIDUAL"; public string DisplayName { get; set; } = null!; public string? OrganizationName { get; set; } public string ContactEmail { get; set; } = null!; public string Status { get; set; } = "PENDING"; public string? ReviewedBy { get; set; } public DateTime? ReviewedAt { get; set; } public string? ReviewNotes { get; set; } public string CreatedBy { get; set; } = null!; public string UpdatedBy { get; set; } = null!; public DateTime CreatedAt { get; set; } public DateTime UpdatedAt { get; set; } }
public sealed class ApprovalHistory { public Guid Id { get; set; } public string EntityType { get; set; } = null!; public string EntityId { get; set; } = null!; public string? TenantId { get; set; } public string? ApplicationId { get; set; } public string Action { get; set; } = null!; public string? PreviousStatus { get; set; } public string NewStatus { get; set; } = null!; public string ActorUserId { get; set; } = null!; public string? Comments { get; set; } public DateTime CreatedAt { get; set; } }
public sealed class SalesRequest
{
    public string Id { get; set; } = null!;
    public string RequestNumber { get; set; } = null!;
    public string? IdempotencyKey { get; set; }
    public string ApplicationId { get; set; } = null!;
    public string ApplicationCode { get; set; } = null!;
    public string ApplicationName { get; set; } = null!;
    public string PackageId { get; set; } = null!;
    public string PackageCode { get; set; } = null!;
    public string PackageName { get; set; } = null!;
    public string BillingCycle { get; set; } = "MONTHLY";
    public string? PricingModel { get; set; }
    public int RequestedSeats { get; set; } = 1;
    public decimal? QuotedPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public string CustomerMode { get; set; } = "NEW_CUSTOMER";
    public string AccountType { get; set; } = "BUSINESS";
    public string? BusinessName { get; set; }
    public string? ContactName { get; set; }
    public string ContactEmail { get; set; } = null!;
    public string? ContactPhone { get; set; }
    public string? ContactDetails { get; set; }
    public string? Notes { get; set; }
    public string Source { get; set; } = "PUBLIC_CATALOG";
    public string CustomerRelationship { get; set; } = "UNKNOWN";
    public string? VerifiedUserId { get; set; }
    public string? VerifiedSubscriberId { get; set; }
    public string? VerifiedTenantId { get; set; }
    public string? SuggestedSubscriberId { get; set; }
    public string? SuggestedTenantId { get; set; }
    public string Status { get; set; } = "NEW";
    public string? AssignedToUserId { get; set; }
    public string? InternalNotes { get; set; }
    public DateTime? LastContactedAt { get; set; }
    public DateTime? NextFollowUpAt { get; set; }
    public string? RejectionReason { get; set; }
    public string? ConvertedSubscriberId { get; set; }
    public string? ConvertedTenantId { get; set; }
    public string? ConvertedAccessRequestId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
