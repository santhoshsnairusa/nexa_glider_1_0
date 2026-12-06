# NexaService Architecture

## Solution

- NexaService.Api: composition root, middleware, controllers, OAuth/OIDC configuration
- NexaService.Application: module use cases, DTOs, validation, contracts
- NexaService.Domain: entities and domain rules
- NexaService.Infrastructure: EF Core, PostgreSQL, external integrations, repositories
- NexaService.UnitTests, NexaService.IntegrationTests, NexaService.ArchitectureTests

## Modular monolith

The API contains independent `Auth` and `Apps` modules. Each module owns its use cases and persistence contracts. `AuthDbContext` owns identity, access, role and token records. `AppsDbContext` owns catalog, subscription, allocation and entitlements records.

## Dependency rules

- Api references Application and Infrastructure for dependency injection.
- Application references Domain and defines outbound contracts.
- Domain has no infrastructure dependencies.
- Infrastructure implements Application contracts and does not expose DbContext to another module.
- Apps cannot query AuthDbContext directly. Identity validation and user status are supplied through an application contract backed by Auth integration or a later event/API boundary.

## Initial API boundary

- AuthController: login, registration, logout, token issuance/refresh/revoke, password recovery and identity validation.
- AppsController: application registration/catalog, releases, features/packages, subscriptions, allocations, access requests and access validation.

## Cross-cutting concerns

Use shared middleware for authentication, authorization, correlation IDs, problem details, logging and health checks. Security configuration and signing keys must come from environment or secret providers.
