#!/usr/bin/env bash
# Purpose: Deploy the local UI and API stack using the existing nexa-db container.
# Stops all running Docker containers, restarts nexa-db, seeds missing lookup values,
# and applies additive idempotent onboarding and sales-request schema scripts.
# Requires Docker, the existing database network, and initialized NexaAuth lookup tables.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$ROOT_DIR"

if [[ ! -f .env ]]; then
  cp .env.example .env
  echo "Created .env from .env.example."
fi

if ! docker inspect nexa-db >/dev/null 2>&1; then
  echo "Cannot find nexa-db. Start Docker and restore the existing database container before deploying." >&2
  exit 1
fi
running_containers="$(docker ps -q)"
echo "Stopping all running Docker containers..."
while IFS= read -r container_id; do
  if [[ -n "$container_id" ]]; then
    docker stop "$container_id"
  fi
done <<< "$running_containers"

if ! database_running="$(docker inspect -f '{{.State.Running}}' nexa-db 2>/dev/null)"; then
  echo "Cannot find nexa-db. Start Docker and restore the existing database container before deploying." >&2
  exit 1
fi
if [[ "$database_running" != "true" ]]; then
  echo "Starting the existing nexa-db container..."
  if ! docker start nexa-db >/dev/null; then
    echo "Failed to start nexa-db. Check Docker logs for details." >&2
    exit 1
  fi
fi
if [[ "$(docker inspect -f '{{.State.Running}}' nexa-db 2>/dev/null)" != "true" ]]; then
  echo "nexa-db stopped after starting. Check Docker logs for details." >&2
  exit 1
fi
export POSTGRES_USER="$(docker exec nexa-db printenv POSTGRES_USER)"
export POSTGRES_PASSWORD="$(docker exec nexa-db printenv POSTGRES_PASSWORD)"
export POSTGRES_DB="$(docker exec nexa-db printenv POSTGRES_DB)"
: "${POSTGRES_USER:?Missing database user}"
: "${POSTGRES_PASSWORD:?Missing database password}"
: "${POSTGRES_DB:?Missing database name}"
if ! docker exec nexa-db pg_isready -U "$POSTGRES_USER" -d "$POSTGRES_DB" -t 30 >/dev/null; then
  echo "PostgreSQL is not ready. Check the database logs and retry deployment." >&2
  exit 1
fi
echo "Seeding application lookup values..."
if ! docker exec -i nexa-db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/seed_application_lookups.sql"; then
  echo "Application lookup seeding failed. Ensure the NexaAuth lookup tables exist." >&2
  exit 1
fi
echo "Applying additive subscriber/tenant onboarding schema..."
if ! docker exec -i nexa-db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/add_subscriber_tenant_onboarding.sql"; then
  echo "Subscriber/tenant onboarding schema update failed." >&2
  exit 1
fi
echo "Applying additive sales requests schema..."
if ! docker exec -i nexa-db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/add_sales_requests.sql"; then
  echo "Sales requests schema update failed." >&2
  exit 1
fi
echo "Applying additive NexaNotify schema..."
if ! docker exec -i nexa-db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/add_nexa_notify.sql"; then
  echo "NexaNotify schema update failed." >&2
  exit 1
fi
echo "Seeding NexaNotify configuration for nexa_app_manager sales requests..."
if ! docker exec -i nexa-db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/seed_nexa_notify_app_manager.sql"; then
  echo "NexaNotify app_manager seed failed." >&2
  exit 1
fi
export POSTGRES_USER_URL="$(printf '%s' "$POSTGRES_USER" | od -An -tx1 | tr -d ' \n' | sed 's/../%&/g')"
export POSTGRES_PASSWORD_URL="$(printf '%s' "$POSTGRES_PASSWORD" | od -An -tx1 | tr -d ' \n' | sed 's/../%&/g')"
export POSTGRES_DB_URL="$(printf '%s' "$POSTGRES_DB" | od -An -tx1 | tr -d ' \n' | sed 's/../%&/g')"

docker compose -f docker-compose.local-reuse.yml up -d --build

COMPLETED_AT="$(date '+%Y-%m-%d %H:%M:%S %Z')"

echo "Local deployment completed at ${COMPLETED_AT}."
echo "Auth UI:     http://localhost:5184"
echo "Manager UI:  http://localhost:5183"
echo "Public UI:   http://localhost:5183/products/index.html"
echo "Help Portal: http://localhost:5185"
echo "Notify UI:   http://localhost:5186"
echo ".NET API:    http://localhost:5081"
echo "Notify API:  http://localhost:5091 (Swagger: http://localhost:5091/swagger)"
echo "PostgreSQL:  existing nexa-db container"
echo "Completed:   ${COMPLETED_AT}"
