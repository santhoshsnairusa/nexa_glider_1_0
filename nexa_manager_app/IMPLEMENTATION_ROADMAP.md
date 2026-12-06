# Nexa Apps Manager Implementation Roadmap

## Initial Inventory - Completed
- Existing NexaAuth and NexaAppManager route families inventoried.
- NexaService auth/app route families inventoried.
- Permission and authorization gaps recorded.
- API contract gaps recorded in CONTRACT_GAPS.md.
- No backend or functional UI changes made.

## UI-001 - Scaffold and Foundation
- React/TypeScript/Vite scaffold
- MUI theme and dashboard layout
- React Router routes
- Axios and TanStack Query foundation
- Centralized runtime and environment configuration
- TokenManager and DI container
- Login integration foundation
- Build and test baseline

## UI-002 - Application Registry - Completed
- Application list/detail/create/update UI
- Application type and category management
- Existing NexaService application APIs

## UI-003 - Releases and Features - Completed
- Feature hierarchy and categories
- Package CRUD and entitlement matrix
- Package publication and matrix view

## UI-004 - Packages and Pricing - Completed
- Pricing editor
- Catalog preview
- Public catalog pricing integration

## UI-005 - Subscriptions and Allocations
- Subscription creation/listing
- Licensed-seat and allocation UI
- Tenant isolation and approval states

## UI-006 - Subscribers and Approval Center - Completed
- Access request review
- Approve/reject workflow
- Audit confirmation

## UI-007 - Tenant and User Management - Completed
- Subscriber and tenant registration
- Application-user mapping
- Multi-application allocation

## UI-008 - Roles and Permissions - Completed
- Role listing and assignments
- Permission matrix
- Audit history

## UI-009 - Production Dashboards and Readiness - Completed
- Docker/runtime verification
- Route and secret review
- Contract tests
- Frontend migration and rollback
