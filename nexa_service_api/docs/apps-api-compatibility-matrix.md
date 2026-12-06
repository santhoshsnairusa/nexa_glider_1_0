# NexaAppManager API Compatibility Matrix

| NexaAppManager operation | Proposed NexaService operation | Compatibility status |
|---|---|---|
| GET/POST /api/applications | /api/apps or compatibility /api/applications | Preserve payload fields and 400/409/503 status behavior |
| GET/PATCH /api/applications/{id} | /api/apps/{id} | Preserve application lifecycle and status fields |
| GET /api/applications/{id}/users | /api/apps/{id}/users | Preserve Identity user references |
| GET/POST application releases | /api/apps/{id}/releases | Preserve version uniqueness and lifecycle statuses |
| Publish/rollback release | release action endpoints | Preserve state transitions and audit intent |
| Package CRUD and matrix operations | /api/apps/{id}/packages and /api/packages | Preserve package tier, entitlement and pricing fields |
| Feature/category CRUD | /api/apps/{id}/features | Preserve hierarchy and independently sellable fields |
| GET/POST subscriptions | /api/apps/subscriptions | Preserve tenant, package, license, payment and approval fields |
| Entitlement and access validation | /api/apps/entitlements/check and /api/apps/access/validate | Preserve active subscription and entitlement semantics |
| Access request approve/reject | /api/apps/access-requests/{id}/approve|reject | Preserve approval lifecycle and reviewer fields |
| Public catalog/pricing GET | public compatibility routes | Preserve publication, visibility, pagination and CORS behavior |
| Package tier, tenant and user lookups | lookup compatibility routes | Preserve cross-schema read behavior only |
| Package/feature publication | publish action routes | Preserve immutable publication snapshot semantics |
| Catalog service, bundle, order and fulfillment operations | `/api/apps/services`, `/api/apps/packages/{packageId}/items`, `/api/apps/orders`, `/api/apps/subscriptions/{subscriptionId}/items` | Implemented foundations; live contract/isolated database verification remains |

## Compatibility decisions

- NexaService remains the future central API, but existing Next.js routes stay active during migration.
- Domain objects must preserve IDs; no UUID-to-string or identifier conversion is allowed.
- AppsController now contains implemented compatibility routes for APP-002 through APP-010; package CRUD and lookup parity require separate live contract verification.
- NexaAuth identity IDs remain external references and must not be queried through another module DbContext.
- Public responses and administrative envelopes require per-route contract characterization before implementation.
