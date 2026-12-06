#!/usr/bin/env bash
# Purpose: Pull GHCR application images and start the server Compose stack.
# Requires .env.server; optionally uses GHCR_TOKEN for private images.
# Does not initialize or migrate the database.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$ROOT_DIR"

if [[ ! -f .env.server ]]; then
  echo "Missing .env.server. Create it from .env.server.example." >&2
  exit 1
fi

set -a
source .env.server
set +a

GHCR_OWNER="${GHCR_OWNER:-}" 
TAG="${TAG:-latest}"

if [[ -z "$GHCR_OWNER" ]]; then
  echo "GHCR_OWNER must be set in .env.server." >&2
  exit 1
fi

REGISTRY="ghcr.io/${GHCR_OWNER,,}"
export NEXA_SERVICE_API_IMAGE="$REGISTRY/nexa-service-api:$TAG"
export NEXA_AUTH_APP_IMAGE="$REGISTRY/nexa-auth-app:$TAG"
export NEXA_MANAGER_APP_IMAGE="$REGISTRY/nexa-manager-app:$TAG"
export NEXA_HELP_APP_IMAGE="$REGISTRY/nexa-help-app:$TAG"
export NEXA_NOTIFY_API_IMAGE="$REGISTRY/nexa-notify-api:$TAG"
export NEXA_NOTIFY_WORKER_IMAGE="$REGISTRY/nexa-notify-worker:$TAG"
export NEXA_NOTIFY_APP_IMAGE="$REGISTRY/nexa-notify-app:$TAG"

if [[ -n "${GHCR_TOKEN:-}" ]]; then
  printf '%s' "$GHCR_TOKEN" | docker login ghcr.io -u "$GHCR_OWNER" --password-stdin
fi

docker compose pull nexa-service-api nexa-auth-app nexa-manager-app nexa-help-app nexa-notify-api nexa-notify-worker nexa-notify-app
docker compose up -d --remove-orphans

COMPLETED_AT="$(date '+%Y-%m-%d %H:%M:%S %Z')"

echo "Server containers started at ${COMPLETED_AT}."
echo "Service API: $PUBLIC_ORIGIN"
if [[ -n "${HELP_UI_ORIGIN:-}" ]]; then
  echo "Help Portal: $HELP_UI_ORIGIN"
fi
if [[ -n "${NOTIFY_API_ORIGIN:-}" ]]; then
  echo "Notify API:  $NOTIFY_API_ORIGIN"
fi
if [[ -n "${NOTIFY_UI_ORIGIN:-}" ]]; then
  echo "Notify UI:   $NOTIFY_UI_ORIGIN (base path: ${NOTIFY_BASE_PATH:-/})"
fi
