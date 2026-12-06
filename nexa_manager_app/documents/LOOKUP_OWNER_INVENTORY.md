# Application Lookup and Owner Inventory

## Reusable lookup model

NexaAuth already provides `LookupCategory`, `LookupValue` and `LookupTranslation` models.

- Categories are unique by `code`.
- Values are unique by `(categoryId, code)`.
- Values support `isActive`, `sortOrder`, `isDefault` and descriptions.
- The existing lookup service supports active filtering and display-order ordering.
- The existing seeder is idempotent and does not overwrite existing values.

No new lookup table is needed for the seed definitions. The application record does not have three independent lookup-ID fields, so persisting all requested IDs requires an approved storage design and likely an additive schema change.

## Seed categories

These categories have been added to `nexa_auth/src/lib/master-data/lookups.ts` but have not been seeded into a database:

- `APPLICATION_CATEGORY`
- `APPLICATION_TYPE`
- `INITIATIVE_TYPE`

Seed only missing categories and values. Preserve existing identifiers and administrator customization.

## Existing lookup APIs

NexaAuth exposes:

- `GET /api/lookups`
- `GET /api/lookups/{categoryCode}`
- Authorized lookup category/value CRUD routes

The Apps frontend should use an App Manager proxy or shared lookup client, not direct access to the NexaAuth database.

## Owner search

NexaAuth exposes:

- `GET /api/users/search?q=...`

It currently searches active users by display name, first name, last name, email and user number, ordered by display name/email and limited to 25 rows.

The cookie-authenticated search is not paginated and there is no verified username field. The central bearer API also has a paginated user search, but its scope and eligibility contract need verification before use. The existing Next.js autocomplete stores `ownerId`; central registration now defaults a blank owner to the creator but does not validate explicitly selected owners.

## Required implementation

1. Add generic lookup retrieval for the three categories.
2. Cache responses with TanStack Query and invalidate after authorized CRUD.
3. Replace hardcoded React dropdown values and persist lookup IDs using an approved storage design.
4. Default central application creation `ownerId` to authenticated `sub` when blank.
5. Preserve explicit selected owner for authorized administrators.
6. Validate any selected owner through a NexaAuth/API owner-lookup contract.
7. Reject unauthorized owner changes and audit ownership changes.
8. Keep edit submissions from replacing existing owners unless owner change is explicitly requested.

No database migration or seed has been executed.
