#!/usr/bin/env bash
# Purpose: Insert missing application lookup values into an existing NexaAuth database.
# Requires a running PostgreSQL container and existing NexaAuth lookup tables; no schema migration is performed.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
database_container="${NEXA_DB_CONTAINER:-nexa-db}"

if [[ "$(docker inspect -f '{{.State.Running}}' "$database_container" 2>/dev/null || true)" != "true" ]]; then
  echo "Database container $database_container is missing or stopped. Start it and retry." >&2
  exit 1
fi

database_user="$(docker exec "$database_container" printenv POSTGRES_USER)"
database_name="$(docker exec "$database_container" printenv POSTGRES_DB)"
: "${database_user:?Cannot determine the database user}"
: "${database_name:?Cannot determine the database name}"
if ! docker exec -i "$database_container" psql -U "$database_user" -d "$database_name" -v ON_ERROR_STOP=1 --single-transaction < "$ROOT_DIR/nexa_auth_db/seed_application_lookups.sql"; then
  echo "Lookup update failed. Ensure the NexaAuth lookup tables exist." >&2
  exit 1
fi
echo "Application lookup update completed."