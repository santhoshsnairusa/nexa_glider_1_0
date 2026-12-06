---
projectCode: nexa-manager
moduleCode: packages-features
topicSlug: packages-and-features
title: Packages, Features & Automatic Code Generation
summary: Configure application features with auto-generated type prefixes and suggestions, and manage packages with concurrency-safe immutable PKG codes.
roles:
  - PLATFORM_SUPER_ADMIN
  - NEXA_ADMIN
  - APPLICATION_ADMIN
tags:
  - packages
  - features
  - code-generation
  - pricing
  - lookup
contentVersion: 1.3.0
updatedAt: 2026-12-03
workflowDiagramId: package-feature-generation
relatedTopics:
  - nexa-manager/applications/application-registration
  - nexa-manager/subscriptions/subscriptions-and-seats
  - nexa-manager/subscribers/subscriber-onboarding
---

## Overview

Applications expose commercial capabilities through **Features** and **Packages**. Both use deterministic, backend-backed code generation so codes stay unique, readable, and consistent across all environments.

## Prerequisites

- An existing registered application with a valid application `code`.
- Active package types in the `PACKAGE_TIER` lookup category (`BASIC`, `ADVANCED`, `PREMIUM`, `ENTERPRISE`, `CUSTOM`).

## Step-by-Step Procedure

### Creating a Feature

1. Open an application's detail page and select the **Features** tab.
2. Click **New feature** and choose the **Feature type** (for example, `BOOLEAN`, `FEATURE`, `MODULE`, `NUMERIC_LIMIT`, or `STORAGE_LIMIT`).
3. Confirm the read-only auto-generated **Feature code** (3–4 letter prefix + 4-digit sequence, such as `BOOL-0001`, `FEAT-0001`, or `MOD-0001`).
4. Open **Feature name** to select an existing feature matching the chosen type or type a brand-new feature name, then click **Create**.

### Creating a Package

1. Switch to the **Packages** tab and click **New package**.
2. Select a **Package type** loaded from the `PACKAGE_TIER` lookup service.
3. Review the read-only **Package code** preview formatted as `PKG_{APP_CODE}_{PKG_TYPE}_{SEQUENCE}` (for example, `PKG_AUTH_BSC_0001`).
4. Fill in package name, user limits, pricing, and status, then click **Save**; the backend generates and locks the final code atomically.

## Roles

- **Platform Super Admin / Nexa Admin**: Create, edit, and publish packages and features across applications.
- **Application Admin**: Manage features and packages within assigned applications.

## Statuses

- **Feature statuses**: `DRAFT`, `ACTIVE`, `INACTIVE`, `DEPRECATED`, `RETIRED`.
- **Package statuses**: `DRAFT`, `ACTIVE`, `INACTIVE`, `ARCHIVED`.
- **Publication statuses**: `DRAFT`, `IN_REVIEW`, `PUBLISHED`, `UNPUBLISHED`, `ARCHIVED`.

## Validation Rules

- Package codes follow `PKG_{APP_CODE}_{PKG_TYPE}_{SEQUENCE}` with a 4-digit sequence allocated per `(applicationId, packageType)` via PostgreSQL `ApplicationCodeSequence` atomic upsert.
- Database uniqueness is enforced by `ApplicationPackage_applicationId_packageCode_key`.
- Generated and legacy package codes are **immutable**; any update attempt with a modified `packageCode` is rejected with `PACKAGE_CODE_IMMUTABLE`.
- Feature codes auto-generate when `featureCode` is omitted (`null`), while explicit empty strings still fail validation (`INVALID_FEATURE_CODE`).

## Troubleshooting

- **Package type dropdown is empty**: Verify `PACKAGE_TIER` exists and has active values in `nexa_auth."LookupValue"`.
- **Feature suggestions dropdown does not show items**: Suggestions are scoped to non-retired features matching the selected `FeatureType`; type any custom name to create the first feature of that type.
