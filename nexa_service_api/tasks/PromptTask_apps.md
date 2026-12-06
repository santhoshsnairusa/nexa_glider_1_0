# NexaService Apps Module Implementation Prompts

## APP-001 - Apps Inventory and Entity Mapping

Read AGENTS.md, AI-STATUS.md and docs/apps-module-rules.md. Verify AUTH-010 completion. Inspect NexaAppManager routes, Prisma models and PostgreSQL mappings.

Requirements:
- Inventory application, release, user, feature, package, subscription, entitlement, catalog, service and audit functionality.
- Map existing Prisma names and table/column behavior into EF-compatible entities.
- Create APP-002 through APP-010 specifications with acceptance criteria.
- Add mapping verification tests only where they characterize existing schemas.
- Do not implement functional endpoints, migrations or production writes.
- Preserve existing NexaAppManager APIs and database records.
- Build, test and update AI-STATUS.md.

Stop after APP-001.

## APP-002 - Central Apps Authorization

Integrate AppsController with existing Auth mechanisms and implement AppsAdminAccess. Allow only NEXA_APPS_ADMIN or PLATFORM_SUPER_ADMIN roles with matching scope and active application access. Fail closed for unavailable validation.

## APP-003 - Application Registry

Implement application registration and code-generation compatibility using the existing AppsDbContext. Validate names, owner IDs, initiative types, descriptions and URLs. Create application and catalog audit records transactionally and preserve existing API fields.

## APP-004 - Releases and Application Users

Implement release CRUD, publish, rollback and application-user listing/mapping. Preserve version uniqueness and lifecycle state transitions.

## APP-005 - Features and Categories

Implement application features, category CRUD and hierarchy compatibility. Preserve feature type, display, visibility, sale mode and optional-addon behavior.

## APP-006 - Packages and Entitlements

Implement package CRUD, package features, entitlement matrix and package publication snapshots. Preserve package tiers and historical/pricing records.

## APP-007 - Subscriptions and Allocations

Implement subscription creation/listing and user allocation compatibility. Preserve tenant/application/package relationships, licensed seats and approval status.

## APP-008 - Access Requests and Entitlement Validation

Implement access-request approval/rejection and access/entitlement validation. Use a single authoritative entitlement evaluation path.

## APP-009 - Public Catalog and Pricing

Implement public application catalog, detail and pricing endpoints. Preserve publication filters, pagination, CORS behavior and package-snapshot pricing.

## APP-010 - Services, Orders and Fulfillment

Implement catalog services, package bundling, service orders and fulfillment where explicitly approved. Preserve UUID IDs and historical subscription items.

## APP-011 - Apps Validation and Migration Readiness

Compare NexaAppManager routes, build and test compatibility, verify EF mappings and PostgreSQL read behavior, prepare frontend migration and rollback guides, and stop before removing Next.js routes.
