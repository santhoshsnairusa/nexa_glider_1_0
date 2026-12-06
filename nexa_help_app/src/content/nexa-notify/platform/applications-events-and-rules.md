---
projectCode: nexa-notify
moduleCode: platform
topicSlug: applications-events-and-rules
title: Applications, Event Catalog & Declarative Rules
summary: Register producer/consumer applications, issue scoped API keys, define versioned JSON event schemas, and configure Event -> Conditions -> Targets -> Actions rules.
roles:
  - PLATFORM_SUPER_ADMIN
  - TENANT_ADMIN
  - DEVELOPER
tags:
  - nexa-notify
  - events
  - rules
  - api-keys
  - schemas
contentVersion: 1.0.0
updatedAt: 2026-12-05
relatedTopics:
  - nexa-notify/delivery/inbox-signalr-and-webhooks
---

# Applications, Event Catalog & Declarative Rules

**NexaNotify** provides multi-tenant event ingestion and declarative notification orchestration isolated in the `nexa_notify` PostgreSQL schema.

## 1. Applications & Scoped Credentials

- Register each producer or consumer application with its UI capabilities (**pages**, **components**, and **resources**).
- Because NexaAuth currently provides user identity JWTs without OAuth2 `client_credentials`, external services authenticate with revocable, scoped API keys (`X-Nexa-Api-Key: nnk_<prefix>_<secret>`).
- Supported scopes: `events:publish`, `events:read`, `rules:read`, `webhooks:manage`. Plaintext keys are displayed once at creation and stored as SHA-256 hashes.

## 2. Versioned Event Catalog

- Define versioned event types (for example `invoice.overdue` `v1.0`) with JSON payload schemas (`type`, `required`, `properties`, `enum`, `minLength`, `minimum`/`maximum`).
- Publishing an event (`POST /api/v1/events/publish`) validates the payload against the schema, deduplicates using `idempotencyKey`, and transactionally writes both `published_events` and `outbox_events`.

## 3. Generic Rule Engine (No Arbitrary JavaScript)

- Rules follow **Event → Conditions → Targets → Actions** with `DRAFT`, `ACTIVE`, and `PAUSED` states.
- Supported declarative operators: `eq`, `neq`, `gt`, `gte`, `lt`, `lte`, `contains`, `startsWith`, `in`, `exists`.
- Targets: `USER`, `ROLE`, `PAGE`, `COMPONENT`, `RESOURCE`, `INTEGRATION`.
- Actions: `INBOX`, `EMAIL`, `TOAST`, `BADGE_INVALIDATE`, `DATA_INVALIDATE`, `UPDATE_PROMPT`, `WEBHOOK`.
## 4. Built-In Integration: Nexa Apps Manager Sales Requests

- `nexa_auth_db/seed_nexa_notify_app_manager.sql` registers application `NEXA_APP_MANAGER`, event `sales_request.submitted` (`v1.0`, category `SALES`), templates (`SALES_REQUEST_SUBMITTED`, `SALES_REQUEST_SUBMITTED_EMAIL`), an **ACTIVE** rule for real-time admin toast alerts and Sales Requests queue refresh (`TOAST`, `DATA_INVALIDATE`, `BADGE_INVALIDATE`), and a **DRAFT** email alert rule.
- To activate live publishing from `nexa_service_api`: issue an `events:publish` API key for `NEXA_APP_MANAGER` in NexaNotify (**Applications → API Keys**), set `NOTIFY_APP_MANAGER_API_KEY` in `.env`, and restart `nexa-service-api`.
- Signed-in Platform Admins in `nexa_manager_app` automatically subscribe to `page:sales-requests` and `component:sales-requests-table` via `NOTIFY_SIGNALR_URL` to receive live toast alerts, unread badges, and automatic list refreshes.
- A standalone configuration & setup guide is also served directly inside NexaNotify UI at `<NOTIFY_UI_ORIGIN>/help.html` (linked from the sign-in screen and top bar as **Setup Guide**).
