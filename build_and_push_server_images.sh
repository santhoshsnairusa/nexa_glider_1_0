#!/usr/bin/env bash
# Purpose: Build the API and React UI images and push them to GHCR.
# Requires GHCR_OWNER and GHCR_TOKEN; TAG and PUBLIC_ORIGIN configure the images.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$ROOT_DIR"

GHCR_OWNER="${GHCR_OWNER:-}" 
TAG="${TAG:-latest}"

if [[ -z "$GHCR_OWNER" ]]; then
  echo "Usage: GHCR_OWNER=your-owner [TAG=v1.0.0] ./build_and_push_server_images.sh" >&2
  exit 1
fi

REGISTRY="ghcr.io/${GHCR_OWNER,,}"
SERVICE_IMAGE="$REGISTRY/nexa-service-api:$TAG"
AUTH_IMAGE="$REGISTRY/nexa-auth-app:$TAG"
MANAGER_IMAGE="$REGISTRY/nexa-manager-app:$TAG"
HELP_IMAGE="$REGISTRY/nexa-help-app:$TAG"
NOTIFY_API_IMAGE="$REGISTRY/nexa-notify-api:$TAG"
NOTIFY_WORKER_IMAGE="$REGISTRY/nexa-notify-worker:$TAG"
NOTIFY_APP_IMAGE="$REGISTRY/nexa-notify-app:$TAG"

PUBLIC_ORIGIN="${PUBLIC_ORIGIN:-http://localhost:5080}"
AUTH_UI_ORIGIN="${AUTH_UI_ORIGIN:-http://localhost:5174}"
MANAGER_UI_ORIGIN="${MANAGER_UI_ORIGIN:-http://localhost:5173}"
HELP_UI_ORIGIN="${HELP_UI_ORIGIN:-http://localhost:5175}"

echo "Logging in to GHCR..."
printf '%s' "${GHCR_TOKEN:-}" | docker login ghcr.io -u "$GHCR_OWNER" --password-stdin

# Avoid prompts/accidental secret printing; GHCR_TOKEN must be exported first.
docker build -f nexa_service_api/Dockerfile -t "$SERVICE_IMAGE" nexa_service_api
docker build --build-arg "VITE_API_BASE_URL=$PUBLIC_ORIGIN" --build-arg "VITE_NEXA_HELP_URL=$HELP_UI_ORIGIN" -f nexa_auth_app/Dockerfile -t "$AUTH_IMAGE" nexa_auth_app
docker build --build-arg "VITE_APP_SERVICE_URL=$PUBLIC_ORIGIN" --build-arg "VITE_AUTH_SERVICE_URL=$PUBLIC_ORIGIN" --build-arg "VITE_NEXA_APP_MANAGER_URL=$PUBLIC_ORIGIN" --build-arg "VITE_NEXA_HELP_URL=$HELP_UI_ORIGIN" -f nexa_manager_app/Dockerfile -t "$MANAGER_IMAGE" nexa_manager_app
docker build --build-arg "VITE_HELP_ORIGIN=$HELP_UI_ORIGIN" --build-arg "VITE_APP_SERVICE_URL=$PUBLIC_ORIGIN" --build-arg "VITE_MANAGER_UI_URL=$MANAGER_UI_ORIGIN" --build-arg "VITE_AUTH_UI_URL=$AUTH_UI_ORIGIN" -f nexa_help_app/Dockerfile -t "$HELP_IMAGE" nexa_help_app
docker build -f nexa_notification_app/nexa_notify_api/Dockerfile -t "$NOTIFY_API_IMAGE" nexa_notification_app/nexa_notify_api
docker build -f nexa_notification_app/nexa_notify_api/Dockerfile.worker -t "$NOTIFY_WORKER_IMAGE" nexa_notification_app/nexa_notify_api
docker build -f nexa_notification_app/nexa_notify_app/Dockerfile -t "$NOTIFY_APP_IMAGE" nexa_notification_app/nexa_notify_app

docker push "$SERVICE_IMAGE"
docker push "$AUTH_IMAGE"
docker push "$MANAGER_IMAGE"
docker push "$HELP_IMAGE"
docker push "$NOTIFY_API_IMAGE"
docker push "$NOTIFY_WORKER_IMAGE"
docker push "$NOTIFY_APP_IMAGE"

echo "Pushed:"
echo "  $SERVICE_IMAGE"
echo "  $AUTH_IMAGE"
echo "  $MANAGER_IMAGE"
echo "  $HELP_IMAGE"
echo "  $NOTIFY_API_IMAGE"
echo "  $NOTIFY_WORKER_IMAGE"
echo "  $NOTIFY_APP_IMAGE"
