# Nexa Glider 1.0

Fresh React and .NET deployment workspace.

## Services

- `nexa_service_api`: .NET Core API for authentication, identity, applications, subscriptions, releases, features, users, roles, and audit APIs.
- `nexa_auth_app`: React/Vite NexaAuth UI.
- `nexa_manager_app`: React/Vite Application Manager UI.
- `nexa_help_app`: React/Vite/Tailwind centralized Help Portal for all Nexa projects and modules.
- `nexa_auth_db`: PostgreSQL schemas, Prisma database models, SQL migrations, seed logic, and database setup scripts.

## Deploy locally

Windows:

```powershell
.\deploy_local.bat
```

Linux/macOS/Git Bash:

```bash
./deploy_local.sh
```

## Deploy to server

Copy `.env.example` to `.env`, configure PostgreSQL credentials, `JWT_PRIVATE_KEY`, `PUBLIC_ORIGIN`, `AUTH_UI_ORIGIN`, `MANAGER_UI_ORIGIN`, and `HELP_UI_ORIGIN`, then run:

Linux/server:

```bash
./deploy_server.sh
```

Windows server:

```powershell
.\deploy_server.bat
```

The scripts build and start Docker containers only. Database creation/migration remains explicit.

## Build and push server images

Linux/macOS/Git Bash:

```bash
export GHCR_TOKEN="ghp_your-token"
GHCR_OWNER=your-github-owner TAG=v1.0.0 PUBLIC_ORIGIN=https://api.example.com AUTH_UI_ORIGIN=https://auth.example.com MANAGER_UI_ORIGIN=https://apps.example.com HELP_UI_ORIGIN=https://help.example.com ./build_and_push_server_images.sh
```

Windows PowerShell:

```powershell
$env:GHCR_TOKEN = "ghp_your-token"
.\build_and_push_server_images.ps1 -GhcrOwner "your-github-owner" -Tag "v1.0.0" -PublicOrigin "https://api.example.com" -AuthOrigin "https://auth.example.com" -ManagerOrigin "https://apps.example.com" -HelpOrigin "https://help.example.com"
```

## Pull and run server images

Copy `.env.server.example` to `.env.server`, configure the GHCR owner, tag, database credentials, JWT key, public API origin, and UI origins.

Linux/server:

```bash
./pull_and_run_server.sh
```

Windows server:

```powershell
.\pull_and_run_server.ps1
```

The local scripts stop all running Docker containers, including containers from other projects. They then start and reuse the `nexa-db` container on the `nexaware_glider_default` network, seed missing application lookup values (`seed_application_lookups.sql`), and apply additive idempotent onboarding and sales-request schema scripts (`add_subscriber_tenant_onboarding.sql`, `add_sales_requests.sql`), without recreating existing tables or dropping data. The NexaAuth lookup tables must already exist.

Local URLs:

- Auth UI: http://localhost:5184
- Manager UI: http://localhost:5183
- Public Product Micro UI: http://localhost:5183/products/index.html
- Help Portal: http://localhost:5185
- Notify UI: http://localhost:5186 (Configuration Guide: http://localhost:5186/help.html)
- .NET API: http://localhost:5081
- Notify API: http://localhost:5091 (OpenAPI/Swagger: http://localhost:5091/swagger)
- PostgreSQL: localhost:5433

## Public Product Micro UI Configuration

`nexa-manager-app` serves the embeddable Public Product Micro UI at `<APP_BASE_URL>/products/index.html` and generates `runtime-config.js` at container startup from runtime environment variables (`APP_BASE_URL`, `APP_BASE_PATH`, `PUBLIC_API_BASE_URL`, `ASSET_BASE_URL`, `AUTH_BASE_URL`, `HELP_BASE_URL`). One container image works across local, staging, production, domain-root, and subpath (e.g. `https://example.com/application_manager/`) deployments without rebuilding. See [nexa_manager_app/README.md](nexa_manager_app/README.md) for full details.

## Database

The PostgreSQL database contains two schemas:

- `nexa_auth`: identity, users, roles, permissions, lookups, audit, tenants, refresh tokens.
- `nexa_app_manager`: applications, releases, features, packages, subscriptions, access, catalog, and application lookup identifiers.

Database assets are kept under `nexa_auth_db/`.

Run the database setup scripts manually after starting PostgreSQL:

```powershell
cd nexa_auth_db
node scripts/db-setup.mjs
```
