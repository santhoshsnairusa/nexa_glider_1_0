# Security Validation Report

## Passed validations

- Password hashes remain bcrypt-compatible; reset password uses bcrypt cost 12 and registration/refresh use cost 10.
- Refresh rows store bcrypt hashes and not raw refresh values.
- Verification/reset values are SHA-256 hashed.
- JWT issuer, audience, signature, lifetime and current authVersion are validated.
- Refresh reuse revokes the affected user/application family.
- Email matching cannot link external identities automatically.
- Account status must be ACTIVE for credential login and token refresh.
- Subscription scope assignments are rejected.
- Tenant/application role assignment and revocation enforce target scope.
- Audit metadata blocks password, token, secret, cookie and authorization keys.
- Audit search requires `AUDIT_VIEW` and tenant/application scope filtering.
- NuGet dependencies report no known vulnerable packages.

## Residual findings

- Live OAuth provider state/nonce/PKCE behavior requires live provider credentials and callback hosts.
- Live Cloudflare proxy IP ranges are not configured in `TRUSTED_PROXY_IPS`.
- Email-change completion lacks old/new-email mapping in the existing schema; implementation is pending approval.
- Persisted failed-login counters do not exist; status-based lockout remains the existing mechanism.
- SMTP credentials and public callback URLs remain deployment configuration dependencies.
- Data Protection keys are persisted by volume, but key encryption at rest should be configured by the deployment secret platform.

## Retention and failure policy

- Audit records have no update/delete API.
- Retention requires a separately approved database/operations policy.
- Critical audit write failures propagate and are not silently discarded.
- Operational request logs contain method, path, status and correlation ID only.
