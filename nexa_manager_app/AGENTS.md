# Nexa Apps Manager App Agent Rules

- Follow the current task and the root `AGENTS.md` and `AI-STATUS.md`; the original UI-001 scaffold-only restriction is historical.
- Use React, TypeScript, Vite, MUI, React Router, Axios and TanStack Query.
- Preserve existing backend services and API contracts.
- Put reusable infrastructure in core; put screens and workflows in features.
- Use centralized TokenManager, HttpClient factories and DI container.
- Configure URLs and application codes through environment/runtime configuration.
- Do not duplicate backend subscription, tenant isolation or licensed-seat logic.
- Keep frontend state and permissions aligned with backend authorization.
- Update AI-STATUS.md after each UI task.
- For every new or changed project, module, workflow, permission, validation rule, or public API, update the corresponding help documentation and registry metadata in the same delivery. Reuse existing topics, verify contextual links, and record documentation status in AI-STATUS.md.
# Nexa Application Manager - Implementation Rules

## 1. Stack & Architecture
- React, TypeScript, Vite, MUI, React Router, TanStack Query, Axios.
- Integrate existing `nexa_auth_service` and `app_service`.
- Follow SOLID, DRY, separation of concerns and feature-based architecture.
- Use Dependency Injection with TypeScript interfaces, constructor injection, React Context and centralized composition root.
- Dependency flow: UI → Hooks → Service Interfaces → Services → HTTP Client → API.
- No direct API calls from UI, database access or duplicated backend logic.

## 2. Functional Modules
Implement CRUD and authorized workflows for:
- Applications, application types and categories.
- Releases, features, packages and pricing.
- Subscription models and subscriptions.
- Subscribers, tenants and application users.
- Application registration, activation and publication.
- Subscriber registration and Nexa Admin approval.
- Tenant-user registration, approval and application allocation.
- Dashboards, roles, permissions and audit history.

## 3. Subscription & Tenant Rules
- Application access requires an approved, active and valid subscription.
- Nexa Admin must approve new subscriptions.
- Single-user subscriptions cannot allocate additional users.
- Multi-user subscriptions enable tenant-user management.
- Tenant admins can invite, approve and assign users within licensed limits.
- One subscriber can subscribe to multiple applications.
- Maintain one user identity, one membership per tenant and multiple application allocations.
- Enforce seat limits independently per subscription.
- Display expiration warnings when remaining duration is ≤20%.
- Enforce all business rules and tenant isolation on the backend.

## 4. Authentication & Security
- Reuse existing NexaAuth token and session contracts.
- Centralize access-token, refresh-token and session management.
- Prefer secure HttpOnly cookies; use in-memory bearer tokens when required.
- Never store refresh tokens in browser storage or expose tokens in URLs/logs.
- Implement single-flight token refresh, one eligible retry and secure logout.
- Validate authentication, roles, permissions, tenant, subscription and application access.
- Super Admin can access all authorized administrative modules.
- Other admins access modules based on assigned permissions.
- Frontend permission checks must never replace backend authorization.

## 5. Configuration & URLs
- All environment-dependent URLs must originate from `.env` or runtime configuration.
- Centralize API base URLs, prefixes, endpoints, frontend routes, submodule paths, redirects and cross-app URLs.
- Use TypeScript constants for stable paths.
- Compose URLs using reusable utilities: base URL + prefix + resource path.
- Preserve base subpaths and encode dynamic parameters.
- No hardcoded URLs, ports or duplicated endpoints.
- Only configuration modules may access environment variables.
- Dynamic application URLs must come from the validated application registry.
- Support local, Docker, staging, production, Nginx and Cloudflare.
- Support subdomain and subpath deployments.
- Use runtime configuration to avoid rebuilding Docker images for URL changes.
- Enforce production HTTPS, configuration validation and secure redirects.
- Never expose backend secrets or internal Docker addresses.

## 6. UI Standards
- Responsive enterprise dashboard with sidebar, header and breadcrumbs.
- Separate Platform Admin, Tenant Admin and Subscriber dashboards.
- Permission-based menus, routes and actions.
- Reusable tables, forms, dialogs and validation components.
- Search, pagination, filtering, sorting and status indicators.
- Loading, empty, error and success states.
- Consistent Nexaware Glider branding.

## 7. Coding Standards
- TypeScript strict mode; avoid `any`.
- Follow existing naming conventions and folder structure.
- Use focused interfaces and reusable components.
- Inject dependencies; avoid circular dependencies.
- Centralize HTTP handling, configuration, constants and errors.
- No unnecessary libraries, abstractions or duplicate implementations.
- Preserve existing APIs, database schemas and functionality.
- Obtain approval before breaking changes.

## 8. AI Token Optimization
- Read `AGENTS.md`, `AI-STATUS.md` and current task specification.
- Inspect only relevant files and dependencies.
- Verify existing API contracts before implementation.
- Do not repeatedly scan the repository.
- Reuse existing code; make minimal targeted changes.
- Do not repeat requirements or architecture explanations.
- Do not print complete source files in responses.
- Do not implement unrelated or future tasks.
- Build and test after each task.
- Update `AI-STATUS.md` with progress, decisions and blockers.
- Stop after the assigned task and await approval.

## 9. Completion Format
Task:
Status:
Changed files:
Build:
Tests:
Blockers:
Next task:

## 10. Existing Baseline
The initial inventory and scaffold phases have already been performed. Verify existing API contracts and obtain approval before modifying backend schemas.