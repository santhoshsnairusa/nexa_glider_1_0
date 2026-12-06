# AI Status

> Historical status copied from the original workspace. The root `AI-STATUS.md` is the current handoff for this project; do not rely on the older completion, migration, database or test claims below without re-verification.

- Phase: Application Lookups and Owner Selection
- Status: In progress; owner selection and lookup integration are incomplete
- Current task: Central registration defaults blank owner IDs to the authenticated creator; explicitly selected owners are not yet verified as active or in scope.
- Current task tests: Application registration filter passed 9 tests and built the API projects; this is not end-to-end owner-security coverage.
- Current task blocker: Prisma and migration SQL now support three nullable lookup-ID fields. Migration/data execution is pending; selected-owner validation remains incomplete.
- Previous phase: APP-011 Apps migration readiness assessed; legacy identity admins compatible with AppsAdminAccess
- Last task: Compared NexaAppManager route families, built and tested NexaService, reviewed EF mappings/PostgreSQL model behavior, and prepared frontend migration and rollback guidance
- Auth verification: Completion assessed with one confirmed unit-test defect; locked accounts return INACTIVE_ACCOUNT instead of the generic INVALID_CREDENTIALS contract
- Build: Passed
- Integration tests: 37 passed, 0 failed
- Apps registration tests: Name, UUID owner, URL/logo, description, status, duplicate, concurrent insert, application type and policy coverage passed
- Apps release tests: Semantic version, duplicate version, publish/rollback idempotency, application-user listing and policy coverage passed
- Apps feature tests: Feature/category validation, duplicate codes, category and parent references, cycle protection and retirement coverage passed
- Apps subscription tests: Relationship/date validation, duplicate subscriptions, context mismatch, seat overflow, duplicate-user allocation and revocation coverage passed
- Apps access tests: Request resolution, seat overflow, subscription expiry, feature-specific entitlement and quota-reason coverage passed
- Apps public catalog tests: Pagination bounds, published/visible filtering, unavailable pricing and snapshot package coverage passed
- Apps service tests: UUID IDs, service/bundle validation, order quantity/status, fulfillment transitions and historical subscription-item coverage passed
- Apps authorization tests: Valid platform roles, application scope, invalid roles, incorrect scope, revoked access, anonymous/empty roles and expired JWT covered
- Apps mapping test: Passed - AppsDbContext models all map under nexa_app_manager
- Full solution tests: 62 passed, 1 failed in the existing locked-account credential test
- Unit tests: 32 passed, 1 failed in the existing locked-account credential test
- Architecture tests: Passed
- Live EF connectivity: Previously passed for AuthDbContext and AppsDbContext
- PostgreSQL schemas: nexa_auth and nexa_app_manager confirmed
- Docker image and container startup: Previously verified; health and readiness endpoints returned 200
- Dependency scan: No vulnerable NuGet packages reported
- Live OAuth, live SMTP, isolated concurrent database writes and production deployment remain external/unexecuted dependencies
- No migration or production data change was executed
