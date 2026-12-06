# Lookup and Owner Implementation Tasks

## Task 1 - Lookup Seeds
Acceptance:
- Seed three categories without duplicate categories or values.
- Preserve existing records and customized display text.
- Seed values active and ordered by display order.
- Do not add a new lookup table.

## Task 2 - Lookup API/DI
Acceptance:
- App Manager exposes lookup retrieval through an injected service/proxy.
- Lookup requests return active values ordered by display order and display name.
- Authorized lookup CRUD remains protected by existing lookup authorization.

## Task 3 - React Lookup Dropdown
Acceptance:
- Application category, application type and initiative type load from lookup data.
- UI stores lookup IDs; application persistence needs an approved design.
- A common reusable dropdown is used for all three lookups.
- TanStack Query caches and invalidates lookup responses.

## Task 4 - Owner Default
Acceptance:
- Creation defaults `OwnerId` to the authenticated user subject.
- Blank owner input resolves server-side to the creator ID.
- Editing preserves existing owner unless explicitly changed.

## Task 5 - Owner Search
Acceptance:
- Debounced 25-row server-side autocomplete searches active users.
- Search supports name, email and username where an authoritative username field exists; the current model has a user number but no verified username.
- UI displays full name, email and user number.
- Selected owner stores the unique UserId.

## Task 6 - Backend Security
Acceptance:
- Selected owner is validated by NexaAuth/API contract.
- Unauthorized owner assignment is rejected.
- Ownership changes create audit entries.
- app_service does not access the auth database directly; it uses an authorized Auth-service contract.
