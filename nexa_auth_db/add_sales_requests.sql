-- Purpose: Additive, idempotent schema for SalesRequest inside nexa_app_manager.
-- Preserves all existing tables, columns, IDs, and records across nexa_app_manager and nexa_auth.

CREATE TABLE IF NOT EXISTS nexa_app_manager.sales_requests (
    "id" TEXT NOT NULL,
    "requestNumber" TEXT NOT NULL,
    "idempotencyKey" TEXT NULL,
    "applicationId" TEXT NOT NULL,
    "applicationCode" TEXT NOT NULL,
    "applicationName" TEXT NOT NULL,
    "packageId" TEXT NOT NULL,
    "packageCode" TEXT NOT NULL,
    "packageName" TEXT NOT NULL,
    "billingCycle" TEXT NOT NULL DEFAULT 'MONTHLY',
    "pricingModel" TEXT NULL,
    "requestedSeats" INTEGER NOT NULL DEFAULT 1,
    "quotedPrice" NUMERIC(18, 2) NULL,
    "currency" TEXT NOT NULL DEFAULT 'USD',
    "customerMode" TEXT NOT NULL DEFAULT 'NEW_CUSTOMER',
    "accountType" TEXT NOT NULL DEFAULT 'BUSINESS',
    "businessName" TEXT NULL,
    "contactName" TEXT NULL,
    "contactEmail" TEXT NOT NULL,
    "contactPhone" TEXT NULL,
    "contactDetails" TEXT NULL,
    "notes" TEXT NULL,
    "source" TEXT NOT NULL DEFAULT 'PUBLIC_CATALOG',
    "customerRelationship" TEXT NOT NULL DEFAULT 'UNKNOWN',
    "verifiedUserId" TEXT NULL,
    "verifiedSubscriberId" TEXT NULL,
    "verifiedTenantId" TEXT NULL,
    "suggestedSubscriberId" TEXT NULL,
    "suggestedTenantId" TEXT NULL,
    "status" TEXT NOT NULL DEFAULT 'NEW',
    "assignedToUserId" TEXT NULL,
    "internalNotes" TEXT NULL,
    "lastContactedAt" TIMESTAMP(3) NULL,
    "nextFollowUpAt" TIMESTAMP(3) NULL,
    "rejectionReason" TEXT NULL,
    "convertedSubscriberId" TEXT NULL,
    "convertedTenantId" TEXT NULL,
    "convertedAccessRequestId" TEXT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "sales_requests_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "sales_requests_requestNumber_key" UNIQUE ("requestNumber")
);

CREATE UNIQUE INDEX IF NOT EXISTS "sales_requests_idempotencyKey_key"
    ON nexa_app_manager.sales_requests("idempotencyKey")
    WHERE "idempotencyKey" IS NOT NULL;

CREATE INDEX IF NOT EXISTS "sales_requests_status_idx"
    ON nexa_app_manager.sales_requests("status", "createdAt" DESC);

CREATE INDEX IF NOT EXISTS "sales_requests_email_idx"
    ON nexa_app_manager.sales_requests(LOWER("contactEmail"));

CREATE INDEX IF NOT EXISTS "sales_requests_app_pkg_idx"
    ON nexa_app_manager.sales_requests("applicationId", "packageId");

CREATE INDEX IF NOT EXISTS "sales_requests_assigned_idx"
    ON nexa_app_manager.sales_requests("assignedToUserId");

CREATE INDEX IF NOT EXISTS "sales_requests_relationship_idx"
    ON nexa_app_manager.sales_requests("customerRelationship");
