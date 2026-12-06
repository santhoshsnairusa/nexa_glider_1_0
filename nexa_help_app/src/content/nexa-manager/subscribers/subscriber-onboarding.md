---
projectCode: nexa-manager
moduleCode: subscribers
topicSlug: subscriber-onboarding
title: Subscriber Registration & Application Selection
summary: Register individual or organization subscribers, default tenant ownership to the authenticated user, and submit multi-application access requests in PENDING status.
roles:
  - SUBSCRIBER
  - TENANT_ADMIN
  - PLATFORM_SUPER_ADMIN
tags:
  - subscribers
  - onboarding
  - registration
  - applications
contentVersion: 1.0.0
updatedAt: 2026-12-03
workflowDiagramId: onboarding-approval
relatedTopics:
  - nexa-manager/tenants/tenant-management
  - nexa-manager/approvals/approval-workflows
  - nexa-manager/subscriptions/subscriptions-and-seats
---

## Overview

Subscriber onboarding enables authenticated Nexa identity users to register either an **Individual** or **Organization** subscriber profile, create an initial tenant, and request access to multiple eligible applications in a single submission.

## Prerequisites

- An active user account in `nexa_auth_service`.
- Active `SUBSCRIBER_TYPE` lookup values (`INDIVIDUAL`, `ORGANIZATION`).
- At least one `ACTIVE` or `PUBLISHED` application registered in `app_service`.

## Step-by-Step Procedure

1. Navigate to **Registration** (`/onboarding`) in Nexa Apps Manager.
2. Select **Subscriber type** from the lookup-backed selector (`Individual` or `Organization`).
3. Enter the subscriber display name, organization name (required for `Organization`), contact email, and initial tenant name.
4. Verify that **Tenant owner** defaults to the authenticated user (read-only).
5. Select one or more eligible applications loaded from `app_service` and choose the preferred package for each selected application.
6. Click **Submit registration**; the subscriber, initial tenant, and every selected application request are created with `PENDING` status and logged to `approval_history`.

## Roles

- **Authenticated User / Subscriber**: Submit new individual or organization subscriber registrations and create additional tenants under owned subscribers.
- **Nexa Application Administrator**: Review, approve, or reject pending subscriber registrations in Pending Approvals.

## Statuses

- `PENDING`: Submitted and awaiting administrator review; no runtime application access is granted yet.
- `ACTIVE`: Approved by an administrator; permits tenant activation and additional tenant creation.
- `REJECTED`: Denied with reviewer comments; cannot activate tenants.
- `SUSPENDED`: Temporarily blocked from activating new access.

## Validation Rules

- `SubscriberType` must match an active `SUBSCRIBER_TYPE` lookup value.
- `OrganizationName` is mandatory when `SubscriberType` is `ORGANIZATION`.
- Partial unique index `subscribers_owner_type_active_key` prevents duplicate `PENDING` or `ACTIVE` subscriber registrations of the same type for the same owner.
- Selected applications must be `ACTIVE` or `PUBLISHED` in `app_service`.

## Troubleshooting

- **`DUPLICATE_SUBSCRIBER` conflict**: Your account already has an active or pending subscriber registration of that type. Switch to the **Create additional tenant** tab instead.
- **No eligible applications listed**: Confirm applications are marked `ACTIVE` or `PUBLISHED` in Applications and have active packages.
