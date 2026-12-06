# NexaService Authentication Implementation Prompts

## AUTH-001 - Authentication Inventory and Entity Mapping

Read `AGENTS.md`, `AI-STATUS.md` and the relevant architecture/database specifications.

Inspect the existing `nexa_auth` authentication implementation. Create an authentication inventory covering API contracts, credential login, external identity providers, JWTs, refresh tokens, password recovery, users, roles, permissions, sessions and PostgreSQL mappings. Verify existing entity mappings and password/token formats.

Implementation constraints:

- Implement or complete Auth domain entities and EF Core configurations where required.
- Preserve existing database tables, columns, identifiers and records.
- Document the authentication migration strategy.
- Create the AUTH-002 through AUTH-010 implementation task specifications with acceptance criteria.
- Do not execute migrations or modify production data.
- Do not implement login or registration behavior.
- Do not remove existing Next.js authentication.
- Build and execute applicable tests.
- Update `AI-STATUS.md`.

Stop after AUTH-001.

## AUTH-002 - User Registration and Validation

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-002 specification.

Verify AUTH-001 completion. Implement local user registration in NexaService.

Requirements:

- Implement `POST /api/auth/register` in `AuthController`.
- Preserve existing registration fields and response contracts.
- Normalize email addresses.
- Require first name, last name, display name, email and a password of at least 8 characters.
- Preserve the existing `ACTIVE` account status, `NEX-IDENTITY` application access and `USER` role behavior.
- Preserve existing `NEX-` user-number generation.
- Use bcrypt cost 10 for registration compatibility.
- Prevent duplicate registration and handle concurrent inserts safely.
- Create the user, role, application access and audit records transactionally.
- Keep business logic in Application/Domain and persistence/password hashing in Infrastructure.
- Do not expose sensitive data or implement login, JWT or refresh tokens.
- Do not change the schema or production data.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-002.

## AUTH-003 - Login and Credential Validation

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-003 specification.

Verify AUTH-002 completion. Implement credential login validation.

Requirements:

- Implement `POST /api/auth/login` in `AuthController`.
- Normalize email consistently with registration.
- Verify bcrypt password hashes using existing account rules.
- Accept only `ACTIVE` accounts; return a generic invalid-credentials response for missing, wrong-password and inactive accounts.
- Preserve `authVersion` compatibility.
- Update `LastLoginAt` only after successful validation.
- Record successful and failed login audit events without passwords or tokens.
- Do not implement JWT issuance or refresh tokens yet.
- Do not change schemas or production data.
- Reuse existing `AuthDbContext` and domain entities.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-003.

## AUTH-004 - JWT and Refresh-Token Management

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-004 specification.

Verify AUTH-003 completion. Integrate successful login with application access tokens and implement refresh-token lifecycle management.

Requirements:

- Preserve HS256 JWT issuer, audience, claims and a 60-minute default lifetime.
- Preserve claims: `sub`, `userNumber`, `applicationId`, `applicationCode`, `roles`, `permissions` and `authVersion`.
- Configure signing key, issuer, audience and lifetimes through environment or strongly typed settings.
- Implement token signature, issuer, audience, expiration and account-status validation.
- Store only bcrypt-hashed refresh tokens.
- Implement secure refresh-token generation, rotation and revocation.
- Detect reuse and revoke the affected user/application token family.
- Prevent concurrent refresh bypass using transactional row locking.
- Implement logout and session invalidation.
- Configure ASP.NET Core bearer authentication and policy authorization middleware.
- Keep Auth.js cookies separate from API bearer JWTs.
- Do not implement external OAuth providers yet.
- Do not modify production data or execute migrations.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-004.

## AUTH-005 - External Authentication Providers

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-005 specification.

Verify AUTH-004 completion. Implement Google, Microsoft Entra ID and LinkedIn authentication.

Requirements:

- Use ASP.NET OpenID Connect/OAuth handlers with PKCE where applicable.
- Preserve provider names: `google`, `microsoft-entra-id` and `linkedin`.
- Preserve existing external identity uniqueness on `(provider, providerSubject)`.
- Support existing external identities and create PENDING users for new external identities.
- Never link accounts solely by matching email address.
- Reject account collisions explicitly.
- Preserve status, roles and `authVersion` behavior.
- Validate provider subject, issuer, audience, state, nonce and PKCE configuration.
- Integrate external login with AUTH-004 token issuance after application authorization succeeds.
- Configure credentials through `AUTH_GOOGLE_ID`, `AUTH_GOOGLE_SECRET`, `AUTH_MICROSOFT_ENTRA_ID_ID`, `AUTH_MICROSOFT_ENTRA_ID_SECRET`, `AUTH_MICROSOFT_ENTRA_ID_ISSUER`, `AUTH_LINKEDIN_ID` and `AUTH_LINKEDIN_SECRET`.
- Preserve callback names under `/api/auth/callback/{provider}` and NexaService public origins.
- Mock providers in automated tests; do not perform live OAuth calls or create live users.
- Do not remove existing Auth.js functionality or change callback URLs without approval.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-005.

## AUTH-006 - Email Verification and Password Recovery

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-006 specification.

Verify AUTH-005 completion. Implement email verification and password recovery.

Requirements:

- Implement:
  - `POST /api/auth/verify-email`
  - `POST /api/auth/verify-email/resend`
  - `POST /api/auth/forgot-password`
  - `POST /api/auth/reset-password`
- Generate cryptographically secure single-use 32-byte hex tokens.
- Store only SHA-256 token hashes in `VerificationToken`.
- Preserve 15-minute reset/verification expiry.
- Enforce bcrypt cost 12 for password reset.
- Consume verification/reset tokens transactionally and prevent reuse.
- Increment `authVersion` and revoke active refresh tokens after password reset.
- Return generic success responses for forgot-password and resend-verification to prevent enumeration.
- Apply fixed-window rate limiting to verification/recovery requests.
- Use environment-configured SMTP settings and configured public URLs for links.
- Mock email delivery during tests.
- Record verification/reset audit events.
- Do not log passwords or raw verification/reset tokens.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-006.

## AUTH-007 - Centralized Roles, Permissions and RBAC

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-007 specification.

Verify AUTH-006 completion. Implement centralized RBAC in NexaService.

Requirements:

- Inspect existing `Role`, `Permission`, `RolePermission`, `UserRole` and `UserRoleAssignment` mappings.
- Implement role and permission listing.
- Implement role assignment and revocation.
- Implement role-permission assignment and revocation.
- Support platform, tenant and application scope.
- Do not implement subscription scope assignments.
- Support multiple roles and effective permission resolution.
- Implement ASP.NET policy requirements based on permission claim codes.
- Validate tenant and application targets against active memberships/access.
- Prevent privilege escalation and enforce least privilege.
- Increment `authVersion` after role or permission changes affecting assigned users.
- Write role and role-permission audit events transactionally.
- Preserve existing role codes and identifiers.
- Do not create duplicate tables or modify production data.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-007.

## AUTH-008 - User Profile and Account Management

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-008 specification.

Verify AUTH-007 completion. Implement profile and account management.

Requirements:

- Implement:
  - `GET /api/auth/me`
  - `PATCH /api/auth/me`
  - `POST /api/auth/me/change-password`
  - `POST /api/auth/me/change-email`
  - `GET /api/auth/users/search`
  - `PATCH /api/auth/users/{userId}/status`
- Derive the self-service user ID from the authenticated `sub` claim.
- Support existing schema fields: first name, last name, display name and profile image URL.
- Do not expose phone or preferences fields unless those fields exist in an approved schema.
- Verify the current password before password change.
- Use bcrypt cost 12 for password changes.
- Increment `authVersion` and revoke refresh tokens after password or status changes.
- Implement secure email-change verification requests and prevent duplicate email use.
- Return external identities without provider subjects or provider tokens.
- Restrict searches to `USER_VIEW` and account status changes to `USER_DISABLE`.
- Reject self-status changes.
- Prevent profile updates from changing status or roles.
- Record profile and account security audit events.
- Do not modify production data or execute migrations.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-008.

## AUTH-009 - Centralized Security Auditing

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-009 specification.

Verify AUTH-008 completion. Implement centralized security auditing.

Requirements:

- Reuse the existing `AuditLog` table and mappings.
- Define reusable audit contracts in Application.
- Implement EF audit persistence in Infrastructure.
- Integrate auditing with authentication, registration, tokens, logout, external login, password recovery, account changes and RBAC operations.
- Capture actor ID, target ID, application ID, tenant ID where applicable, event type, action, outcome, UTC timestamp and correlation ID.
- Capture trusted client IP and user-agent values without exposing sensitive payloads.
- Implement `GET /api/auth/audit/search` with search, filter and pagination.
- Require `AUDIT_VIEW`.
- Enforce tenant/application audit isolation.
- Never record passwords, hashes, access/refresh/verification tokens or secrets.
- Sanitize metadata and reject secret-like keys.
- Add ASP.NET structured operational logging with correlation IDs.
- Configure trusted proxy IP handling for Cloudflare and Docker.
- Define retention and critical audit-write failure handling.
- Do not create another audit table or update/delete audit records.
- Do not modify production data.

Build, test and update `AI-STATUS.md`.

Stop after AUTH-009.

## AUTH-010 - Comprehensive Auth Validation

Read `AGENTS.md`, `AI-STATUS.md`, `auth-migration-strategy.md` and the AUTH-010 specification.

Verify completion of AUTH-001 through AUTH-009.

Requirements:

- Compare NexaAuth Next.js Auth endpoints against NexaService endpoints.
- Build and run unit, integration, architecture and security tests.
- Validate registration, login, tokens, refresh, logout, OAuth, recovery, RBAC, profile, auditing and status management.
- Perform dependency vulnerability scanning and identify unresolved security findings.
- Inspect Clean Architecture boundaries, DI, naming, async usage and cancellation tokens.
- Verify AuthDbContext mappings against PostgreSQL without migrations or live mutation writes.
- Use an isolated database for write testing when available.
- Measure only actual response-time baselines; do not claim unmeasured performance improvements.
- Build Docker/NexaService container, verify `/health` and `/health/ready`, and persist Data Protection keys.
- Verify environment variables, public URLs, Cloudflare proxy configuration and OAuth callbacks.
- Produce:
  - API compatibility matrix
  - Authentication test report
  - Security validation report
  - Database validation report
  - Frontend migration guide
  - Deployment and rollback checklist
- Clearly distinguish live and mocked provider tests.
- Do not deploy to production or remove existing Next.js authentication.
- Do not execute migrations or modify production data.
- Fix only confirmed Auth-module defects.

Acceptance criteria:

- Solution builds successfully.
- Applicable tests pass.
- No unresolved critical or high-severity dependency findings.
- Live external dependencies and gaps are documented.
- Docker and health readiness are verified.
- Frontend migration and rollback instructions are prepared.
- `AI-STATUS.md` is updated.

Stop after AUTH-010. Do not begin Apps module implementation.
