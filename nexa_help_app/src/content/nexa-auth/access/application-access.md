---
projectCode: nexa-auth
moduleCode: access
topicSlug: application-access
title: Runtime Application Access & Tenant Dashboard Launches
summary: How the Tenant Dashboard displays authorized applications, retrieves launch URLs from the application registry, and enforces backend launch validation.
roles:
  - SUBSCRIBER
  - TENANT_OWNER
  - TENANT_ADMIN
  - APPLICATION_USER
tags:
  - access
  - launch-url
  - dashboard
  - entitlements
  - security
contentVersion: 1.1.0
updatedAt: 2026-12-03
workflowDiagramId: access-validation
relatedTopics:
  - nexa-manager/subscriptions/subscriptions-and-seats
  - nexa-manager/tenants/tenant-management
  - nexa-auth/roles/roles-and-permissions
---

## Overview

Authorized users access their approved applications from the **Tenant Dashboard** (`/dashboard`). Each application card displays the application name, icon, package, status, expiry date, and a **Launch** button whose target URL originates exclusively from the validated application registry (`Application.url`).

## Prerequisites

- Active user identity in `nexa_auth`.
- Active tenant membership in `nexa_auth."TenantUser"`.
- Approved, active, and unexpired `ApplicationSubscription` and `ApplicationUserAllocation` in `app_service`.

## Step-by-Step Procedure

1. Sign in and open **Overview** (`/dashboard`).
2. Inspect **My Applications** to view approved and requested applications across all tenants linked to your identity.
3. Click **Launch** on any `ACTIVE` application; the dashboard calls `GET /api/apps/dashboard/tenants/{tenantId}/applications/{applicationId}/authorize` on the backend before opening the registry launch URL.
4. Use **Request Applications** to submit additional multi-application requests (`PENDING`) or **Manage Users** (for tenant admins) to allocate seats.

## Roles

- **Subscriber / Application User**: Launch approved active applications across one or more tenants using one identity.
- **Tenant Owner / Tenant Admin**: Launch approved applications, manage tenant users, and request additional applications.

## Statuses

| Access Status | Launch Link Visible | Backend Launch Result |
| --- | --- | --- |
| `ACTIVE` | Yes (when registry URL is configured) | `200 OK` with validated registry `launchUrl` |
| `PENDING` | Hidden | `403 Forbidden` (`SUBSCRIPTION_INACTIVE` / `ACCESS_DENIED`) |
| `REJECTED` | Hidden | `403 Forbidden` (`ACCESS_DENIED`) |
| `SUSPENDED` | Hidden | `403 Forbidden` (`SUBSCRIPTION_INACTIVE` / `TENANT_NOT_ACTIVE`) |
| `EXPIRED` | Hidden | `403 Forbidden` (`SUBSCRIPTION_EXPIRED` / `ACCESS_EXPIRED`) |

## Validation Rules

- Hiding launch links in the UI is never sufficient on its own; both `/api/apps/dashboard/tenants/{tenantId}/applications/{applicationId}/authorize` and `/api/apps/access/validate` verify tenant membership, application status, subscription status, expiry, and approved allocation server-side.
- Feature-level access additionally checks `POST /api/apps/entitlements/check` against `subscription_entitlements` and metered usage limits.
- **Help Portal Authorization**: Help documentation (`GET /api/v1/help/registry` and `GET /api/v1/help/projects/{projectCode}/authorize`) requires an authenticated active user session and is authorized strictly per corresponding application (application owner, assigned `ApplicationUser`, active approved `ApplicationUserAllocation` with active tenant and subscription, active `UserApplicationAccess`, or platform administrator). Once authorized for an application, all modules, sub-modules, topics, and details under that application are accessible without further restriction.

## Troubleshooting

- **Application is `ACTIVE` but Launch button is hidden**: Confirm the application has a valid `url` configured in **Applications → Edit application**.
- **`LAUNCH_URL_NOT_CONFIGURED` or `ACCESS_EXPIRED` on launch**: Ask an administrator to configure the application registry URL or renew the tenant subscription.
