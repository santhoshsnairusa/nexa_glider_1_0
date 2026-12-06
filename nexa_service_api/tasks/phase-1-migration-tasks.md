# Phase 1 Migration Task List

1. Approve architecture and database ownership decisions.
2. Export and compare OpenAPI-like request/response DTO contracts for every inventory route.
3. Map NexaAuth and app-manager Application IDs, codes, client IDs and URLs into one compatibility key.
4. Define EF Core entity mappings and schema-preserving migrations for AuthDbContext.
5. Define EF Core entity mappings and schema-preserving migrations for AppsDbContext.
6. Add contract tests for existing bcrypt, verification-token, JWT and refresh-token behavior.
7. Scaffold the seven requested solution projects and architecture-test dependency rules.
8. Configure PostgreSQL, separate DbContexts and environment-only secrets.
9. Implement Auth use cases before removing or proxying Next.js auth endpoints.
10. Implement Apps use cases and a single subscription/entitlement authority.
11. Integrate NexaHub and the existing Next.js frontends through compatibility endpoints.
12. Run unit, integration, security and architecture tests.
13. Configure Docker and deployment verification.
14. Obtain approval before removing verified obsolete Next.js backend code.
