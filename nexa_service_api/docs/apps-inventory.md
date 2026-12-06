# NexaAppManager Inventory

## Scope

The existing NexaAppManager application owns the nexa_app_manager PostgreSQL schema. It manages application registration and lifecycle, releases, application users, features and feature categories, packages and entitlement matrices, subscriptions and allocations, access requests, public catalog publication, pricing, purchasable services, service orders and catalog audit history.

## Prisma model groups

- Application registry: Application, ApplicationRelease, ApplicationUser, ApplicationType, ApplicationCodeSequence.
- Features and categories: ApplicationFeatureCategory, ApplicationFeature.
- Packages and pricing: ApplicationPackage, ApplicationPackageFeature, PackageFeatureEntitlement, PackagePrice, PackagePublication.
- Subscriptions: SubscriptionFeatureUsage, ApplicationSubscription, ApplicationUserAllocation, ApplicationAccessRequest.
- Catalog and bundling: CatalogService, PackageItem, CatalogPrice, SubscriptionItem, SubscriptionEntitlement.
- Fulfillment: ServiceOrder, ServiceFulfillment.
- Audit and migrations: CatalogAuditLog, SqlMigration.

## Existing route families

- Applications: GET/POST /api/applications and GET/PATCH /api/applications/{id}.
- Application users: GET /api/applications/{id}/users.
- Releases: GET/POST /api/applications/{id}/releases, PATCH /api/applications/{id}/releases/{releaseId}, and publish/rollback actions.
- Packages: GET/POST /api/v1/packages, GET/PUT/DELETE /api/v1/packages/{id}, package feature GET/PUT, and package matrix GET/PUT.
- Features: application feature GET/POST/PUT/DELETE and feature-category/admin feature routes.
- Subscriptions: GET/POST /api/v1/subscriptions and GET/POST entitlements validation routes.
- Access: POST /api/v1/access/validate and approve/reject access requests.
- Public catalog: applications, application detail, pricing and pricing-matrix GET routes; public routes use CORS and publication/visibility filters.
- Public and administrative lookups: application code pricing, package tiers and tenant lookup.
- Publishing: application publish-packages and package-matrix publish actions.
- User search: GET /api/users/search.

## Business behavior

- Application registration validates owners against NexaAuth, generates application codes, requires active application types and returns conflict for duplicate codes or IDs.
- Package operations maintain application/package scope, package features, entitlements, display order and pricing.
- Subscriptions bind applications, tenants and packages and may include licensed-user limits, checkout, approval, payment and entitlement snapshots.
- Public visibility requires published status and the public-visibility flag.
- Catalog packages, services and applications can be bundled, with independent/historical prices and subscription snapshots.
- Access requests are tenant/user/application records with approval lifecycle.
- The domain is currently implemented in Next.js services/repositories and Prisma, not by NexaService endpoints.

## EF mapping status

AppsDbContext and AppsEntities currently model all 25 Prisma models. The context uses nexa_app_manager and maps table overrides for application_services, package_items, catalog_prices, subscription_items, subscription_entitlements, service_orders, service_fulfillment, catalog_audit_logs and _SqlMigration. JSON fields use jsonb and UUID-backed catalog entities use PostgreSQL uuid types.

APP-001 makes no schema or data changes.
