# EF Core Database Mapping

## Contexts

- `AuthDbContext` uses the `nexa_auth` PostgreSQL schema.
- `AppsDbContext` uses the `nexa_app_manager` PostgreSQL schema.
- No context reads or writes the other module's database context.
- Existing table names and columns are preserved by Fluent API mappings.

## Auth mapping

Mapped tables: `User`, `ExternalIdentity`, `Application`, `UserApplicationAccess`, `Role`, `Permission`, `UserRole`, `RolePermission`, `RefreshToken`, `AuditLog`, `VerificationToken`, `LookupCategory`, `LookupValue`, `LookupTranslation`, `Tenant`, `TenantUser`, `UserRoleAssignment`.

The mapping preserves UUID and text primary keys, unique keys, composite keys, cascade/set-null/restrict delete behaviors, and SQL indexes where represented in Prisma. Lookup metadata is mapped as PostgreSQL `jsonb`.

Authentication records include local bcrypt password hashes, Auth.js `authVersion`, external identity provider subjects, refresh-token hashes and rotation links, verification-token expiry, role/permission assignments and audit history. Passwords and raw tokens are never domain DTO fields or logged values.

Provider dependencies are Google, Microsoft Entra ID and LinkedIn. Provider configuration remains secret-backed and provider-account mapping remains unique on `(provider, providerSubject)`.

## Apps mapping

Mapped tables include `Application`, `ApplicationRelease`, `ApplicationUser`, application features/categories/packages, package prices/publications/entitlements, subscriptions and allocations, access requests, catalog services/prices/items, service orders/fulfillment, catalog audit logs, application types/sequences and `_SqlMigration`.

Mapped overrides include:

- `application_services`
- `package_items`
- `catalog_prices`
- `subscription_items`
- `subscription_entitlements`
- `service_orders`
- `service_fulfillment`
- `catalog_audit_logs`
- `_SqlMigration`

JSON fields are mapped to PostgreSQL `jsonb`; UUID fields use PostgreSQL `uuid`.

## Configuration

Use `Database:Auth:ConnectionString` and `Database:Apps:ConnectionString` in configuration or environment variables.

Supported environment fallbacks:

- Auth: `NEXA_AUTH_DATABASE_URL`, then `DATABASE_URL`
- Apps: `NEXA_APPS_DATABASE_URL`, then `DATABASE_URL`

Docker can provide Prisma-style PostgreSQL URLs. The infrastructure normalizes URLs to Npgsql connection strings and forces the corresponding search path. No credentials are stored in source configuration.

## Health checks

The API exposes `/health` and `/health/ready`. Health checks are registered for each non-empty module connection string.

## Migration safety

No `EnsureCreated`, `Migrate`, migration assembly, or data operation is registered or executed. Existing schemas and records are read-only in this foundation task.
