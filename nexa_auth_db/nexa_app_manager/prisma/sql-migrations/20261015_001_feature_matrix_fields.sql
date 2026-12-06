ALTER TABLE nexa_app_manager."ApplicationFeature"
    ADD COLUMN IF NOT EXISTS "isAvailableForSubscription" BOOLEAN NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS "isIndependentlySellable" BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS "isOptionalAddon" BOOLEAN NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS "defaultUnit" TEXT;

ALTER TABLE nexa_app_manager."ApplicationPackage"
    ADD COLUMN IF NOT EXISTS "minimumUsers" INTEGER NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS "minimumVessels" INTEGER NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS "maximumVessels" INTEGER;

ALTER TABLE nexa_app_manager."PackageFeatureEntitlement"
    ADD COLUMN IF NOT EXISTS "inclusionStatus" TEXT NOT NULL DEFAULT 'EXCLUDED',
    ADD COLUMN IF NOT EXISTS "addonPrice" DECIMAL(12,2),
    ADD COLUMN IF NOT EXISTS "billingCycle" TEXT,
    ADD COLUMN IF NOT EXISTS "notes" TEXT,
    ADD COLUMN IF NOT EXISTS "displayOrder" INTEGER NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS "createdBy" TEXT NOT NULL DEFAULT 'system',
    ADD COLUMN IF NOT EXISTS "updatedBy" TEXT NOT NULL DEFAULT 'system';

UPDATE nexa_app_manager."PackageFeatureEntitlement"
SET "inclusionStatus" = CASE WHEN "enabled" THEN 'INCLUDED' ELSE 'EXCLUDED' END
WHERE "inclusionStatus" = 'EXCLUDED';

ALTER TABLE nexa_app_manager."PackageFeatureEntitlement"
    ALTER COLUMN "inclusionStatus" SET DEFAULT 'INCLUDED';

CREATE INDEX IF NOT EXISTS "PackageFeatureEntitlement_packageId_displayOrder_idx"
    ON nexa_app_manager."PackageFeatureEntitlement"("packageId", "displayOrder");
