# Migration Plan

## Authority decisions

- Authentication, identity, password recovery, users, roles and user application access: NexaAuth compatibility authority, migrated first.
- Catalog, packages, subscriptions, allocations and entitlement validation: nex_app_manager compatibility authority, migrated independently.
- NexaService becomes the facade and future single authority only after both modules are contract-tested and the Application identity mapping is approved.

## Rollout sequence

1. Characterize existing behavior and add contract tests.
2. Resolve application and tenant cross-references without changing identifiers.
3. Scaffold the solution and add architecture tests.
4. Implement read-compatible Auth operations and token compatibility.
5. Implement Apps operations and subscription validation.
6. Proxy existing frontend calls to NexaService, retaining Next.js endpoints as fallback.
7. Verify parity, security and database reads/writes in staging.
8. Remove obsolete Next.js backend code only after explicit approval.

## Compatibility rules

- Preserve UUID values and Nexa user numbers.
- Preserve bcrypt password and refresh-token verification semantics.
- Preserve existing JWT claims and issuer/audience compatibility unless a controlled version change is approved.
- Preserve existing reset-token SHA-256 storage semantics.
- Return existing status codes and payload fields or document and version intentional changes.
- No destructive migration or data rewrite in this phase.
