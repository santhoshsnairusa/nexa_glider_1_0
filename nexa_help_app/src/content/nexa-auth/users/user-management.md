---
projectCode: nexa-auth
moduleCode: users
topicSlug: user-management
title: User Identity, Search & Multi-Application Access
summary: Understand how a single NexaAuth user identity authenticates across multiple authorized applications, tenants, and administrative workflows.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - TENANT_ADMIN
  - SUBSCRIBER
tags:
  - users
  - identity
  - authentication
  - search
contentVersion: 1.1.0
updatedAt: 2026-12-03
relatedTopics:
  - nexa-auth/roles/roles-and-permissions
  - nexa-auth/access/application-access
  - nexa-manager/tenants/tenant-management
---

## Overview

`nexa_auth_service` is the single source of truth for user identities (`nexa_auth."User"`), credentials, password resets, and session tokens. A single user identity can belong to multiple tenants (at most one membership per tenant) and hold allocations across multiple authorized applications.

## Prerequisites

- Active account in `nexa_auth."User"` with `status = 'ACTIVE'`.
- Valid JWT access token whose `authVersion` matches the user record.

## Step-by-Step Procedure

1. Register or create a user through `nexa_auth_app` or `POST /api/auth/users`.
2. Search active users by name or email via the debounced user selector (`GET /api/auth/users/search` or scoped `/api/apps/{id}/users/eligible`).
3. Invite registered users into a tenant from **Manage Users** in the Tenant Dashboard.
4. Remove an application-user association when needed; removing an association never deletes the underlying `nexa_auth` user account.

## Roles

- **Platform / Nexa Admin**: Search active Nexa users, application admins, and subscribers within permitted scope.
- **Application Admin**: Search only active users belonging to the current application and permitted tenant(s).
- **Tenant Admin**: Invite and approve registered users into their own active tenant.

## Statuses

- `PENDING`: Newly registered user pending verification or activation.
- `ACTIVE`: Permitted to authenticate and hold tenant memberships or application allocations.
- `SUSPENDED` / `DISABLED`: Rejected immediately during JWT `OnTokenValidated` checks.

## Validation Rules

- Passwords are stored as bcrypt hashes; never logged or returned in API responses or URLs.
- Help URLs and redirects must never include credentials, access tokens, refresh tokens, emails, or personal identifiers.
- Changing password or disabling a user increments `authVersion`, immediately invalidating existing bearer tokens.

## Troubleshooting

- **User does not appear in application user selector**: Confirm the user's status is `ACTIVE`, their user type is not excluded (such as `GUEST`), and they fall within the administrator's permitted tenant/application scope.
- **`401 Unauthorized` after password change**: Re-authenticate to obtain a fresh access token with the updated `authVersion`.
