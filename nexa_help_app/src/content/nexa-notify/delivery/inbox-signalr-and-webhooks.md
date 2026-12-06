---
projectCode: nexa-notify
moduleCode: delivery
topicSlug: inbox-signalr-and-webhooks
title: Durable Inbox, React SignalR SDK & Signed Webhooks
summary: Understand durable delivery jobs, bounded retries, quiet hours, React SignalR single-connection resync, signed webhooks, and deferred connectors.
roles:
  - PLATFORM_SUPER_ADMIN
  - TENANT_ADMIN
  - USER
  - DEVELOPER
tags:
  - nexa-notify
  - signalr
  - webhooks
  - inbox
  - retries
  - quiet-hours
contentVersion: 1.0.0
updatedAt: 2026-12-05
relatedTopics:
  - nexa-notify/platform/applications-events-and-rules
---

# Durable Inbox, React SignalR SDK & Signed Webhooks

## 1. Asynchronous Outbox & Delivery Worker

- `nexa-notify-worker` polls `outbox_events` and `delivery_jobs` independently of API requests.
- Each delivery job carries a deterministic `idempotencyKey`, bounded exponential-backoff retries (`PENDING → RETRYING → FAILED`), and manual admin retry (`POST /api/v1/deliveries/{id}/retry`).

## 2. Durable Inbox & Quiet Hours

- SignalR (`/hubs/notifications`) is a **live delivery channel**, never durable storage.
- `INBOX` notifications are persisted to `nexa_notify.inbox_notifications` before live dispatch so offline users recover missed items via `GET /api/v1/inbox/sync?since=...`.
- Quiet hours suppress interruptive `EMAIL` and `TOAST` deliveries while preserving durable inbox entries silently.

## 3. React SDK (`NexaNotifyProvider`)

- Maintains **one SignalR connection per session**, manages reference-counted `page`, `component`, and `resource` subscriptions, deduplicates incoming notifications, and automatically resynchronizes on reconnect.

## 4. Signed Webhooks & SSRF Prevention

- Webhook endpoints require HTTPS in production and block loopback, private RFC1918, cloud metadata (`169.254.169.254`), and internal hosts.
- Signing secrets are encrypted server-side with AES-256-GCM and deliveries are signed with `X-Nexa-Signature: t=<unix>,v1=<hmac-sha256-hex>`.

## 5. Deferred Integrations (Coming Soon)

- Connectors for **Gmail API**, **Microsoft 365 Mail**, **IMAP**, **Mobile Push**, **SMS**, and **Pager** plus quota/consent/credit/cost-reconciliation interfaces are registered as **Coming Soon** and never simulate successful delivery.
