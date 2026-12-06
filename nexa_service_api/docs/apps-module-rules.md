# NexaService Apps Module Rules

- Execute one approved Apps phase/task at a time.
- Keep Apps and Auth modules independent; an Apps use case or repository must not inject or access AuthDbContext.
- Use the existing AppsDbContext and nexa_app_manager schema only.
- Preserve existing application, release, package, feature, subscription, allocation, catalog, service and entitlement identifiers and records.
- Keep controllers thin; place business rules in Application/Domain and persistence in Infrastructure.
- Preserve existing NexaAppManager API payload fields and status codes during compatibility migration.
- Public catalog endpoints may be read-only until an explicit approved implementation phase.
- Do not execute Prisma or EF migrations, create tables, or modify production data.
- Do not remove or disable existing NexaAppManager APIs until compatibility verification and explicit approval.
- Keep cross-schema identity references as IDs; do not create a cross-context navigation or foreign-key dependency.
- No functional Apps endpoints are part of APP-001.
