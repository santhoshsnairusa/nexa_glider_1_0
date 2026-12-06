---
projectCode: nexa-manager
moduleCode: approvals
topicSlug: approval-workflows
title: Pending Approvals & Audit History
summary: Review subscriber, tenant, and individual application access requests with comments, prevent duplicate or repeated decisions, and inspect approval history.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - APPLICATION_ADMIN
tags:
  - approvals
  - governance
  - audit-history
  - activation
contentVersion: 1.0.0
updatedAt: 2026-12-03
workflowDiagramId: onboarding-approval
relatedTopics:
  - nexa-manager/subscribers/subscriber-onboarding
  - nexa-manager/tenants/tenant-management
  - nexa-manager/subscriptions/subscriptions-and-seats
---

## Overview

The **Pending Approvals** queue (`/approvals`) gives authorized Nexa Application Administrators a single review workflow for subscriber profiles, tenant activations, and individual application access requests. Every decision records the approver ID, timestamp, status transition, and reviewer comments in `approval_history` and `catalog_audit_logs`.

## Prerequisites

- Authenticated administrator satisfying the backend `AppsAdminAccess` authorization policy.

## Step-by-Step Procedure

1. Open **Approval center** (`/approvals`) in Nexa Apps Manager.
2. Use the status filter (defaults to `PENDING`) and switch between **Subscribers**, **Tenants**, **Application requests**, and **Approval history**.
3. Click **View** on any row to inspect owner details, package selection, and timestamps.
4. Approve the **Subscriber** first (transitions `PENDING` → `ACTIVE`), then approve the **Tenant** (activates owner `TenantUser` and `TENANT_OWNER` role).
5. On the **Application requests** tab, approve or reject each requested application independently with comments; approving activates the subscription, materializes `subscription_entitlements`, and grants the tenant owner an `ACTIVE` allocation.

## Roles

- **Nexa Application Administrator (`AppsAdminAccess`)**: Required on the backend for all `/api/apps/approvals/*` endpoints.

## Statuses

- **Subscribers**: `PENDING` → `ACTIVE` or `REJECTED`.
- **Tenants**: `PENDING` → `ACTIVE` or `CLOSED`.
- **Application access requests**: `PENDING` → `APPROVED` or `REJECTED`.

## Validation Rules

- Repeated approval or rejection of any already-processed record is rejected server-side with `ALREADY_PROCESSED` (HTTP 409).
- Partial unique index `ApplicationAccessRequest_pending_unique_idx` prevents duplicate `PENDING` requests for the same `(applicationId, tenantId, userId)`.
- Rejections require reviewer comments in the UI and persist reviewer identity and timestamp on the backend.

## Troubleshooting

- **`TENANT_NOT_ACTIVE` when approving an application request**: Approve the parent tenant on the **Tenants** tab before approving its individual application requests.
- **`403 Forbidden` on `/api/apps/approvals/pending`**: Confirm the signed-in account holds an active platform or application administrator role in `nexa_auth`.
