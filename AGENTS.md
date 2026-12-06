# Nexa Glider 1.0 Agent Instructions

- Work in this directory, not the older `nexaware_glider` workspace. Read `AI-STATUS.md` and applicable component `AGENTS.md` before changes.
- The target architecture is React/Vite UIs backed by `nexa_service_api` (.NET 10, ASP.NET Core, EF Core, PostgreSQL). Do not assume the copied app is fully migrated from Next.js.
- Keep `nexa_auth_app` and `nexa_manager_app` UI code independent of database access. Use backend authorization, configured URLs, existing service interfaces and dependency injection.
- Keep Auth and Apps module boundaries: do not access another module's DbContext or database directly. Place business rules in application services and persistence in infrastructure.
- Preserve existing data, identifiers, API contracts and user changes. Obtain approval before schema changes, migrations or changes to production data; never silently replace database containers or volumes.
- Avoid putting passwords, access tokens or refresh tokens in logs or URLs. Do not introduce refresh-token storage in browser storage; report existing violations.
- Treat local and server deployment scripts as potentially destructive: local scripts stop all running Docker containers and reuse an existing database. Do not run deployment, seed or migration commands without checking their impact and the user's request.
- Validate changes with relevant focused tests and builds; report unverified workflows. Update root `AI-STATUS.md` when work changes project status or known blockers.
- For every new or changed project, module, workflow, permission, validation rule, or public API, update the corresponding help documentation and registry metadata in the same delivery. Reuse existing topics, verify contextual links, and record documentation status in AI-STATUS.md. Cross-project documentation changes must be committed to the help repository and deployed through its pipeline; changes in another repository must not be reported as published until that deployment succeeds.
- See `README.md` for current scripts and ports, but verify database setup and API contracts against code before relying on them.