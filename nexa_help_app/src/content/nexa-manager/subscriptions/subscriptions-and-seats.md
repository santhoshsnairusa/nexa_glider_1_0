---
projectCode: nexa-manager
moduleCode: subscriptions
topicSlug: subscriptions-and-seats
title: Subscriptions, Seat Limits & Entitlements
summary: Manage application subscriptions, enforce single-user and multi-user licensed seat limits, generate package entitlements, and monitor subscription expiry warnings.
roles:
  - PLATFORM_SUPER_ADMIN
  - TENANT_ADMIN
  - SUBSCRIBER
tags:
  - subscriptions
  - seats
  - entitlements
  - expiry
  - packages
contentVersion: 1.2.0
updatedAt: 2026-12-04
workflowDiagramId: access-validation
relatedTopics:
  - nexa-manager/packages-features/packages-and-features
  - nexa-manager/approvals/approval-workflows
  - nexa-auth/access/application-access
---

## Overview

Application access requires an approved, active, and unexpired subscription bound to a `(tenantId, applicationId)` pair and a valid `ApplicationPackage`. Subscriptions enforce licensed seat limits independently per subscription and materialize feature entitlements in `subscription_entitlements`.

## Prerequisites

- An `ACTIVE` tenant and an `ACTIVE`/`PUBLISHED` application with at least one `ACTIVE` package.
- Administrator approval for newly requested subscriptions.

## Step-by-Step Procedure

1. Open **Subscriptions** (`/subscriptions`) and choose an application from the top selector.
2. View active tenant subscriptions by readable **Tenant name** and **Package name** (hover over any tenant, package, or user label to inspect its underlying UUID in a tooltip), along with remaining seats, status, and expiration badges (subscriptions with ≤20% remaining duration display a warning badge).
3. To create a subscription manually as a platform admin, click **New subscription**, pick a tenant and package by name, set start/end dates and licensed user limit, and click **Create**.
4. Switch to the **Allocations** tab to view user display name, tenant name, package name, role name, approval/status, or revoke individual user seat allocations. Click **Allocate user** to select a subscription by tenant/package name, search active users by name or email, and choose a role by name from the Role dropdown.

## Roles

- **Platform Super Admin / Nexa Admin**: Create, inspect, and revoke subscriptions and allocations across applications.
- **Tenant Admin**: Allocate approved tenant members up to the subscription's licensed user limit.

## Statuses

- `PENDING`: Requested during onboarding; awaiting Nexa Admin approval.
- `ACTIVE`: Approved and within validity window; entitlements and user allocations are permitted.
- `SUSPENDED` / `CANCELLED` / `EXPIRED`: Runtime access, entitlement checks, and dashboard launch links are denied.

## Validation Rules

- **Single-user subscriptions** (`licensedUserLimit = 1`): Only the primary allocated user can occupy the seat; attempts to allocate additional users return `LICENSED_SEAT_LIMIT_EXCEEDED`.
- **Multi-user subscriptions**: Tenant admins may allocate active tenant members up to `min(subscription.LicensedUserLimit, package.MaximumUsers)`.
- **Expiry enforcement**: Expired subscriptions block both new allocations (`SUBSCRIPTION_EXPIRED`) and runtime application launches.
- **Expiration warning threshold**: When remaining duration is ≤20% of the subscription term, the dashboard and subscriptions table highlight an expiring-soon warning.

## Troubleshooting

- **`LICENSED_SEAT_LIMIT_EXCEEDED`**: Revoke an unused allocation or upgrade the subscription's package/seat limit.
- **Subscription not showing on `/subscriptions`**: Ensure `nexa-manager-app` is running the updated bundle that unwraps the `.NET` `{ success, data }` envelope from `GET /api/v1/subscriptions`.
