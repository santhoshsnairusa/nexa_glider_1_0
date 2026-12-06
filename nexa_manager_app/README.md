# Nexa Apps Manager App

Standalone React/TypeScript administration frontend for Nexa applications, subscriptions, tenants, approvals, RBAC and audit workflows.

## Development

```bash
npm install
npm run dev -- --host 0.0.0.0
npm test
npm run build
npm run lint
```

The default development server is `http://localhost:5173`. Configure service URLs in `.env` or `public/runtime-config.js`.

## Runtime vs Build-Time Configuration

The application and **Public Product Micro UI** (`/products/index.html`) support **runtime configuration** (recommended so a single build artifact / Docker image works across local, staging, production, domain-root, and subpath environments) as well as build-time `VITE_*` variables for local Vite development.

### Public Product Micro UI Base URLs (Browser-Safe Only)

| Runtime Key (`runtime-config.js` / Container Env) | Build-Time Fallback | Purpose |
| --- | --- | --- |
| `APP_BASE_URL` | `VITE_APP_BASE_URL` | Base URL for the micro UI & Manager app (supports domain root `https://apps.example.com/` or subpath `https://example.com/application_manager/`). For same-origin deployments when omitted, defaults to the micro UI's own deployment origin + `APP_BASE_PATH` (never the embedding host website's origin). |
| `APP_BASE_PATH` | `VITE_APP_BASE_PATH` | Optional relative deployment subpath (e.g. `/` or `/application_manager/`). |
| `PUBLIC_API_BASE_URL` | `VITE_PUBLIC_API_BASE_URL` | Explicit base URL for public catalog/pricing APIs (e.g. `https://api.example.com/nexa/`). Endpoint paths are kept separate and joined safely without duplicate slashes. |
| `ASSET_BASE_URL` | `VITE_ASSET_BASE_URL` | Explicit base URL for product logos, images, and static assets (e.g. `https://cdn.example.com/static/`). |
| `AUTH_BASE_URL` | `VITE_AUTH_BASE_URL` | Explicit base URL for authentication login/redirects (e.g. `https://auth.example.com/`). |
| `HELP_BASE_URL` | `VITE_HELP_BASE_URL` | Explicit base URL for contextual help links (`nexa_help_app`, e.g. `https://help.example.com/`). |

- **Injection mechanism**: In Docker, `docker-entrypoint.d/40-runtime-config.sh` writes `/usr/share/nginx/html/runtime-config.js` at container startup from container environment variables (`Cache-Control: no-store`). For static hosting, replace `runtime-config.js` per environment without rebuilding.
- **Startup validation**: Missing required URLs or `localhost` URLs in production fail fast at startup with a clear configuration error UI — never falling back to `localhost`.
- **Embedded deployments**: Mount via iframe (`<iframe src="https://example.com/application_manager/products/index.html">`) or ES module (`window.NexaPublicProducts.mount(el, { runtimeConfig })`). Same-origin app URLs resolve relative to the micro UI's own script/document origin, not the embedding website.
- **Security**: Only browser-safe public URLs are allowed in `VITE_*` or `runtime-config.js`. Never expose secrets, private keys, or credentials.

### Manager UI Configuration

- `VITE_AUTH_SERVICE_URL`: NexaService auth/API base URL.
- `VITE_APP_SERVICE_URL`: Central app/catalog API base URL.
- `VITE_AUTH_APPLICATION_CODE`: application code used for login token issuance.
- `VITE_NEXA_HUB_URL`: Nexa Hub URL.
- `VITE_NEXA_AUTH_URL`: NexaAuth UI URL.
- `VITE_NEXA_APP_MANAGER_URL`: Nexa App Manager URL.
- `VITE_NEXA_HELP_URL`: Nexa Help Portal URL.

## Docker

```bash
docker build -t nexa-apps-manager-app .
docker run --rm -p 3004:3004 nexa-apps-manager-app
```

Open `http://localhost:3004`.

## Production readiness

- Build and test before deployment.
- Set runtime URLs through `public/runtime-config.js` or the deployment system.
- Use HTTPS origins in production.
- Do not expose backend secrets in Vite environment variables or runtime config.
- Backend authorization remains the source of truth for role, tenant and audit access.
