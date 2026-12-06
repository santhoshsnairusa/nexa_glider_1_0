# Frontend Migration Guide

## Migration sequence

1. Keep NexaAuth Next.js routes active as fallback.
2. Configure frontend base URL to NexaService on a dedicated host or path.
3. Migrate registration calls to `POST /api/auth/register`.
4. Migrate credential login calls to `POST /api/auth/login`.
5. For application tokens, call `POST /api/auth/token` with bearer authentication and `applicationCode`.
6. Store refresh tokens in the existing secure storage contract; never put raw values in logs or telemetry.
7. Add 401/403 handling using NexaService success/data/error envelopes.
8. Migrate password/reset and verification calls after SMTP and public URLs are approved.
9. Keep NextAuth external callbacks active until live provider parity tests pass.
10. Roll back by routing frontend calls to NexaAuth Next.js endpoints.

## Session distinction

Auth.js cookies are not bearer JWT access tokens. Frontends must not copy Auth.js session cookies into `Authorization: Bearer` headers.

## Rollback

Restore the original Next.js API base URL and remove NexaService redirects. Existing database records and Next.js routes remain unchanged.
