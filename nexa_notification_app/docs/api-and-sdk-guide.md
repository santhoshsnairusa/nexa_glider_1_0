# NexaNotify REST API, Webhook & React SDK Guide

## 1. OpenAPI & Interactive Documentation

- OpenAPI 3 JSON specification: `GET <NOTIFY_API_BASE_URL>/openapi/v1.json`
- Interactive Swagger UI: `<NOTIFY_API_BASE_URL>/swagger`
- Health check: `GET <NOTIFY_API_BASE_URL>/health`

External systems do **not** require an SDK; every operation is available via standard JSON REST endpoints.

## 2. Authentication

- **User Sessions (UI, Inbox, Preferences, Admin CRUD, SignalR):** Reuse NexaAuth HS256 JWT (`Authorization: Bearer <accessToken>`). Tenant scope is passed in `X-Nexa-Tenant-Id` and verified against token claims/roles server-side.
- **Service-to-Service Producers/Consumers:** Issue a scoped API key under **Applications → API Keys** and send `X-Nexa-Api-Key: nnk_<prefix>_<secret>`.
  - Supported scopes: `events:publish`, `events:read`, `rules:read`, `webhooks:manage`.

## 3. Publishing an Event (REST Example)

```bash
curl -X POST "${NOTIFY_API_BASE_URL}/api/v1/events/publish" \
  -H "Content-Type: application/json" \
  -H "X-Nexa-Api-Key: nnk_ab12cd34_your_secret" \
  -d '{
    "eventType": "invoice.overdue",
    "version": "1.0",
    "idempotencyKey": "inv-2026-001-overdue-1",
    "payload": {
      "invoiceId": "INV-2026-001",
      "amount": 750,
      "recipientUserId": "user-42"
    }
  }'
```

- Returns `202 Accepted` on initial ingestion (`deduplicated: false`) and `200 OK` on duplicate `idempotencyKey` (`deduplicated: true`).
- Returns `400 Bad Request` (`SCHEMA_VALIDATION_FAILED`) if the payload violates the registered JSON schema.

## 4. Verifying Signed Webhook Deliveries

Every webhook delivery includes:
- `X-Nexa-Signature: t=<unix-seconds>,v1=<hmac-sha256-hex>`
- `X-Nexa-Event-Id`, `X-Nexa-Delivery-Id`, `X-Nexa-Event-Type`

Verify the signature by computing `HMAC-SHA256(secret, "${t}.${rawRequestBody}")` using constant-time comparison and rejecting timestamps older than 5 minutes.

## 5. React SDK (`NexaNotifyProvider` & `useNexaNotify`)

```tsx
import { NexaNotifyProvider, useNexaNotify, useNotifySubscription } from './sdk';

function InvoicesPage() {
  useNotifySubscription('page', 'invoices');
  useNotifySubscription('component', 'invoice-badge');
  const { status, unreadCount, onInvalidate } = useNexaNotify();

  // Refresh local query cache on BADGE_INVALIDATE / DATA_INVALIDATE events
  // ...
}
```

- Uses **one SignalR connection per session** (`/hubs/notifications`).
- Deduplicates messages by `deliveryJobId` / `inboxNotificationId`.
- Automatically resynchronizes missed durable inbox items via `GET /api/v1/inbox/sync?since=...` after reconnect.
- Automatically unsubscribes and closes cleanly on unmount/sign-out.
