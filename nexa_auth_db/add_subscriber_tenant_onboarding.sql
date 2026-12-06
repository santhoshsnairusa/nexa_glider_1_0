-- Purpose: Additive, idempotent schema extensions for Subscriber/Tenant Registration,
--          Admin Approval, Access Activation, and Tenant Dashboard.
-- Preserves all existing tables, columns, IDs, and records in nexa_auth and nexa_app_manager.

-- 1. Extend existing nexa_auth."Tenant" with nullable ownership, subscriber link, and approval metadata
ALTER TABLE nexa_auth."Tenant"
    ADD COLUMN IF NOT EXISTS "subscriberId" TEXT NULL,
    ADD COLUMN IF NOT EXISTS "ownerUserId" TEXT NULL,
    ADD COLUMN IF NOT EXISTS "reviewedBy" TEXT NULL,
    ADD COLUMN IF NOT EXISTS "reviewedAt" TIMESTAMP(3) NULL,
    ADD COLUMN IF NOT EXISTS "reviewNotes" TEXT NULL;

CREATE INDEX IF NOT EXISTS "Tenant_subscriberId_idx" ON nexa_auth."Tenant"("subscriberId");
CREATE INDEX IF NOT EXISTS "Tenant_ownerUserId_idx" ON nexa_auth."Tenant"("ownerUserId");
CREATE INDEX IF NOT EXISTS "Tenant_status_idx" ON nexa_auth."Tenant"("status");

-- 2. Add subscribers registry in nexa_app_manager (app_service)
CREATE TABLE IF NOT EXISTS nexa_app_manager.subscribers (
    "id" TEXT NOT NULL,
    "ownerUserId" TEXT NOT NULL,
    "subscriberType" TEXT NOT NULL,
    "displayName" TEXT NOT NULL,
    "organizationName" TEXT NULL,
    "contactEmail" TEXT NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'PENDING',
    "reviewedBy" TEXT NULL,
    "reviewedAt" TIMESTAMP(3) NULL,
    "reviewNotes" TEXT NULL,
    "createdBy" TEXT NOT NULL,
    "updatedBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "subscribers_pkey" PRIMARY KEY ("id")
);

CREATE INDEX IF NOT EXISTS "subscribers_ownerUserId_idx" ON nexa_app_manager.subscribers("ownerUserId");
CREATE INDEX IF NOT EXISTS "subscribers_status_idx" ON nexa_app_manager.subscribers("status");
CREATE UNIQUE INDEX IF NOT EXISTS "subscribers_owner_type_active_key"
    ON nexa_app_manager.subscribers("ownerUserId", "subscriberType")
    WHERE "status" IN ('PENDING', 'ACTIVE');

-- 3. Add approval_history audit table in nexa_app_manager (app_service)
CREATE TABLE IF NOT EXISTS nexa_app_manager.approval_history (
    "id" UUID NOT NULL,
    "entityType" TEXT NOT NULL,
    "entityId" TEXT NOT NULL,
    "tenantId" TEXT NULL,
    "applicationId" TEXT NULL,
    "action" TEXT NOT NULL,
    "previousStatus" TEXT NULL,
    "newStatus" TEXT NOT NULL,
    "actorUserId" TEXT NOT NULL,
    "comments" TEXT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "approval_history_pkey" PRIMARY KEY ("id")
);

CREATE INDEX IF NOT EXISTS "approval_history_entity_idx"
    ON nexa_app_manager.approval_history("entityType", "entityId", "createdAt" DESC);
CREATE INDEX IF NOT EXISTS "approval_history_tenant_idx"
    ON nexa_app_manager.approval_history("tenantId");
CREATE INDEX IF NOT EXISTS "approval_history_createdAt_idx"
    ON nexa_app_manager.approval_history("createdAt" DESC);

-- 4. Prevent duplicate pending application access requests per tenant/application/user
CREATE UNIQUE INDEX IF NOT EXISTS "ApplicationAccessRequest_pending_unique_idx"
    ON nexa_app_manager."ApplicationAccessRequest"("applicationId", "tenantId", "userId")
    WHERE "status" = 'PENDING';
