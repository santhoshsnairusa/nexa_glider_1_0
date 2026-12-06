---
projectCode: nexa-manager
moduleCode: applications
topicSlug: application-registration
title: Application Registration & Status Lifecycle
summary: Register new Nexa applications, enforce lookup-backed status transitions, assign scoped owners, and gate public catalog publication behind ACTIVE status.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - APPLICATION_ADMIN
tags:
  - applications
  - registration
  - status-workflow
  - lookups
  - publication
contentVersion: 1.2.0
updatedAt: 2026-12-03
workflowDiagramId: application-lifecycle
relatedTopics:
  - nexa-manager/packages-features/packages-and-features
  - nexa-manager/approvals/approval-workflows
  - nexa-auth/access/application-access
---

## Overview

Application Registration is the authoritative catalog entry point for every Nexa product, service, or internal initiative. New applications receive an immutable, concurrency-safe application code (`{COMPANY}-{SHORT_CODE}-{SEQUENCE}`) generated on the backend via `ICodeSequenceGenerator` and `ApplicationCodeSequence`.

## Prerequisites

- Authenticated session with `AppsAdminAccess` policy authorization.
- Active lookup values configured in `APPLICATION_CATEGORY`, `APPLICATION_TYPE`, `INITIATIVE_TYPE`, and `APPLICATION_STATUS`.
- Valid HTTPS URL and logo URL when specifying external launch or branding assets.

## Step-by-Step Procedure

1. Open **Applications** in Nexa Apps Manager and click **New application**.
2. Enter the application name, description, launch URL, and lookup classifications.
3. Leave the **Active** checkbox unchecked to create the application as `DRAFT`, or check **Active** to create it as `ACTIVE`.
4. Click **Save**; the backend assigns the application code and defaults ownership to the authenticated creator.
5. To publish or transition status later, open **Edit application**, pick an allowed transition from the lookup-backed **Status** selector, and adjust **Publication status** once the application is `ACTIVE` or `PUBLISHED`.

## Roles

> Note: Role tags in the help portal are informational only. All authorization checks are enforced server-side.

- **Platform Super Admin / Nexa Admin**: Create applications, view all applications in scope, reassign owners across permitted users, and transition lifecycle statuses.
- **Application Admin**: Edit applications and manage scoped application-user associations strictly within assigned applications and tenants.

## Statuses

| Status | Allowed Next Transitions | Publication Allowed |
| --- | --- | --- |
| `DRAFT` | `ACTIVE` | No |
| `ACTIVE` | `PUBLISHED`, `SUSPENDED`, `DISABLED`, `RETIRED`, `ARCHIVED` | Yes |
| `PUBLISHED` | `ACTIVE`, `SUSPENDED`, `DISABLED`, `RETIRED`, `ARCHIVED` | Yes |
| `SUSPENDED` | `ACTIVE`, `DISABLED`, `RETIRED`, `ARCHIVED` | No |
| `DISABLED` | `ACTIVE`, `RETIRED`, `ARCHIVED` | No |
| `RETIRED` | `ARCHIVED` | No |
| `ARCHIVED` | Terminal (read-only) | No |

## Validation Rules

- New applications default to `DRAFT` when status is omitted and accept only `DRAFT` or `ACTIVE` on creation.
- `Publication status` and `Public visibility` cannot be enabled until the application status is `ACTIVE` or `PUBLISHED`.
- Every status change and owner reassignment records an immutable `STATUS_CHANGE` or `OWNER_CHANGE` entry in `catalog_audit_logs`.
- URLs must be well-formed HTTP/HTTPS URLs; invalid fields return specific error codes (`INVALID_URL`, `INVALID_LOGO_URL`, `INVALID_STATUS`, `INVALID_LOOKUP_ID`).

## Troubleshooting

- **"One or more application fields are invalid"**: Check that URL fields include `https://` and that selected lookup values are still active in `nexa_auth`.
- **Cannot see Publication controls in Edit dialog**: Transition the application from `DRAFT` to `ACTIVE` first; publication controls activate automatically once `ACTIVE`.
- **Owner displays as UUID**: Ensure the updated `.NET` API is running so owner details are enriched from `nexa_auth."User"`.
