# NexaService Apps Frontend Migration Guide

## Migration principle

NexaAppManager remains the source-compatible frontend/backend during migration. NexaService can receive traffic incrementally without schema or Next.js route removal.

## Endpoint mapping

- Public catalog: `/api/v1/public/applications` and `/api/apps/public/catalog`.
- Public detail: `/api/v1/public/applications/{applicationId}`.
- Public pricing: `/api/v1/public/applications/{applicationId}/pricing`.
- Public matrix: `/api/v1/public/applications/{applicationId}/pricing-matrix`.
- Releases: `/api/applications/{id}/releases` or `/api/apps/{applicationId}/releases`.
- Features: `/api/applications/{id}/features` or `/api/apps/{applicationId}/features`.
- Subscriptions: `/api/v1/subscriptions` or `/api/apps/subscriptions`.
- Access/entitlements: `/api/v1/access/validate` and `/api/v1/entitlements/check`.
- Orders/services: `/api/v1/services`, `/api/v1/orders`, and `/api/v1/subscriptions/{subscriptionId}/items`.

## Frontend configuration

Set the NexaService public origin through deployment environment variables. Do not hard-code service credentials or JWT signing keys in frontend code.

Use one API-base resolver with feature flags so each route family can switch independently:

- `apps-read-catalog`
- `apps-releases`
- `apps-features`
- `apps-subscriptions`
- `apps-entitlements`
- `apps-services-orders`

## Response compatibility

NexaService uses success/error envelopes for management operations and direct response objects for public catalog routes. Frontends must continue to tolerate the NexaAppManager payload shape until contract parity tests are completed.

## Authorization

Management requests require a valid bearer token with an active account, matching `authVersion`, and `NEXA_APPS_ADMIN` or `PLATFORM_SUPER_ADMIN` role scope. Public endpoints require no Apps admin role. Internal access validation may use the configured bearer/internal API credential.

## Rollback in frontend

Disable the route-family feature flag and restore the NexaAppManager base URL. No browser cache, local pin state, or catalog UI state should require database rollback.

## Verification

Before cutover, compare:

- HTTP status code.
- Payload field names and nullability.
- Pagination and sorting.
- UUID/string ID preservation.
- CORS behavior.
- Authorization failures.
- Published-pricing snapshot results.
