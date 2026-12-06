---
projectCode: nexa-legacy-portal
moduleCode: migration
topicSlug: legacy-portal-migration
title: Legacy Next.js Admin Portal Archive Notice
summary: Historical migration guide for workflows moved from the archived Next.js portal into Nexa Apps Manager and NexaService .NET API.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
tags:
  - archived
  - migration
  - legacy
contentVersion: 1.0.0
updatedAt: 2026-11-30
relatedTopics:
  - nexa-manager/applications/application-registration
  - nexa-manager/packages-features/packages-and-features
---

## Overview

The Next.js administration portal has been archived in favor of the React/Vite **Nexa Apps Manager** backed by the central `.NET 10` `nexa_service_api`. This archived documentation remains accessible via the explicit **Show archived projects** filter for historical reference.

## Prerequisites

- Verify active endpoints in `nexa_service_api` before deprecating remaining legacy links.

## Step-by-Step Procedure

1. Use `nexa_manager_app` for Applications, Releases, Features, Packages, Subscriptions, Lookups, Onboarding, and Pending Approvals.
2. Update any bookmarked URLs to point to the React/Vite Manager and Help origins configured via runtime environment variables.

## Roles

- **Platform Super Admin / Nexa Admin**: Reference archived migration mapping during rollout.

## Statuses

- `ARCHIVED`: Retained read-only for audit and migration reference.

## Validation Rules

- Do not create new features or workflows in archived Next.js modules; add all new capabilities to `.NET` + React/Vite.

## Troubleshooting

- **Cannot find this guide on the main dashboard**: Enable **Show archived projects** on the Help Portal dashboard or navigate directly via `/help/nexa-legacy-portal`.
