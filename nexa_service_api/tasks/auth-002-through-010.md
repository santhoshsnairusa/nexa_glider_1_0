# AUTH-002 through AUTH-010

## AUTH-002 - Local credential identity repository

Acceptance: Read and verify existing bcrypt hashes using the existing cost and status rules; no password mutation or schema change.

## AUTH-003 - Registration compatibility use case

Acceptance: Characterize the existing Next.js registration contract and preserve IDs, user numbers, default user type and audit behavior.

## AUTH-004 - Login compatibility use case

Acceptance: Preserve active-user checks, bcrypt verification, last-login updates, Auth.js session claims and invalid-credential responses.

## AUTH-005 - Session and auth-version validation

Acceptance: Preserve JWT session claims, PENDING/ACTIVE behavior and `authVersion` invalidation.

## AUTH-006 - Application access token issuance

Acceptance: Preserve HS256 issuer/audience/claims/expiry and legacy plus scope-aware role/permission resolution.

## AUTH-007 - Refresh-token issuance and rotation

Acceptance: Preserve bcrypt-hashed refresh tokens, rotation IDs, expiry, reuse detection and family revocation.

## AUTH-008 - Password recovery compatibility

Acceptance: Preserve SHA-256 verification storage, 15-minute expiry, bcrypt cost-12 reset, auth-version bump and refresh-token revocation.

## AUTH-009 - External identity provider integration

Acceptance: Preserve Google, Microsoft Entra ID and LinkedIn mappings, `(provider, providerSubject)` uniqueness and email-collision rejection.

## AUTH-010 - Logout and migration verification

Acceptance: Preserve logout/session and token revocation behavior, proxy existing Next.js routes safely, and pass security, integration and architecture tests before removing Next.js code.
