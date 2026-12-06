# NexaNotify Architecture, Contracts & Implementation Plan

## 1. Glider Convention Inspection & Structure Mapping

Nexa Glider 1.0 uses:
- **Backend**: `.NET 10` (`net10.0`), ASP.NET Core, EF Core `10.0.0`, Npgsql `10.0.0`, Central Package Management (`Directory.Packages.props`), `.slnx` solution format, Clean Architecture (`Api -> Application -> Domain`; `Infrastructure` implements Application/Domain contracts), and xUnit (`UnitTests`, `IntegrationTests`, `ArchitectureTests`).
- **Frontend**: React `19.3`, TypeScript `~7.0`, Vite `8.4`, MUI `9.6`, React Router `7.18`, TanStack Query `5.108`, Axios `1.21`, Vitest `5.1`, `oxlint`, and Nginx `1.27` with `40-runtime-config.sh` generating `runtime-config.js` at container startup for domain-root and subpath deployments without image rebuilds.
- **Database**: Shared PostgreSQL container (`nexa-db`, port `5433`) with strict per-module schemas (`nexa_auth`, `nexa_app_manager`).
- **Authentication**: NexaAuth (`nexa_service_api`) issues HS256 user JWTs (`iss=nexaware-identity`, `aud=nexaware-apps`, claims: `sub`, `userNumber`, `applicationId`, `applicationCode`, `authVersion`, `roles`, `permissions`). **Verified finding:** NexaAuth does not yet provide OAuth2 `client_credentials` or machine-to-machine token issuance.

### Directory & Naming Mapping (`nexa_notification_app`)

- Root solution folder: `nexa_notification_app/`
- Backend root (corrected from `nexa_novify_api` → `nexa_notify_api`): `nexa_notification_app/nexa_notify_api/`
  - `NexaNotify.slnx` + `Directory.Packages.props`
  - `src/NexaNotify.Domain` — Entities, value objects, enums, domain constants (zero external dependencies)
  - `src/NexaNotify.Application` — Use cases/services, JSON Schema validator, condition evaluator, template renderer, HMAC webhook signer, SSRF destination validator, future connector/billing interfaces
  - `src/NexaNotify.Infrastructure` — EF Core `NotifyDbContext` (`nexa_notify` schema only), repositories, SMTP email adapter, signed webhook HTTP dispatcher, API key hasher, server-side secret protector
  - `src/NexaNotify.Api` — Thin REST controllers, OpenAPI (`/openapi/v1.json`) + Swagger UI (`/swagger`), SignalR `NotificationHub` (`/hubs/notifications`), JWT + scoped API key authentication, internal realtime dispatch endpoint
  - `src/NexaNotify.Worker` — Separate worker project (`BackgroundService` host) executing `OutboxProcessor` and `DeliveryJobWorker`
  - `src/NexaNotify.UnitTests`, `src/NexaNotify.IntegrationTests`, `src/NexaNotify.ArchitectureTests`
- Frontend & React SDK root: `nexa_notification_app/nexa_notify_app/`
  - `src/core/` — Runtime config, subpath-safe URL resolver, DI composition root, in-memory token manager (never storing refresh tokens in browser storage), HTTP client
  - `src/sdk/` — Reusable React SignalR SDK (`NexaNotifyProvider`, `useNexaNotify`, single connection per session, authorized subscriptions, deduplication, reconnect resynchronization, cleanup)
  - `src/features/` — Overview, Applications, Events, Connections, Rules, Templates, Inbox/Preferences, Delivery Logs, Usage
- Database migration script (additive, isolated schema): `nexa_auth_db/add_nexa_notify.sql` (mirrored in `nexa_notification_app/nexa_notify_api/sql/add_nexa_notify.sql`)

### Container & Port Allocation (No Conflicts)

| Service | Container Name | Standard Compose Port | Local-Reuse Port |
|---|---|---|---|
| NexaNotify API | `nexa-notify-api` | `5090 -> 8080` | `5091 -> 8080` |
| NexaNotify Worker | `nexa-notify-worker` | internal only | internal only |
| NexaNotify UI | `nexa-notify-app` | `5176 -> 80` | `5186 -> 80` |

## 2. Authentication, Security & Boundary Contracts

1. **User Identity (NexaAuth reuse)**:
   - Validates HS256 JWTs signed with shared `JWT_PRIVATE_KEY`, `JWT_ISSUER`, `JWT_AUDIENCE`.
   - Enforces tenant scope (`X-Nexa-Tenant-Id` / route tenant validated against JWT claims or platform admin role) and role/permission policies server-side.
   - Browser UI keeps access tokens in memory only; never stores refresh tokens in `localStorage`/`sessionStorage` and never logs or places secrets/tokens in URLs (except SignalR WebSocket transport handshake token handled internally by SignalR client).
2. **Service / Producer / Consumer Auth (Scoped API Keys)**:
   - Issued per registered `NotifyApplication` + `TenantId` with explicit scopes (`events:publish`, `events:read`, `rules:read`, `webhooks:manage`).
   - Format: `nnk_<8-char-prefix>_<32-byte-random>`. Stored as SHA-256 hash + prefix; plaintext shown once at creation/rotation. Revocable and expirable.
3. **Webhook Security & SSRF Protection**:
   - Every destination URL is validated before save and before dispatch: HTTPS required in production (HTTP allowed only when explicitly enabled in Development for local integration testing); blocks loopback, private RFC1918, link-local (`169.254.0.0/16` metadata IPs), IPv6 ULA/link-local, non-HTTP(S) schemes, and DNS-resolved private IPs.
   - Deliveries are signed with HMAC-SHA256 over `{timestamp}.{rawBody}` in `X-Nexa-Signature: t=<unix>,v1=<hex>` plus `X-Nexa-Event-Id`, `X-Nexa-Delivery-Id`, `X-Nexa-Event-Type`.
   - Webhook signing secrets and SMTP passwords are encrypted at rest via server-side `ISecretProtector` (AES-256-GCM derived from `NOTIFY_SECRET_ENCRYPTION_KEY`) and masked in all API responses.
4. **Rule Engine Safety**:
   - Declarative condition evaluator only (`eq`, `neq`, `gt`, `gte`, `lt`, `lte`, `contains`, `startsWith`, `in`, `exists`) on JSON payload paths — **never executes JavaScript or dynamic code**.
   - Safe `{{variable}}` template renderer with HTML encoding for email bodies and plain-text rendering for inbox/toast.

## 3. Core REST & SignalR Contracts

- `GET /health` — Service & DB health check
- `GET /openapi/v1.json` & `/swagger` — OpenAPI 3 specification & interactive docs
- `GET/POST/PATCH /api/v1/applications` & `POST /api/v1/applications/{id}/credentials` & `DELETE /api/v1/applications/{id}/credentials/{credId}` — Application registration & scoped API keys
- `GET/POST/PATCH /api/v1/events/catalog` — Versioned event definitions with JSON payload schemas
- `POST /api/v1/events/publish` — Producer event ingestion (JWT or `events:publish` API key), schema validation, `idempotencyKey` deduplication, transactional `published_events` + `outbox_events` persistence
- `GET/POST/PATCH /api/v1/connections` — Webhook & SMTP connections + read-only Coming Soon catalog (`GMAIL`, `MICROSOFT_MAIL`, `IMAP`, `MOBILE_PUSH`, `SMS`, `PAGER`)
- `GET/POST/PATCH /api/v1/rules` & `POST /api/v1/rules/{id}/test` — Generic rules (`Event -> Conditions -> Targets -> Actions`), Draft/Active/Paused lifecycle, dry-run sample-event testing & preview
- `GET/POST/PATCH /api/v1/templates` & `POST /api/v1/templates/preview` — Reusable templates with live variable preview
- `GET /api/v1/inbox`, `POST /api/v1/inbox/{id}/read`, `POST /api/v1/inbox/{id}/acknowledge`, `POST /api/v1/inbox/read-all`, `GET /api/v1/inbox/sync?since=...` — Durable user notification inbox & reconnect resync
- `GET/PUT /api/v1/preferences` — Per-user, per-tenant channel preferences & quiet hours (timezone, start/end HH:mm, mute categories)
- `GET /api/v1/deliveries`, `POST /api/v1/deliveries/{id}/retry`, `GET /api/v1/audit`, `GET /api/v1/usage` — Delivery monitoring, failed-delivery review/manual retry, audit trail, usage/quota metrics
- SignalR Hub: `/hubs/notifications` — `SubscribeTenant`, `SubscribePage`, `SubscribeComponent`, `SubscribeResource`, `Unsubscribe*`; server pushes `ReceiveNotification` (`INBOX`, `TOAST`, `BADGE_INVALIDATE`, `DATA_INVALIDATE`, `UPDATE_PROMPT`)

## 4. Implementation Task Checklist

1. **Architecture & Schema**: Document conventions/contracts; author additive `nexa_notify` PostgreSQL DDL (`add_nexa_notify.sql`).
2. **Backend Core (Vertical Slice)**: Build `NexaNotify.Domain`, `NexaNotify.Application`, `NexaNotify.Infrastructure`, `NexaNotify.Api`, and `NexaNotify.Worker` with transactional outbox, rule engine, durable inbox, SignalR dispatch, signed webhooks, SMTP email adapter, and deferred connector/billing interfaces.
3. **Frontend & React SDK**: Build `nexa_notify_app` with runtime config/subpath URL resolver, `NexaNotifyProvider`/`useNexaNotify` SignalR SDK, and all 9 administration/customer screens.
4. **Deployment, Docs & Help**: Update `docker-compose*.yml`, `.env.example`, `.env.server.example`, `nexa_help_app` registry + topics, API/SDK & setup guides, and `AI-STATUS.md`.
5. **Verification**: Run .NET unit/integration/architecture tests, Vitest unit/SDK/UI tests, lint, production builds, and browser verification.
