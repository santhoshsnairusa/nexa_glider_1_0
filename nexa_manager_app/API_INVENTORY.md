# API Inventory and Integration Gaps

## Existing authentication service

The central NexaService API provides:

- `POST /api/auth/login`
- `POST /api/auth/register`
- `POST /api/auth/token`
- `POST /api/auth/token/refresh`
- `POST /api/auth/token/revoke`
- `POST /api/auth/logout`
- `GET/PATCH /api/auth/me`
- Password, verification and external identity routes
- Role, permission, tenant, user, audit and application-access routes

The login response is wrapped as `{ success, data, error }`. Token issuance requires `applicationCode` and returns `accessToken`, `refreshTokenId` and `refreshToken` under `data`.

## NexaAppManager API

Existing route families include:

- Applications: create, list, detail and update
- Application releases: list/create/update/publish/rollback
- Application users
- Features and feature categories
- Packages, package features and package matrices
- Subscriptions and entitlement checks
- Access requests and access validation
- Public catalog, pricing and pricing matrix
- Package-tier and tenant lookups
- Package and application publication

## NexaAuth API

Existing route families include:

- User search and CRUD/status management
- Tenant membership create/list/remove
- Application access create/list/update
- Application allocation
- Role assignment/list/revoke
- Role and permission listing
- User audit history
- Audit log download

## Permission model

NexaService defines permission policies for:

- Role view/manage
- Permission view/manage
- User view/create/update/disable/assign-role
- Tenant user management
- Application user assignment
- Audit view

AppsController also uses `AppsAdminAccess`, allowing only live, scoped `NEXA_APPS_ADMIN` or `PLATFORM_SUPER_ADMIN` roles with account/auth-version and application-access checks.

Frontend permission checks are presentation aids only; backend authorization remains authoritative.

## Gaps before functional UI implementation

1. No complete package CRUD contract is exposed in the centralized AppsController inventory.
2. Application type/category CRUD needs dedicated NexaService endpoints or approved compatibility routes.
3. Subscriber registration and approval workflows span NexaAuth and NexaAppManager but have no single frontend contract yet.
4. Tenant self-service and allocation routes exist in NexaAuth/App Manager but need contract normalization.
5. Subscription approval and expiration rules are currently split across existing services and need one frontend state model.
6. Refresh-token browser storage must be removed or replaced with secure HttpOnly/session behavior before production UI migration.
7. Live OAuth, SMTP, tenant isolation, concurrent allocation and production route tests remain unexecuted dependencies.
8. Package matrix and public snapshot response fields require contract fixtures before UI binding.

## UI service interfaces required

- `IAuthService`
- `IApplicationService`
- `IApplicationTypeService`
- `IReleaseService`
- `IFeatureService`
- `IPackageService`
- `IPricingService`
- `ISubscriptionService`
- `IAllocationService`
- `ITenantService`
- `ISubscriberService`
- `IApprovalService`
- `IRbacService`
- `IAuditService`

Each interface will be injected through the composition root and implemented behind centralized HTTP clients.
