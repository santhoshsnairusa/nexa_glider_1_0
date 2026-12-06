# Database Ownership Mapping

## Existing databases

The existing Prisma schemas use the `DATABASE_URL` datasource and do not share Prisma models in a single source. The centralized API should initially use separate EF Core DbContexts only when the existing schemas are compatible with one shared PostgreSQL server.

## Auth module - AuthDbContext

Owns existing NexaAuth records:

- User, ExternalIdentity
- Application and UserApplicationAccess
- Role, Permission, UserRole, RolePermission
- RefreshToken, AuditLog, VerificationToken
- Tenant, TenantUser, UserRoleAssignment
- LookupCategory, LookupValue, LookupTranslation

Existing auth `Application` rows are identity-facing application registration records and must not be confused with the separate app-manager `Application` rows.

## Apps module - AppsDbContext

Owns existing nex_app_manager records:

- Application, ApplicationRelease, ApplicationUser
- ApplicationFeatureCategory, ApplicationFeature
- ApplicationPackage, ApplicationPackageFeature, PackageFeatureEntitlement
- PackagePrice, PackagePublication
- SubscriptionFeatureUsage, ApplicationSubscription
- ApplicationUserAllocation, ApplicationAccessRequest
- CatalogService, PackageItem, CatalogPrice
- SubscriptionItem, SubscriptionEntitlement
- ServiceOrder, ServiceFulfillment, CatalogAuditLog
- ApplicationType, ApplicationCodeSequence, SqlMigration

## Shared references

- `ApplicationUser.nexaAuthUserId` and `ApplicationUserAllocation.userId` reference NexaAuth user UUIDs logically, but have no database FK.
- `ApplicationSubscription.tenantId` references NexaAuth Tenant UUID logically, with no database FK.
- `Application.ownerId`, `createdBy`, `updatedBy` and allocation actor fields are identity UUIDs held as strings.
- App-manager `Application.code/clientId/id` is distinct from NexaAuth `Application.applicationCode/application.id` until compatibility mapping is explicitly approved.

## Migration constraints

No schema or data migration is proposed in Phase 1. Phase 2 must add a mapping table or identity/application key mapping before resolving the duplicate Application authority. Existing rows, identifiers and enum strings must remain unchanged.
