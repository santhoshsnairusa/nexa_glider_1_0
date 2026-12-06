# Deployment and Rollback Checklist

## Before deployment

- Set `JWT_PRIVATE_KEY` with at least 32 bytes.
- Set separate Auth and Apps PostgreSQL URLs.
- Set public callback origin and Cloudflare proxy IPs.
- Set provider client IDs/secrets for enabled providers.
- Set SMTP host, port, TLS, credentials and sender.
- Persist the `nexa-service-dataprotection` volume.
- Confirm no secrets are committed to source or baked into images.

## Container verification

- Build succeeds: `docker compose build nexa-service-api`.
- Container starts: `docker compose up -d nexa-service-api`.
- `/health` returns 200.
- `/health/ready` returns 200.
- Existing database schemas remain unchanged.

## Rollback

1. Stop or scale NexaService traffic away.
2. Restore frontend routes to NexaAuth/Next.js.
3. Keep NexaService container stopped; do not delete database data or volumes.
4. Restore prior environment variables and public URLs.
5. Verify NextAuth, password reset, registration and existing refresh flows.
