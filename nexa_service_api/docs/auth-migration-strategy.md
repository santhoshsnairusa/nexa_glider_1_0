# Authentication Migration Strategy

## Compatibility baseline

NexaAuth remains the authentication authority during migration. NexaService may only become a facade after contract and security parity are verified.

Existing semantics to preserve:

- Credential users verify bcrypt password hashes through bcrypt-compatible verification.
- Password reset requests use random raw tokens, SHA-256 storage, 15-minute expiry and singleton reset records.
- Password reset writes bcrypt cost-12 hashes, increments `authVersion`, revokes active refresh tokens and writes an audit record.
- Refresh tokens store bcrypt hashes at cost 10, rotate atomically, and detect reuse by revoking the user/application token family.
- Application access tokens are HS256 JOSE JWTs with issuer `nexaware-identity`, audience `nexaware-apps`, 1-hour expiry and `sub`, `userNumber`, `applicationId`, `applicationCode`, `roles` and `permissions` claims.
- Auth.js JWT sessions use `authVersion` invalidation and allow `ACTIVE` and `PENDING` users in existing session callbacks.

## External providers

Preserve NextAuth provider configurations for Google, Microsoft Entra ID and LinkedIn. Existing external identity uniqueness is `(provider, providerSubject)`. Existing email-account collisions must remain blocked rather than implicitly linking identities.

## Data authority

AuthDbContext owns `nexa_auth` identity, external identity, access, role, permission, tenant, refresh token, verification and audit records. No schema or record rewrite is required for migration.

## Registration compatibility

`POST /api/auth/register` preserves local registration fields and response semantics:

- Input: `firstName`, `lastName`, `displayName`, `email`, `password`.
- Email is trimmed and lowercased.
- Password minimum is 8 characters.
- Existing local registration creates status `ACTIVE`, a bcrypt cost-10 password hash, `NEX-` 16-character user number, `NEX-IDENTITY` application access, the `USER` role and a `REGISTER_LOCAL` audit event.
- Email uniqueness uses the existing database index and post-constraint duplicate detection.
- The endpoint returns the existing Auth-style `success/data/error` envelope with 201, 400, 409, 503 or generic 500 responses.

## Login compatibility

`POST /api/auth/login` validates existing local credentials without creating a session or issuing JWT or refresh tokens:

- Input: `email`, `password`.
- Email is trimmed and lowercased consistently with registration.
- Missing credentials and invalid credentials return the same `INVALID_CREDENTIALS` response.
- Accounts must have status `ACTIVE`; PENDING, SUSPENDED, LOCKED and DISABLED accounts receive the same generic failure.
- Existing bcrypt password hashes are verified through bcrypt-compatible infrastructure.
- Successful validation updates `LastLoginAt` and records `LOGIN_SUCCESS`; failures record `LOGIN_FAILED` without password or token data.
- Existing `AuthVersion` is returned as compatibility identity metadata only.

The endpoint is credential validation, not a complete login session, until AUTH-004 token integration is approved.

## JWT and refresh-token compatibility

NexaService API access tokens preserve the existing NexaAuth HS256 contract:

- Claims: `sub`, `userNumber`, `applicationId`, `applicationCode`, `roles`, `permissions`.
- Issuer: `nexaware-identity` by default.
- Audience: `nexaware-apps` by default.
- Access lifetime: 60 minutes by default.
- Refresh lifetime: 7 days by default.

Signing key, issuer, audience and lifetimes are strongly typed and environment/configuration backed. Auth.js cookies are separate session artifacts and must not be treated as API bearer JWTs.

Refresh tokens use bcrypt cost-10 hashes and support transaction/row-lock rotation. If reuse is detected, active refresh rows for the same user/application family are revoked. Account and application status are checked before refresh. Existing `replacesTokenId` and `replacedByTokenId` fields preserve rotation links.

Existing `authVersion` remains session invalidation state in NexaAuth/Auth.js. API refresh validation additionally revokes refresh tokens on password reset and account/application status loss. A schema migration is not proposed for a separate family ID or lockout counter.

## External provider compatibility

NexaService exposes provider challenge endpoints:

- `GET /api/auth/external/google/challenge`
- `GET /api/auth/external/microsoft-entra-id/challenge`
- `GET /api/auth/external/linkedin/challenge`

Callbacks preserve the existing NextAuth-compatible provider names:

- `/api/auth/callback/google`
- `/api/auth/callback/microsoft-entra-id`
- `/api/auth/callback/linkedin`

Environment variables:

- Google: `AUTH_GOOGLE_ID`, `AUTH_GOOGLE_SECRET`
- Microsoft Entra ID: `AUTH_MICROSOFT_ENTRA_ID_ID`, `AUTH_MICROSOFT_ENTRA_ID_SECRET`, `AUTH_MICROSOFT_ENTRA_ID_ISSUER`
- LinkedIn: `AUTH_LINKEDIN_ID`, `AUTH_LINKEDIN_SECRET`
- Optional public callback origin: `PUBLIC_ORIGIN` or `NEXT_PUBLIC_APP_URL`

Google and Microsoft Entra use OpenID Connect code flow with state, nonce and PKCE. LinkedIn uses established OAuth 2.0 code flow with state and PKCE; nonce is not applicable unless a validated OIDC ID token is returned.

External identities are matched only by `(provider, providerSubject)`. A matching email never links or overwrites an existing local or external account. New external users are `PENDING`; existing identities preserve their existing status and `authVersion`. External callback results may issue API tokens only after an active account and application access pass.

## Email verification and password recovery

NexaService endpoints:

- `POST /api/auth/verify-email`
- `POST /api/auth/verify-email/resend`
- `POST /api/auth/forgot-password`
- `POST /api/auth/reset-password`

Raw verification/reset tokens are 32 random bytes encoded as 64-character lowercase hex strings. Database records store SHA-256 hex hashes and remain single-use. Password reset expiry is 15 minutes; `PASSWORD_RESET` rows replace any existing reset row for the email.

Password reset updates bcrypt cost-12 hashes, increments `AuthVersion`, revokes active refresh tokens and writes `PASSWORD_RESET` audit data in one transaction. Email verification sets `EmailVerified`, removes the consumed token and writes `EMAIL_VERIFIED` audit data.

Forgot-password and resend-verification use generic success responses to prevent account enumeration. Recovery endpoints use a fixed-window limiter of five requests per 15 minutes.

SMTP settings are environment/configuration backed:

- `SMTP_HOST`, `SMTP_PORT`, `SMTP_ENABLE_SSL`, `SMTP_USER`, `SMTP_PASS`, `SMTP_FROM`
- Public links use `PUBLIC_ORIGIN`, `NEXT_PUBLIC_APP_URL`, or the request origin.

No real email is sent by automated tests.

## Centralized RBAC compatibility

NexaService exposes centralized role and permission operations:

- `GET /api/auth/roles`
- `GET /api/auth/users/{userId}/roles`
- `GET /api/auth/users/{userId}/permissions`
- `POST /api/auth/users/{userId}/roles`
- `DELETE /api/auth/users/{userId}/roles/{assignmentId}`
- `POST /api/auth/roles/{roleId}/permissions/{permissionId}`
- `DELETE /api/auth/roles/{roleId}/permissions/{permissionId}`

Existing `Role`, `Permission`, `RolePermission`, `UserRole` and `UserRoleAssignment` tables remain authoritative. Platform, tenant and application assignments preserve existing scope fields and target isolation. Legacy roles remain readable and effective alongside scope-aware assignments. Subscription assignments remain disabled.

Assignment and permission changes increment `authVersion` for affected users and write `ROLE_ASSIGNED`, `ROLE_REVOKED`, `ROLE_PERMISSION_ASSIGNED` or `ROLE_PERMISSION_REVOKED` audit entries. Bearer tokens require a matching current `authVersion`.

ASP.NET policy requirements map permission claim codes for protected operations. Effective resolution denies inactive users and invalid scope combinations by default.

## Profile and account management compatibility

NexaService account endpoints:

- `GET /api/auth/me`
- `PATCH /api/auth/me`
- `POST /api/auth/me/change-password`
- `POST /api/auth/me/change-email`
- `GET /api/auth/users/search`
- `PATCH /api/auth/users/{userId}/status`

Self-service operations derive the user ID from the authenticated bearer `sub` claim. Supported profile fields are `firstName`, `lastName`, `displayName` and `profileImageUrl`; the existing schema does not contain phone or preferences fields. Profile responses include external identity metadata without provider subjects or tokens, effective roles and permissions.

Password change verifies the current bcrypt hash, uses bcrypt cost 12 for the replacement, increments `authVersion`, revokes active refresh tokens and writes `PASSWORD_CHANGED` audit data.

Email change creates a SHA-256-hashed, 15-minute verification row and never updates the email until that token is consumed. The existing verification workflow must preserve the old/new-email mapping for secure completion; no live email delivery occurs in tests.

Administrative search is restricted to `USER_VIEW`; account status changes require `USER_DISABLE` and reject self-status changes. Profile updates cannot alter status, roles or permissions.

## Centralized security auditing

NexaService writes security events to the existing `nexa_auth.AuditLog` table through an Application audit contract and EF Infrastructure service. Operational request logs remain separate and contain only method, path, status and correlation ID.

Captured events include registration, credential success/failure, external authentication, logout, token issue/refresh/revoke/reuse, password reset/change, email verification/change, role assignment/revocation, role-permission changes, profile updates, account status changes and access denial. Existing event names and metadata conventions remain preserved.

Each audit entry includes actor and target IDs where applicable, application/tenant context in metadata, UTC timestamp, IP/user-agent context, outcome and correlation ID. Passwords, hashes, tokens, secrets and sensitive payloads are excluded.

Audit search is available at `GET /api/auth/audit/search` and requires `AUDIT_VIEW`. Tenant/application filters are limited to effective tenant/application assignments; platform actors may omit target scopes.

Forwarded IP handling trusts only loopback Docker networks by default. Approved reverse-proxy IP addresses must be configured with `TRUSTED_PROXY_IPS`; arbitrary `X-Forwarded-For` values are not trusted.

Retention remains database-policy and operational-administration controlled. This task does not create retention jobs or delete audit records. Critical audit write failures propagate and must not be silently discarded. Audit rows have no update/delete API.

## Rollout

1. Characterize API contracts and token compatibility.
2. Implement read/write use cases behind existing Next.js compatibility paths.
3. Run shadow and parity tests while Next.js remains active.
4. Move traffic only after security and data-integrity approval.
5. Remove Next.js auth code only after explicit approval.

No custom cryptography or OAuth/OIDC protocol implementation is introduced in NexaService; use maintained provider libraries and secret-backed configuration.
