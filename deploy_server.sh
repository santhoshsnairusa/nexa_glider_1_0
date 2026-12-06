#!/usr/bin/env bash
# Purpose: Pull base images, build, and start the server Compose stack.
# Requires a configured .env; does not initialize or migrate the database.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$ROOT_DIR"

if [[ ! -f .env ]]; then
  echo "Missing .env. Copy .env.example and configure production values first." >&2
  exit 1
fi

set -a
source .env
set +a

if [[ -z "${JWT_PRIVATE_KEY:-}" || "$JWT_PRIVATE_KEY" == "replace-with-a-secret-at-least-32-characters" ]]; then
  echo "JWT_PRIVATE_KEY must be configured in .env for server deployment." >&2
  exit 1
fi

if [[ "${NOTIFY_SECRET_ENCRYPTION_KEY:-}" == "replace-with-a-secret-at-least-32-characters" || "${NOTIFY_SECRET_ENCRYPTION_KEY:-}" == "replace-with-a-32-char-notify-secret-key" ]]; then
  echo "NOTIFY_SECRET_ENCRYPTION_KEY must be replaced for server deployment." >&2
  exit 1
fi

export ASPNETCORE_ENVIRONMENT="Production"
export RUNTIME_ENV="${RUNTIME_ENV:-production}"
: "${PUBLIC_ORIGIN:?Set PUBLIC_ORIGIN in .env to the public API URL}"
export AUTH_UI_ORIGIN="${AUTH_UI_ORIGIN:-http://localhost:5174}"
export MANAGER_UI_ORIGIN="${MANAGER_UI_ORIGIN:-http://localhost:5173}"
export HELP_UI_ORIGIN="${HELP_UI_ORIGIN:-http://localhost:5175}"
export NOTIFY_API_ORIGIN="${NOTIFY_API_ORIGIN:-http://localhost:5090}"
export NOTIFY_UI_ORIGIN="${NOTIFY_UI_ORIGIN:-http://localhost:5176}"
export NOTIFY_BASE_PATH="${NOTIFY_BASE_PATH:-/}"
export NOTIFY_API_PATH_BASE="${NOTIFY_API_PATH_BASE:-/}"
export ALLOWED_EMBED_ORIGINS="${ALLOWED_EMBED_ORIGINS:-}"

docker compose pull --ignore-buildable
docker compose up -d --build --remove-orphans

COMPLETED_AT="$(date '+%Y-%m-%d %H:%M:%S %Z')"

echo "Server deployment completed at ${COMPLETED_AT}."
echo "PUBLIC_ORIGIN=$PUBLIC_ORIGIN"
echo "AUTH_UI_ORIGIN=$AUTH_UI_ORIGIN"
echo "MANAGER_UI_ORIGIN=$MANAGER_UI_ORIGIN"
echo "HELP_UI_ORIGIN=$HELP_UI_ORIGIN"
echo "NOTIFY_API_ORIGIN=$NOTIFY_API_ORIGIN (path base: $NOTIFY_API_PATH_BASE)"
echo "NOTIFY_UI_ORIGIN=$NOTIFY_UI_ORIGIN (base path: $NOTIFY_BASE_PATH)"
echo "ALLOWED_EMBED_ORIGINS=${ALLOWED_EMBED_ORIGINS:-<none>}"
echo "Completed: ${COMPLETED_AT}"
echo "Database setup/migrations remain explicit: run additive scripts under nexa_auth_db/ (including seed_application_lookups.sql, add_subscriber_tenant_onboarding.sql, add_sales_requests.sql, and add_nexa_notify.sql) if not yet applied."
