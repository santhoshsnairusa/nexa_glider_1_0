-- ============================================================================
-- 20261013_001_catalog_platform -- POST-MIGRATION: constraints + backfill
-- Run AFTER 20261013_001_catalog_platform.sql (or after `prisma db push`).
-- Idempotent. Non-destructive: no DROP of populated tables/columns.
-- ============================================================================

-- Type-safe package item references: exactly the reference matching itemType.
DO $$ BEGIN
  ALTER TABLE "package_items" ADD CONSTRAINT "package_items_type_ref_chk" CHECK (
    ("itemType" = 'FEATURE'     AND "featureId" IS NOT NULL AND "bundledApplicationId" IS NULL AND "serviceId" IS NULL) OR
    ("itemType" = 'APPLICATION' AND "bundledApplicationId" IS NOT NULL AND "featureId" IS NULL AND "serviceId" IS NULL
                                AND "inclusionMode" IN ('FULL_APPLICATION','SELECTED_FEATURES')) OR
    ("itemType" = 'SERVICE'     AND "serviceId" IS NOT NULL AND "featureId" IS NULL AND "bundledApplicationId" IS NULL)
  );
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
  ALTER TABLE "package_items" ADD CONSTRAINT "package_items_no_self_parent_chk" CHECK ("parentItemId" IS NULL OR "parentItemId" <> "id");
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
  ALTER TABLE "ApplicationFeature" ADD CONSTRAINT "ApplicationFeature_no_self_parent_chk" CHECK ("parentFeatureId" IS NULL OR "parentFeatureId" <> "id");
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
  ALTER TABLE "catalog_prices" ADD CONSTRAINT "catalog_prices_type_ref_chk" CHECK (
    ("entityType" = 'FEATURE' AND "featureId" IS NOT NULL) OR
    ("entityType" = 'APPLICATION' AND "applicationId" IS NOT NULL) OR
    ("entityType" = 'SERVICE' AND "serviceId" IS NOT NULL)
  );
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
  ALTER TABLE "application_services" ADD CONSTRAINT "application_services_pricing_model_chk" CHECK (
    "pricingModel" IN ('FREE','INCLUDED','ONE_TIME','MONTHLY','YEARLY','PER_USER','PER_HOUR','PER_REQUEST','CUSTOM_QUOTE')
  );
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

DO $$ BEGIN
  ALTER TABLE "application_services" ADD CONSTRAINT "application_services_price_nonneg_chk" CHECK ("basePrice" >= 0);
EXCEPTION WHEN duplicate_object THEN NULL; END $$;

-- Service codes unique per application, and unique among global services.
CREATE UNIQUE INDEX IF NOT EXISTS "application_services_app_code_uq"
  ON "application_services" ("applicationId", "serviceCode") WHERE "applicationId" IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS "application_services_global_code_uq"
  ON "application_services" ("serviceCode") WHERE "applicationId" IS NULL;

-- Only one open (non-closed) independent price per entity+currency.
CREATE UNIQUE INDEX IF NOT EXISTS "catalog_prices_open_uq"
  ON "catalog_prices" ("entityType", COALESCE("featureId", ''), COALESCE("applicationId", ''), COALESCE("serviceId"::text, ''), "currency")
  WHERE "effectiveUntil" IS NULL;

-- ---------------------------------------------------------------------------
-- Backfill (preserves existing behaviour)
-- ---------------------------------------------------------------------------
-- Packages that were ACTIVE were already eligible for the legacy publish flow -> mark PUBLISHED.
UPDATE "ApplicationPackage" SET "publicationStatus" = 'PUBLISHED', "publishedAt" = COALESCE("publishedAt", NOW())
  WHERE "status" = 'ACTIVE' AND "publicationStatus" = 'DRAFT';

-- Infer tier from legacy package codes.
UPDATE "ApplicationPackage" SET "tier" = UPPER("packageCode")
  WHERE "tier" = 'CUSTOM' AND UPPER("packageCode") IN ('BASIC','ADVANCED','PREMIUM','ENTERPRISE');

-- Applications that already have a current pricing publication are considered published but stay
-- NOT publicly listed until an administrator explicitly sets public visibility.
UPDATE "Application" a SET "publicationStatus" = 'PUBLISHED', "publishedAt" = COALESCE(a."publishedAt", NOW())
  WHERE a."publicationStatus" = 'DRAFT'
    AND EXISTS (SELECT 1 FROM "PackagePublication" p WHERE p."applicationId" = a."id" AND p."isCurrent" = true);

-- Released legacy versions become public release history.
UPDATE "ApplicationRelease" SET "isPublic" = true WHERE "status" = 'RELEASED' AND "isPublic" = false;

-- Superseded legacy publications.
UPDATE "PackagePublication" SET "status" = 'SUPERSEDED' WHERE "isCurrent" = false AND "status" = 'PUBLISHED';

-- Existing subscriptions: record subscriber count for display.
UPDATE "ApplicationSubscription" SET "userCount" = "licensedUserLimit" WHERE "userCount" IS NULL;
