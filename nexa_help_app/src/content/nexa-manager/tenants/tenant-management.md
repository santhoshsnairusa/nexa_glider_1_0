---
projectCode: nexa-manager
moduleCode: tenants
topicSlug: tenant-management
title: Tenant Creation, Isolation & User Administration
summary: Create additional tenants for existing subscribers, activate tenant owners, and invite, approve, and allocate registered users within strict tenant isolation.
roles:
  - TENANT_OWNER
  - TENANT_ADMIN
  - PLATFORM_SUPER_ADMIN
tags:
  - tenants
  - isolation
  - invitations
  - allocations
contentVersion: 1.0.0
updatedAt: 2026-12-03
workflowDiagramId: onboarding-approval
relatedTopics:
  - nexa-manager/subscribers/subscriber-onboarding
  - nexa-manager/subscriptions/subscriptions-and-seats
  - nexa-auth/users/user-management
---

## Overview

Tenants represent isolated workspaces owned by a subscriber. Nexa Glider reuses `nexa_auth."Tenant"`, `nexa_auth."TenantUser"`, and `nexa_auth."UserRoleAssignment"` for identity membership while `app_service` manages subscriptions, entitlements, and application allocations.

## Prerequisites

- An existing subscriber profile owned by the authenticated user.
- For inviting and allocating users, the tenant must be `ACTIVE` and the actor must hold `TENANT_OWNER`, `TENANT_ADMIN`, or platform admin authorization.

## Step-by-Step Procedure

### Creating an Additional Tenant

1. Open **Registration** (`/onboarding`) and select the **Create additional tenant** tab.
2. Choose an existing subscriber, enter the new tenant name (and optional code), and select any applications to request.
3. Click **Create tenant**; the new tenant starts in `PENDING` status with the authenticated user set as owner.

### Managing Tenant Users

1. Open **Overview** (Tenant Dashboard) and click **Manage Users** on an active tenant.
2. Enter a registered user's email or user ID and click **Invite** (creates a `PENDING` membership in `TenantUser`).
3. Click **Approve member** to activate the membership and assign the `TENANT_MEMBER` role.
4. Select an approved application and click **Allocate** to grant that member a seat under the tenant's active subscription.

## Roles

- **Tenant Owner / Tenant Admin**: Invite registered users, approve pending members, request new applications, and allocate seats strictly within their own active tenant(s).
- **Tenant Member**: Access allocated applications via the Tenant Dashboard without user-management privileges.

## Statuses

- `PENDING`: Newly registered tenant awaiting Nexa Admin approval.
- `ACTIVE`: Approved tenant; owner membership and `TENANT_OWNER` role assignment are active.
- `SUSPENDED` / `INACTIVE` / `CLOSED`: Access and launch links are blocked immediately.

## Validation Rules

- Tenant owners default automatically to the authenticated `sub` claim; client-supplied owner overrides are ignored.
- Parent subscriber must be `ACTIVE` before a child tenant can be activated.
- One user identity has at most one membership per tenant (`TenantUser_tenantId_userId_key`).
- Users cannot be allocated to a tenant's application unless they are an `ACTIVE` member of that exact tenant (`TENANT_ISOLATION_VIOLATION`).

## Troubleshooting

- **`TENANT_ISOLATION_VIOLATION` when allocating a user**: Approve the user's pending tenant membership first so their `TenantUser.status` becomes `ACTIVE`.
- **`SUBSCRIBER_NOT_ACTIVE` when approving a tenant**: Approve the parent subscriber in Pending Approvals before approving its tenant.
