-- Purpose: Ensure NexaAuth lookup tables exist and insert missing application lookup categories and values.
-- Additive and idempotent: existing tables, values, IDs, customizations, and inactive flags are preserved.

CREATE SCHEMA IF NOT EXISTS nexa_auth;

CREATE TABLE IF NOT EXISTS nexa_auth."LookupCategory" (
    "id" UUID NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "description" TEXT,
    "isSystem" BOOLEAN NOT NULL DEFAULT false,
    "isActive" BOOLEAN NOT NULL DEFAULT true,
    "sortOrder" INTEGER NOT NULL DEFAULT 0,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "LookupCategory_pkey" PRIMARY KEY ("id")
);

CREATE TABLE IF NOT EXISTS nexa_auth."LookupValue" (
    "id" UUID NOT NULL,
    "categoryId" UUID NOT NULL,
    "code" TEXT NOT NULL,
    "displayName" TEXT NOT NULL,
    "description" TEXT,
    "sortOrder" INTEGER NOT NULL DEFAULT 0,
    "isDefault" BOOLEAN NOT NULL DEFAULT false,
    "isSystem" BOOLEAN NOT NULL DEFAULT false,
    "isActive" BOOLEAN NOT NULL DEFAULT true,
    "metadata" JSONB,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "LookupValue_pkey" PRIMARY KEY ("id")
);

CREATE TABLE IF NOT EXISTS nexa_auth."LookupTranslation" (
    "id" UUID NOT NULL,
    "lookupValueId" UUID NOT NULL,
    "languageCode" TEXT NOT NULL,
    "displayName" TEXT NOT NULL,
    "description" TEXT,
    CONSTRAINT "LookupTranslation_pkey" PRIMARY KEY ("id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "LookupCategory_code_key" ON nexa_auth."LookupCategory"("code");
CREATE INDEX IF NOT EXISTS "LookupValue_categoryId_sortOrder_idx" ON nexa_auth."LookupValue"("categoryId", "sortOrder");
CREATE UNIQUE INDEX IF NOT EXISTS "LookupValue_categoryId_code_key" ON nexa_auth."LookupValue"("categoryId", "code");
CREATE UNIQUE INDEX IF NOT EXISTS "LookupTranslation_lookupValueId_languageCode_key" ON nexa_auth."LookupTranslation"("lookupValueId", "languageCode");

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_namespace n ON n.oid = c.connamespace
        WHERE n.nspname = 'nexa_auth' AND c.conname = 'LookupValue_categoryId_fkey'
    ) THEN
        ALTER TABLE nexa_auth."LookupValue" ADD CONSTRAINT "LookupValue_categoryId_fkey"
            FOREIGN KEY ("categoryId") REFERENCES nexa_auth."LookupCategory"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint c
        JOIN pg_namespace n ON n.oid = c.connamespace
        WHERE n.nspname = 'nexa_auth' AND c.conname = 'LookupTranslation_lookupValueId_fkey'
    ) THEN
        ALTER TABLE nexa_auth."LookupTranslation" ADD CONSTRAINT "LookupTranslation_lookupValueId_fkey"
            FOREIGN KEY ("lookupValueId") REFERENCES nexa_auth."LookupValue"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
END $$;

INSERT INTO nexa_auth."LookupCategory"
    ("id", "code", "name", "description", "isSystem", "isActive", "sortOrder", "createdAt", "updatedAt")
VALUES
    (gen_random_uuid(), 'APPLICATION_STATUS', 'Application Status', 'Lifecycle status for a registered application.', true, true, 120, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
    (gen_random_uuid(), 'APPLICATION_CATEGORY', 'Application Category', 'Business category for a registered application.', true, true, 130, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
    (gen_random_uuid(), 'APPLICATION_TYPE', 'Application Type', 'Technical type for a registered application.', true, true, 140, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
    (gen_random_uuid(), 'INITIATIVE_TYPE', 'Initiative Type', 'Business initiative classification for an application.', true, true, 150, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
    (gen_random_uuid(), 'PACKAGE_TIER', 'Package Tier', 'Package type classification for application packages.', true, true, 160, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
    (gen_random_uuid(), 'SUBSCRIBER_TYPE', 'Subscriber Type', 'Classification of individual or organization subscribers.', true, true, 170, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
ON CONFLICT ("code") DO NOTHING;

WITH seed("categoryCode", "code", "displayName", "sortOrder", "isDefault") AS (
    VALUES
        ('APPLICATION_STATUS', 'DRAFT', 'Draft', 10, true),
        ('APPLICATION_STATUS', 'ACTIVE', 'Active', 20, false),
        ('APPLICATION_STATUS', 'PUBLISHED', 'Published', 25, false),
        ('APPLICATION_STATUS', 'INACTIVE', 'Inactive', 30, false),
        ('APPLICATION_STATUS', 'SUSPENDED', 'Suspended', 40, false),
        ('APPLICATION_STATUS', 'DISABLED', 'Disabled', 45, false),
        ('APPLICATION_STATUS', 'RETIRED', 'Retired', 50, false),
        ('APPLICATION_STATUS', 'ARCHIVED', 'Archived', 60, false),
        ('APPLICATION_CATEGORY', 'IDENTITY_SECURITY', 'Identity & Security', 10, false),
        ('APPLICATION_CATEGORY', 'PRODUCTIVITY', 'Productivity', 20, false),
        ('APPLICATION_CATEGORY', 'AI_ML', 'Artificial Intelligence & Machine Learning', 30, false),
        ('APPLICATION_CATEGORY', 'PROJECT_MANAGEMENT', 'Project Management', 40, false),
        ('APPLICATION_CATEGORY', 'HUMAN_RESOURCES', 'Human Resources', 50, false),
        ('APPLICATION_CATEGORY', 'FINANCE', 'Finance & Accounting', 60, false),
        ('APPLICATION_CATEGORY', 'HEALTHCARE', 'Healthcare', 70, false),
        ('APPLICATION_CATEGORY', 'COMMUNICATION', 'Communication', 80, false),
        ('APPLICATION_CATEGORY', 'NOTIFICATION', 'Notification Services', 90, false),
        ('APPLICATION_CATEGORY', 'DEVELOPER_TOOLS', 'Developer Tools', 100, false),
        ('APPLICATION_CATEGORY', 'INFRASTRUCTURE', 'Infrastructure Management', 110, false),
        ('APPLICATION_CATEGORY', 'DATA_ANALYTICS', 'Data & Analytics', 120, false),
        ('APPLICATION_CATEGORY', 'BUSINESS_MANAGEMENT', 'Business Management', 130, false),
        ('APPLICATION_CATEGORY', 'EDUCATION', 'Education', 140, false),
        ('APPLICATION_CATEGORY', 'OTHER', 'Other', 150, false),
        ('APPLICATION_TYPE', 'WEB_APP', 'Web Application', 10, false),
        ('APPLICATION_TYPE', 'MOBILE_APP', 'Mobile Application', 20, false),
        ('APPLICATION_TYPE', 'DESKTOP_APP', 'Desktop Application', 30, false),
        ('APPLICATION_TYPE', 'API_SERVICE', 'API Service', 40, false),
        ('APPLICATION_TYPE', 'BACKGROUND_SERVICE', 'Background Service', 50, false),
        ('APPLICATION_TYPE', 'MICROSERVICE', 'Microservice', 60, false),
        ('APPLICATION_TYPE', 'LIBRARY', 'Shared Library', 70, false),
        ('APPLICATION_TYPE', 'PLATFORM', 'Platform', 80, false),
        ('APPLICATION_TYPE', 'CLI_TOOL', 'Command Line Tool', 90, false),
        ('APPLICATION_TYPE', 'OTHER', 'Other', 100, false),
        ('INITIATIVE_TYPE', 'PROJECT', 'Project', 10, true),
        ('INITIATIVE_TYPE', 'PRODUCT', 'Product', 20, false),
        ('INITIATIVE_TYPE', 'IMPLEMENTATION', 'Implementation', 30, false),
        ('INITIATIVE_TYPE', 'POC', 'Proof of Concept', 40, false),
        ('INITIATIVE_TYPE', 'PILOT', 'Pilot', 50, false),
        ('INITIATIVE_TYPE', 'CUSTOMER_SOLUTION', 'Customer Solution', 60, false),
        ('INITIATIVE_TYPE', 'INTERNAL', 'Internal Initiative', 70, false),
        ('INITIATIVE_TYPE', 'DEMO', 'Demonstration', 80, false),
        ('INITIATIVE_TYPE', 'SUPPORT', 'Support', 90, false),
        ('INITIATIVE_TYPE', 'OTHER', 'Other', 100, false),
        ('PACKAGE_TIER', 'BASIC', 'Basic', 10, false),
        ('PACKAGE_TIER', 'ADVANCED', 'Advanced', 20, false),
        ('PACKAGE_TIER', 'PREMIUM', 'Premium', 30, false),
        ('PACKAGE_TIER', 'ENTERPRISE', 'Enterprise', 40, false),
        ('PACKAGE_TIER', 'CUSTOM', 'Custom', 50, false),
        ('SUBSCRIBER_TYPE', 'INDIVIDUAL', 'Individual', 10, true),
        ('SUBSCRIBER_TYPE', 'ORGANIZATION', 'Organization', 20, false)
)
INSERT INTO nexa_auth."LookupValue"
    ("id", "categoryId", "code", "displayName", "sortOrder", "isDefault", "isSystem", "isActive", "createdAt", "updatedAt")
SELECT gen_random_uuid(), category."id", seed."code", seed."displayName", seed."sortOrder", seed."isDefault", true, true, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
FROM seed
JOIN nexa_auth."LookupCategory" AS category ON category."code" = seed."categoryCode"
ON CONFLICT ("categoryId", "code") DO NOTHING;
