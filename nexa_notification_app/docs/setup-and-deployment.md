# NexaNotify Setup & Deployment Guide

## 1. Database Schema (Additive & Isolated)

NexaNotify uses its own PostgreSQL schema (`nexa_notify`) inside the shared `nexa-db` instance without modifying `nexa_auth` or `nexa_app_manager`.

Apply the idempotent DDL script (after operator review/approval):

```powershell
cmd /c "docker exec -i nexa-db psql -U nexp_admin -d nexaware -v ON_ERROR_STOP=1 --single-transaction < nexa_auth_db\add_nexa_notify.sql"
```

## 2. Environment Variables

Configure in root `.env` (see `.env.example` and `.env.server.example`):
- `NOTIFY_API_ORIGIN` (e.g. `http://localhost:5090` / `https://notify-api.example.com`)
- `NOTIFY_UI_ORIGIN` (e.g. `http://localhost:5176` / `https://notify.example.com`)
- `NOTIFY_BASE_PATH` (`/` or subpath e.g. `/notify`)
- `NOTIFY_SECRET_ENCRYPTION_KEY` (server-side AES-256-GCM key for webhook secrets & SMTP passwords)
- `NOTIFY_INTERNAL_DISPATCH_KEY` (shared internal key between `nexa-notify-worker` and `nexa-notify-api`)
- Optional SMTP defaults: `SMTP_HOST`, `SMTP_PORT`, `SMTP_ENABLE_SSL`, `SMTP_USER`, `SMTP_PASS`, `SMTP_FROM`

## 3. Production Subpath Deployment

`nexa-notify-app` builds with `base: './'` and writes `runtime-config.js` at container startup via `40-runtime-config.sh`. To host at `https://portal.example.com/notify/`:
- Set `RUNTIME_ENV=production`
- Set `APP_BASE_URL=https://portal.example.com/notify/`
- Set `APP_BASE_PATH=/notify`
- Set `NOTIFY_API_BASE_URL=https://api.example.com/notify/`
- Set `NOTIFY_SIGNALR_URL=https://api.example.com/notify/hubs/notifications`
- No Docker image rebuild is required. Localhost and plain HTTP URLs are rejected when `RUNTIME_ENV=production`.
