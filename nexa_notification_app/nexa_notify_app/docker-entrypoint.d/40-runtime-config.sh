#!/bin/sh
# Generates browser-safe runtime-config.js from container environment variables at startup.
# Supports domain-root and subpath production deployments without rebuilding the Docker image.
set -eu

escape_js() {
  printf '%s' "${1:-}" | sed 's/\\/\\\\/g; s/"/\\"/g'
}

cat > /usr/share/nginx/html/runtime-config.js <<EOF
window.__NEXA_NOTIFY_CONFIG__ = {
  RUNTIME_ENV: "$(escape_js "${RUNTIME_ENV:-}")",
  APP_BASE_URL: "$(escape_js "${APP_BASE_URL:-}")",
  APP_BASE_PATH: "$(escape_js "${APP_BASE_PATH:-/}")",
  NOTIFY_API_BASE_URL: "$(escape_js "${NOTIFY_API_BASE_URL:-}")",
  NOTIFY_SIGNALR_URL: "$(escape_js "${NOTIFY_SIGNALR_URL:-}")",
  AUTH_SERVICE_URL: "$(escape_js "${AUTH_SERVICE_URL:-}")",
  AUTH_UI_BASE_URL: "$(escape_js "${AUTH_UI_BASE_URL:-}")",
  ASSET_BASE_URL: "$(escape_js "${ASSET_BASE_URL:-}")",
  HELP_BASE_URL: "$(escape_js "${HELP_BASE_URL:-}")",
  CALLBACK_BASE_URL: "$(escape_js "${CALLBACK_BASE_URL:-}")",
  AUTH_APPLICATION_CODE: "$(escape_js "${AUTH_APPLICATION_CODE:-NEX-IDENTITY}")"
};
EOF
