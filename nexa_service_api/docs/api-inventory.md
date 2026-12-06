# Existing API Inventory

## NexaAuth routes

- POST/GET `/api/auth/[...nextauth]` - Auth.js provider/session handler
- POST/GET `/api/auth/logout` - logout
- POST `/api/auth/token` - issue application access and refresh tokens
- POST `/api/auth/token/refresh` - rotate refresh token
- POST `/api/auth/token/revoke` - revoke refresh token
- GET/OPTIONS `/api/auth/catalog-editor` - catalog-editor identity data/CORS
- GET `/api/users/search`, `/api/user-types`, `/api/tenants`
- POST `/api/tenants`; tenant membership GET/POST and DELETE
- GET `/api/roles`; user role GET/POST and assignment DELETE
- application access GET/POST/PATCH and allocation GET/PUT
- GET user audit log; PATCH user type
- lookup category/value CRUD and status; GET by category
- admin audit log download

Password recovery is implemented by AuthService: SHA-256 hashed reset verification tokens, bcrypt cost 12, 15-minute expiry, and refresh-token revocation/audit on reset.

## nex_app_manager routes

- applications GET/POST and application GET/PATCH
- application users GET
- application releases GET/POST, release PATCH, publish and rollback
- subscriptions GET/POST
- entitlements/check POST
- access/validate POST
- access requests approve/reject
- package GET/POST/PUT/DELETE, package features GET/PUT and package matrix GET/PUT
- feature CRUD and category CRUD
- package matrix publish and application publish-packages
- public application catalog GET and pricing/pricing-matrix GET
- package-tier lookup GET
- tenant lookup GET
- user search GET
- pricing lookup by application code

## Compatibility observations

- NexaAuth tokens use HS256 JOSE JWTs, issuer `nexaware-identity`, audience `nexaware-apps`, 1-hour access lifetime and bcrypt refresh tokens.
- Existing password hashes are bcrypt. Phase implementation must use bcrypt-compatible verification and cost-neutral migration, not rehashing existing passwords unless explicitly supported.
- Next.js response shapes vary: Auth routes use success/data/error envelopes; app-manager routes commonly return domain objects or `{ error }` directly.
- Auth and app-manager both expose application concepts with different fields and identifiers. These must be reconciled through a compatibility mapping.

## Proposed NexaService mappings

- AuthController maps token, logout, password, identity, role, tenant and lookup operations.
- AppsController maps application, release, package, feature, subscription, allocation and validation operations.
- Preserve existing Next.js paths as compatibility proxies during migration.
- Introduce versioned ASP.NET routes only after contract review; do not silently change payloads or status codes.
