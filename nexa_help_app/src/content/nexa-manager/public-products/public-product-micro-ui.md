---
projectCode: nexa-manager
moduleCode: public-products
topicSlug: public-product-micro-ui
title: Public Product Micro UI URL Resolution & Deployment
summary: Configure APP_BASE_URL, PUBLIC_API_BASE_URL, ASSET_BASE_URL, AUTH_BASE_URL, and HELP_BASE_URL at runtime for domain-root, subpath, cross-origin, and embedded deployments.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - APPLICATION_ADMIN
  - DEVELOPER
tags:
  - public-products
  - micro-ui
  - runtime-config
  - subpath
  - deployment
  - url-resolution
contentVersion: 1.7.0
updatedAt: 2026-12-06
relatedTopics:
  - nexa-manager/packages-features/packages-and-features
  - nexa-manager/subscribers/subscriber-onboarding
  - nexa-auth/access/application-access
---

## Overview

The **Public Product Micro UI** (`/products/index.html`, `/products/cardview`, and `/products/listview`, hosted by `nexa_manager_app` and proxied through `nexa_auth_app`) displays **Published and explicitly publicly approved** Nexa applications, full product detail and pricing pages (soft pale-blue themed canvas, dark-navy typography/CTAs, Monthly/Yearly billing selector, equal-height 4/2/1 responsive pricing cards or side-by-side pricing & feature matrix list view, checkmarks with accessible feature info tooltips, included application icons, configured-only trial/setup/tax/renewal/cancellation terms), and a **Public Product Request** workflow. All URLs are resolved through one centralized `PublicProductUrlResolver` using environment-specific base URLs separated from endpoint paths.

## Layout Modes (`/products/cardview` & `/products/listview`)

- **Card View (`/products/cardview` or default `/products/index.html`)**: Renders the 3-column published application card grid and responsive equal-height pricing cards (with a separate feature comparison matrix below when multiple plans exist).
- **List / Matrix View (`/products/listview`)**: Renders a structured matrix table for the published application catalog (`Application`, `Category`, `Version`, `Overview`, `Starting Price`, `Actions`) and a unified side-by-side plan pricing, terms, CTA, and feature comparison matrix on product detail views.
- **Interactive View Switcher & Programmatic Mounting**: Visitors can switch cleanly between **Card View** and **List View** using the built-in toggle (updating the URL path via History API while preserving `productId`, `package`, and deployment subpaths). Host embeds can also pass `initialViewMode: 'listview' | 'cardview'` to `mountPublicProductsMicroUi(...)`.

## Public Eligibility & Pricing Rules

- **Strict backend eligibility**: Public catalog (`GET /api/v1/public/applications`), detail (`GET /api/v1/public/applications/{id}`), and pricing (`GET /api/v1/public/applications/{id}/pricing`) endpoints expose ONLY applications with `status in ("ACTIVE", "PUBLISHED")`, `publicationStatus = "PUBLISHED"`, and `isPubliclyVisible = true`, active packages within their effective date window, and active publicly visible features.
- **Billing & savings accuracy**: Only supported billing cycles are shown. Yearly plans display yearly totals clearly and label monthly equivalents `"per month, billed annually"`. Savings percentages are computed strictly from comparable monthly (`monthly * 12`) vs yearly prices; crossed-out prices are rendered only for valid configured promotions.
- **CTA variants**: Cards automatically render **Request subscription** (per-user / fixed paid packages), **Start free** (free plans), or **Contact sales** (custom quote plans).
- **Injectable theming**: Trusted hosts can customize colors, shadows, and corner radius via scoped `--nexa-pricing-*` CSS variables (`window.__NEXA_PRODUCT_CONFIG__.THEME` or `mount(el, { theme })`); unsafe CSS directives (`javascript:`, `url(...)`, `;`) are automatically stripped.

## Authenticated Subscription-Request & Sales Request Flow

1. **Public Product Request (`POST /api/v1/public/sales-requests`)**: Clicking any package CTA opens the **Public Product Request** dialog preserving product, package, billing cycle, and seats, and revalidating eligibility and pricing server-side (`POST /api/v1/public/sales-requests/revalidate`).
2. **New Customer vs Existing Customer & Business vs Individual**:
   - **New Customer (anonymous allowed)**: Business requires Business Name and Email (optional Contact Person, Phone, Contact Details); Individual requires Full Name and Email (optional Phone). Submitting generates a server-side Request Number (`SRQ-YYYY-NNNN`), prevents duplicates, and **never** auto-creates accounts, tenants, subscriptions, roles, or access. Anonymous matches are stored strictly as internal admin review suggestions.
   - **Existing Customer**: Reuses valid sessions or verifies email via rate-limited `POST /api/auth/lookup-email`. Found accounts show password and supported provider sign-in (with allowlisted `?brand=` branding); missing emails display `"Email not found. Check your email or continue as a new customer."` After authentication, `GET /api/apps/sales-requests/customer-context` loads verified customer details and authorized organizations; an Auth identity without an existing customer/tenant record is treated as `PROSPECT`, not `EXISTING_CUSTOMER`.
3. **Host Theming & Iframe Security**:
   - Supports scoped `--nexa-pricing-*` variables for fonts, colors, inputs/buttons, spacing, borders, radius, shadows, branding, and transparent/color/gradient/image backgrounds. Same-document embeds inherit host typography/background; cross-origin iframes accept `NEXA_HOST_THEME` `postMessage` payloads from exact origins configured in `ALLOWED_EMBED_ORIGINS`.
   - **Dynamic NexawareTech Iframe Style Injection (`/products/`, `/products/cardview`, `/products/listview`)**: Reads allowlisted query parameters (`embed`, `style`, `theme`, `bg`, `color`, `muted`, `surface`, `primary`, `accent`, `font`, `headingFont`, `fontSize`, `margin`, `marginX`, `marginY`, `maxWidth`), persists received values in `sessionStorage` across view switches, requests live computed styles via `{ type: "NEXAWARE_REQUEST_STYLE" }` when embedded in an iframe, and applies validated `NEXAWARE_INJECT_STYLE` payloads from allowed origins (`localhost`, `127.0.0.1`, `www.nexawaretech.com`, `nexawaretech.com`, plus `ALLOWED_EMBED_ORIGINS`). Validated `styleUrl`/`fontStylesheetUrl` links (allowed hosts + `fonts.googleapis.com`), `dark`/`light` classes (`data-theme`), CSS variables (`--color-background`, `--color-surface-container`, `--color-on-surface`, `--color-on-surface-variant`, `--color-outline-variant`, `--color-primary`, `--color-tertiary`, `--nw-font-body`, `--nw-font-headline`, `--nw-font-size`, `--nw-margin-x`, `--nw-margin-y`, `--nw-content-max-width`), and sanitized `<style id="nw-website-dynamic-style">` are injected into `document.head`. When `embed=true`, outer wrappers stay transparent, the app's top brand header is hidden, cards/tables/filters inherit the injected variables, and a `ResizeObserver` posts `{ type: "NEXAWARE_RESIZE", height }` to `window.parent`. Themes cannot override service URLs or security configuration.
4. **Admin Sales Requests (`/sales-requests`, `AppsAdminAccess`)**: Searchable, paginated queue with filters, details, audit history, assignee selection, internal notes, contact/follow-up logging, qualification, mandatory rejection reason, closure, customer linking/creation, and separate onboarding initiation. Lifecycle: `NEW` → `IN_REVIEW` → `NEEDS_INFORMATION` or `QUALIFIED` → `CONVERTED` (plus `REJECTED`/`CLOSED`). Conversion succeeds only after a downstream customer/tenant record is linked or created; subscription approval, payment, and access grants remain separate in **Approval Center**.

## Prerequisites

- Published applications and pricing snapshots in `nexa_service_api`.
- Browser-safe deployment base URLs for each environment (HTTPS required in production).
- Never place secrets, private keys, or credentials in `runtime-config.js` or `VITE_*` variables.

## Configuration Variables

| Variable | Runtime Key (`runtime-config.js`) | Build-Time Prefix | Purpose |
| --- | --- | --- | --- |
| `APP_BASE_URL` | `window.__NEXA_PRODUCT_CONFIG__.APP_BASE_URL` | `VITE_APP_BASE_URL` | Micro UI and Manager application base URL (domain root or subpath, e.g. `https://example.com/application_manager/`). |
| `PUBLIC_API_BASE_URL` | `window.__NEXA_PRODUCT_CONFIG__.PUBLIC_API_BASE_URL` | `VITE_PUBLIC_API_BASE_URL` | Public catalog and pricing API base URL (e.g. `https://api.example.com/nexa/`). |
| `ASSET_BASE_URL` | `window.__NEXA_PRODUCT_CONFIG__.ASSET_BASE_URL` | `VITE_ASSET_BASE_URL` | Base URL for product logos, screenshots, and static assets. |
| `AUTH_BASE_URL` | `window.__NEXA_PRODUCT_CONFIG__.AUTH_BASE_URL` | `VITE_AUTH_BASE_URL` | Authentication UI base URL used for Sign In and return redirects. |
| `HELP_BASE_URL` | `window.__NEXA_PRODUCT_CONFIG__.HELP_BASE_URL` | `VITE_HELP_BASE_URL` | Centralized Help Portal (`nexa_help_app`) base URL. |

## Runtime vs Build-Time Injection

- **Runtime injection (recommended for single-artifact deployments)**: The `nexa-manager-app` container runs `docker-entrypoint.d/40-runtime-config.sh` at startup to generate `/usr/share/nginx/html/runtime-config.js` (`Cache-Control: no-store`) from container environment variables. The exact same Docker image can be promoted across local, staging, and production environments without rebuilding.
- **Build-time fallback (`VITE_*`)**: Used during local Vite development (`npm run dev`). Runtime values in `runtime-config.js` always take precedence over `VITE_*` values.

## Step-by-Step Procedure

1. Configure `APP_BASE_URL`, `PUBLIC_API_BASE_URL`, `ASSET_BASE_URL`, `AUTH_BASE_URL`, and `HELP_BASE_URL` in your environment `.env` / Compose / container specification (or replace `runtime-config.js` for static hosting).
2. Keep endpoint paths separated from base URLs; the resolver preserves configured subpaths, normalizes trailing slashes, and prevents duplicate separators:
   - `APP_BASE_URL=https://example.com/application_manager/` + `products/index.html` → `https://example.com/application_manager/products/index.html`
   - `PUBLIC_API_BASE_URL=https://api.example.com/nexa/` + `public/products` → `https://api.example.com/nexa/public/products`
3. For **same-origin deployments**, `APP_BASE_URL` may be omitted and defaults to the micro UI's own deployment origin plus `APP_BASE_PATH` (resolved relative to the micro UI script/document deployment, never the embedding website).
4. For **cross-origin APIs, assets, authentication, and help**, configure `PUBLIC_API_BASE_URL`, `ASSET_BASE_URL`, `AUTH_BASE_URL`, and `HELP_BASE_URL` explicitly; hosts are never inferred.
5. For **embedded deployments**, embed via iframe (`<iframe src="https://example.com/application_manager/products/index.html">`) or mount programmatically with `window.NexaPublicProducts.mount(container, { runtimeConfig })`. The embeddable `/products/index.html` surface renders cleanly without header Sign In, Dashboard, or Help navigation links, and `nexa-auth-app` nginx proxies `/products` / `/products/index.html` to `nexa-manager-app` so it never falls back to the NexaAuth login screen.

## Roles

- **Platform Admin / DevOps**: Configure environment-specific base URLs and verify subpath reverse-proxy rules.
- **Application Admin**: Publish applications, logos, and pricing packages surfaced by the public catalog.
- **Public Visitors / Prospective Subscribers**: Browse published products and packages without authentication, then redirect to `AUTH_BASE_URL` / `APP_BASE_URL/onboarding` to subscribe.

## Validation Rules

- All five base URLs are validated at startup before rendering the catalog.
- Missing required variables or malformed non-HTTP(S) URLs display the **Public Product Micro UI Configuration Error** screen listing each invalid key.
- In production deployments (when hosted on a non-localhost domain or when `RUNTIME_ENV=production`), any `localhost`, `127.0.0.1`, or `0.0.0.0` URL is rejected — the micro UI never falls back to `localhost` in production. Local Docker containers running the same built image on `http://localhost:<port>` with `RUNTIME_ENV=development` are permitted to use configured local URLs.
- Unsafe asset URL schemes (such as `javascript:`) are rejected by `resolveAssetUrl`.

## Sign-In Flow & Role-Based Dashboard Routing

- Clicking **Sign In** or **Subscribe** from the public product catalog opens the **Application Manager login** (`<APP_BASE_URL>/login?returnTo=...`), authenticated against NexaAuth (`POST /api/auth/login`).
- Return destinations are strictly validated (`validateReturnPath` + `isReturnPathAuthorized`): external origins, protocol-relative URLs, unsafe schemes, and unauthorized administrative paths are rejected.
- After authentication, the Application Manager reads trusted identity, roles, permissions, tenant memberships, and subscription entitlements from `GET /api/apps/dashboard/context` — never trusting client storage, URL parameters, or subscriber status alone.
- **Role-based landing views & multi-scope/multi-tenant controls**:
  - **Nexa Apps Admin / Super Admin**: Platform Administration dashboard within permitted scope, with scope switching if also a tenant member.
  - **Tenant Owner / Subscriber**: Tenant dashboard with multi-tenant selector, subscription statuses, user management (when permitted), and explicit billing/renewal controls only when explicitly permitted. Subscriber status never grants application-admin permissions.
  - **Tenant Application Admin**: Assigned applications and scoped application administration (`/applications/:id`) only for administered applications.
  - **Application User / Viewer**: Assigned applications and permitted launch/viewer actions only; pending, expired, or suspended subscriptions never expose a Launch link.

## Troubleshooting

- **Startup screen shows `Public Product Micro UI Configuration Error`**: Verify `runtime-config.js` is served with `200 OK` and contains valid non-localhost HTTPS URLs for `PUBLIC_API_BASE_URL`, `ASSET_BASE_URL`, `AUTH_BASE_URL`, and `HELP_BASE_URL`.
- **Subpath deployment loads 404 for assets**: Ensure reverse proxies preserve the subpath prefix on `/products/index.html` and `/runtime-config.js`; `products/index.html` loads `../runtime-config.js` and relative `../assets/*` bundles automatically.
- **Embedded widget points to host website instead of Nexa**: Verify `APP_BASE_URL` is configured explicitly or that the micro UI ES module is loaded from its own deployment origin.
