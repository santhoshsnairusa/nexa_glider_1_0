# Proposed Implementation Tasks

## UI-002 - Application Registry
Acceptance:
- List, search and filter applications.
- Create/edit applications without duplicating generated codes.
- Read application type/category metadata.
- Display loading, empty, error and success states.
- Use existing application APIs only.

## UI-003 - Releases and Features
Acceptance:
- Release list/create/update/publish/rollback.
- Feature/category CRUD and hierarchy.
- Prevent UI-only hierarchy edits that violate backend rules.

## UI-004 - Packages and Pricing
Acceptance:
- Package CRUD and package-feature matrix.
- Published package snapshot and public pricing views.
- CORS/public route handling.
- No client-side subscription enforcement.

## UI-005 - Subscriptions
Acceptance:
- Subscription list/create/status views.
- Approval states and expiration warnings.
- Licensed-seat and remaining-seat display.
- Single-user vs multi-user behavior.

## UI-006 - Subscribers and Tenants
Acceptance:
- Tenant lookup/register workflows.
- Subscriber registration and Nexa Admin approval.
- Tenant isolation in every route and action.

## UI-007 - User Allocation
Acceptance:
- Tenant-user registration/approval.
- Application-user mapping.
- Multi-app allocation.
- Backend-enforced seat limits remain the source of truth.

## UI-008 - Roles and Audit
Acceptance:
- Permission-based navigation and actions.
- Role assignment/revoke.
- Audit search/filter/history.
- Frontend permission checks never grant unauthorized API access.

## UI-009 - Dashboards
Acceptance:
- Separate Platform Admin, Tenant Admin and Subscriber dashboards.
- Shared metrics components.
- Subscription expiry, pending approvals and allocations.

## UI-010 - Production Readiness
Acceptance:
- Runtime URL validation.
- Secure token/session strategy.
- Route contract tests.
- Docker and Cloudflare/Nginx verification.
- No backend removal or schema change.
