# NexaService Apps Migration Readiness

## Validation summary

- Solution build: passed.
- Integration and architecture tests: IntegrationTests passed; ArchitectureTests passed.
- Full solution test run: 62 passed, 1 failed.
- Confirmed unresolved test: locked-account login returns `INACTIVE_ACCOUNT` but the unit contract expects generic `INVALID_CREDENTIALS`.
- Docker Compose validation: blocked locally because `JWT_PRIVATE_KEY` is unset.
- EF models: all mapped entities use `nexa_app_manager`; no migrations or live writes were executed.
- Next.js routes remain active; no route removal or proxy cutover was performed.

## Implemented NexaService route groups

- Applications: registration and compatibility `/api/apps` plus `/api/applications` routes.
- Releases: list/create/update/publish/rollback and application-user listing.
- Features/categories: list/get/create/update/retire and category creation.
- Subscriptions/allocations: list/create subscriptions, list/create/revoke allocations.
- Access: approval/rejection, access validation and entitlement validation.
- Public catalog: catalog list/detail/pricing/pricing-matrix and OPTIONS CORS endpoints.
- Services: service/bundle, order, fulfillment and subscription-item routes.

## Compatibility gaps

- Package CRUD/update/publish remains only partially represented and needs contract-level migration beyond package bundle inventory.
- Application detail/update routes are not yet migration-complete; registration is implemented but APP-003 does not implement general application list/detail/update lifecycle.
- Package tiers/tenant/user lookup compatibility routes remain pending.
- Some public catalog matrix data is snapshot-oriented and may require contract normalization against live package metadata.
- Live PostgreSQL read/write testing and isolated concurrent database testing remain external dependencies.
- Live JWT/OAuth/SMTP and external provider validation remain unexecuted.

## Frontend migration sequence

1. Keep NexaAppManager routes unchanged.
2. Route one read-only workflow to NexaService in a staging environment and compare status/body fields.
3. Move public catalog and entitlement checks because they are read-heavy and explicitly public/internal.
4. Move application, release and feature management after authorization and audit parity are verified.
5. Move package, subscription and allocation workflows only after package publishing and snapshot parity pass.
6. Move service/order workflows last because historical records require isolated live-data validation.
7. Retain Next.js fallbacks for every route until rollback tests pass.

## Rollback

- Stop routing changed frontend calls to NexaService.
- Restore existing NexaAppManager API URLs/configuration.
- Leave NexaService deployed if it does not share or mutate migrated state.
- Do not roll back PostgreSQL schema or data; APP-011 executes no migrations or writes.
- Restore environment variables and service configuration, especially `JWT_PRIVATE_KEY`, OAuth secrets and SMTP settings.
- If authorization fails, revert to NextAuth/NexaAppManager authorization while preserving audit and account status checks.

## Go-live conditions

- Set required deployment secrets through environment variables.
- Run isolated PostgreSQL read/write and concurrency tests.
- Resolve the locked-account unit mismatch.
- Add live contract tests for every route family being migrated.
- Verify CORS and public route exposure behind Cloudflare.
- Obtain explicit approval before removing or proxying Next.js routes.
