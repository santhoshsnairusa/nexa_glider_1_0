---
projectCode: nexa-auth
moduleCode: roles
topicSlug: roles-and-permissions
title: Roles, Scopes & Backend Authorization Policies
summary: Reference for Platform, Application, Subscription, and Tenant RBAC scopes and why backend authorization always supersedes UI role filters.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - APPLICATION_ADMIN
  - TENANT_ADMIN
tags:
  - rbac
  - roles
  - permissions
  - security
contentVersion: 1.0.0
updatedAt: 2026-12-03
relatedTopics:
  - nexa-auth/users/user-management
  - nexa-auth/access/application-access
  - nexa-manager/approvals/approval-workflows
---

## Overview

Nexa Identity enforces role-based access control across four explicit scopes stored in `nexa_auth."Role"` and assigned via `nexa_auth."UserRoleAssignment"`: `PLATFORM`, `APPLICATION`, `SUBSCRIPTION`, and `TENANT`.

## Prerequisites

- Roles seeded in `nexa_auth."Role"` with `isActive = true`.
- Active `UserRoleAssignment` rows matching the role's `scope`.

## Step-by-Step Procedure

1. Open **Roles & permissions** (`/permissions`) as an authorized administrator with `ROLE_VIEW` / `ROLE_MANAGE` permissions.
2. Review role scopes and assigned permissions (`ROLE_VIEW`, `USER_VIEW`, `TENANT_MANAGE_USERS`, `APPLICATION_ASSIGN_USER`, `AUDIT_VIEW`).
3. Assign scoped roles through the authorized access-management flow (`POST /api/auth/users/{userId}/roles`).
4. Verify restricted API endpoints enforce ASP.NET Core policies (`AppsAdminAccess` or `Permission:*`) directly from the validated JWT and database state.

## Roles

| Scope | Example Role Codes | Primary Responsibility |
| --- | --- | --- |
| `PLATFORM` | `PLATFORM_SUPER_ADMIN`, `NEXA_ADMIN`, `PLATFORM_SUPPORT` | Cross-ecosystem governance, approvals, and lookup management |
| `APPLICATION` | `APPLICATION_ADMIN`, `APPLICATION_USER`, `APPLICATION_VIEWER` | Scoped management or usage of a specific application |
| `SUBSCRIPTION` | `SUBSCRIPTION_ADMIN`, `BILLING_ADMIN` | Subscription and billing administration |
| `TENANT` | `TENANT_OWNER`, `TENANT_ADMIN`, `TENANT_MEMBER`, `TENANT_VIEWER` | Tenant workspace administration and member allocations |

## Statuses

- `ACTIVE`: Assignment is currently in effect (subject to `effectiveAt` and `expiresAt`).
- `REVOKED` / `EXPIRED`: Excluded from authorization checks.

## Validation Rules

- Subscribers are **never** treated as application administrators automatically; administrative access requires an explicit admin role assignment.
- Client-supplied roles or frontend menu visibility are never trusted; every API controller validates the authenticated session server-side.
- Role filters inside `nexa_help_app` are purely informational for documentation discovery; any restricted backend content must enforce authorization on the server.

## Troubleshooting

- **Menu visible in UI but API returns `403 Forbidden`**: Sign out and sign back in after role changes, and confirm the assignment's `scopeType` matches `Role.scope` and is not expired.
