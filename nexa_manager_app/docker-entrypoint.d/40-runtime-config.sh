#!/bin/sh
# Generates browser-safe runtime-config.js from container environment variables at startup.
# Allows the exact same Docker image/artifact to run across local, staging, production,
# domain-root, and subpath environments without rebuilding.
# Only browser-safe public URLs are emitted; secrets are never written here.
set -eu

escape_js() {
  printf '%s' "${1:-}" | sed 's/\\/\\\\/g; s/"/\\"/g'
}

cat > /usr/share/nginx/html/runtime-config.js <<EOF
window.__NEXA_RUNTIME_CONFIG__ = {
  authServiceUrl: "$(escape_js "${AUTH_SERVICE_URL:-}")",
  appServiceUrl: "$(escape_js "${APP_SERVICE_URL:-}")",
  authApplicationCode: "$(escape_js "${AUTH_APPLICATION_CODE:-NEX-IDENTITY}")",
  hubUrl: "$(escape_js "${NEXA_HUB_URL:-}")",
  authUrl: "$(escape_js "${AUTH_BASE_URL:-}")",
  appManagerUrl: "$(escape_js "${APP_BASE_URL:-}")",
  helpUrl: "$(escape_js "${HELP_BASE_URL:-}")",
  notifySignalrUrl: "$(escape_js "${NOTIFY_SIGNALR_URL:-}")"
};

window.__NEXA_PRODUCT_CONFIG__ = {
  RUNTIME_ENV: "$(escape_js "${RUNTIME_ENV:-}")",
  APP_BASE_URL: "$(escape_js "${APP_BASE_URL:-}")",
  APP_BASE_PATH: "$(escape_js "${APP_BASE_PATH:-}")",
  PUBLIC_API_BASE_URL: "$(escape_js "${PUBLIC_API_BASE_URL:-}")",
  ASSET_BASE_URL: "$(escape_js "${ASSET_BASE_URL:-}")",
  AUTH_BASE_URL: "$(escape_js "${AUTH_BASE_URL:-}")",
  HELP_BASE_URL: "$(escape_js "${HELP_BASE_URL:-}")",
  ALLOWED_EMBED_ORIGINS: "$(escape_js "${ALLOWED_EMBED_ORIGINS:-}")"
};
EOF
