-- Additive and idempotent: existing users, roles, UserRole rows and sessions are untouched.

ALTER TABLE "User" ADD COLUMN IF NOT EXISTS "userTypeId" UUID;
ALTER TABLE "Role" ADD COLUMN IF NOT EXISTS "scope" TEXT NOT NULL DEFAULT 'APPLICATION';
ALTER TABLE "Role" ADD COLUMN IF NOT EXISTS "isActive" BOOLEAN NOT NULL DEFAULT true;
CREATE INDEX IF NOT EXISTS "Role_scope_idx" ON "Role"("scope");

CREATE TABLE IF NOT EXISTS "Tenant" (
    "id" UUID NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,
    CONSTRAINT "Tenant_pkey" PRIMARY KEY ("id")
);
CREATE UNIQUE INDEX IF NOT EXISTS "Tenant_code_key" ON "Tenant"("code");

CREATE TABLE IF NOT EXISTS "TenantUser" (
    "id" UUID NOT NULL,
    "tenantId" UUID NOT NULL,
    "userId" TEXT NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "joinedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "removedAt" TIMESTAMP(3),
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,
    CONSTRAINT "TenantUser_pkey" PRIMARY KEY ("id")
);
CREATE UNIQUE INDEX IF NOT EXISTS "TenantUser_tenantId_userId_key" ON "TenantUser"("tenantId", "userId");
CREATE INDEX IF NOT EXISTS "TenantUser_userId_status_idx" ON "TenantUser"("userId", "status");

CREATE TABLE IF NOT EXISTS "UserRoleAssignment" (
    "id" UUID NOT NULL,
    "userId" TEXT NOT NULL,
    "roleId" TEXT NOT NULL,
    "scopeType" TEXT NOT NULL,
    "tenantId" UUID,
    "subscriptionId" TEXT,
    "applicationId" TEXT,
    "assignedBy" TEXT NOT NULL,
    "effectiveAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "assignedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "expiresAt" TIMESTAMP(3),
    "revokedBy" TEXT,
    "revokedAt" TIMESTAMP(3),
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "reason" TEXT,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,
    CONSTRAINT "UserRoleAssignment_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "UserRoleAssignment_status_check" CHECK ("status" IN ('ACTIVE', 'REVOKED', 'EXPIRED')),
    -- Exactly one valid scope target per scope type; tenantId is optional context for SUBSCRIPTION and APPLICATION.
    CONSTRAINT "UserRoleAssignment_scope_check" CHECK (
        ("scopeType" = 'PLATFORM' AND "tenantId" IS NULL AND "subscriptionId" IS NULL AND "applicationId" IS NULL)
        OR ("scopeType" = 'TENANT' AND "tenantId" IS NOT NULL AND "subscriptionId" IS NULL AND "applicationId" IS NULL)
        OR ("scopeType" = 'SUBSCRIPTION' AND "subscriptionId" IS NOT NULL AND "applicationId" IS NULL)
        OR ("scopeType" = 'APPLICATION' AND "applicationId" IS NOT NULL AND "subscriptionId" IS NULL)
    ),
    CONSTRAINT "UserRoleAssignment_expiry_check" CHECK ("expiresAt" IS NULL OR "expiresAt" > "effectiveAt")
);
CREATE INDEX IF NOT EXISTS "UserRoleAssignment_userId_status_idx" ON "UserRoleAssignment"("userId", "status");
CREATE INDEX IF NOT EXISTS "UserRoleAssignment_roleId_idx" ON "UserRoleAssignment"("roleId");
CREATE INDEX IF NOT EXISTS "UserRoleAssignment_tenantId_idx" ON "UserRoleAssignment"("tenantId");
CREATE INDEX IF NOT EXISTS "UserRoleAssignment_applicationId_idx" ON "UserRoleAssignment"("applicationId");

-- At most one ACTIVE assignment per user, role and scope target (NULL targets collapsed with COALESCE).
CREATE UNIQUE INDEX IF NOT EXISTS "UserRoleAssignment_active_target_key" ON "UserRoleAssignment" (
    "userId", "roleId", "scopeType",
    COALESCE("tenantId", '00000000-0000-0000-0000-000000000000'::uuid),
    COALESCE("subscriptionId", ''),
    COALESCE("applicationId", '')
) WHERE "status" = 'ACTIVE';

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'User_userTypeId_fkey') THEN
        ALTER TABLE "User" ADD CONSTRAINT "User_userTypeId_fkey"
            FOREIGN KEY ("userTypeId") REFERENCES "LookupValue"("id") ON DELETE SET NULL ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'TenantUser_tenantId_fkey') THEN
        ALTER TABLE "TenantUser" ADD CONSTRAINT "TenantUser_tenantId_fkey"
            FOREIGN KEY ("tenantId") REFERENCES "Tenant"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'TenantUser_userId_fkey') THEN
        ALTER TABLE "TenantUser" ADD CONSTRAINT "TenantUser_userId_fkey"
            FOREIGN KEY ("userId") REFERENCES "User"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'UserRoleAssignment_userId_fkey') THEN
        ALTER TABLE "UserRoleAssignment" ADD CONSTRAINT "UserRoleAssignment_userId_fkey"
            FOREIGN KEY ("userId") REFERENCES "User"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'UserRoleAssignment_roleId_fkey') THEN
        ALTER TABLE "UserRoleAssignment" ADD CONSTRAINT "UserRoleAssignment_roleId_fkey"
            FOREIGN KEY ("roleId") REFERENCES "Role"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'UserRoleAssignment_tenantId_fkey') THEN
        ALTER TABLE "UserRoleAssignment" ADD CONSTRAINT "UserRoleAssignment_tenantId_fkey"
            FOREIGN KEY ("tenantId") REFERENCES "Tenant"("id") ON DELETE RESTRICT ON UPDATE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'UserRoleAssignment_applicationId_fkey') THEN
        ALTER TABLE "UserRoleAssignment" ADD CONSTRAINT "UserRoleAssignment_applicationId_fkey"
            FOREIGN KEY ("applicationId") REFERENCES "Application"("id") ON DELETE CASCADE ON UPDATE CASCADE;
    END IF;
END $$;

-- Backfill scope for the generic system roles seeded earlier (identity application only). Legacy roles keep APPLICATION.
UPDATE "Role" r
SET "scope" = CASE
    WHEN r."code" IN ('PLATFORM_SUPER_ADMIN', 'NEXA_ADMIN', 'PLATFORM_SUPPORT') THEN 'PLATFORM'
    WHEN r."code" IN ('TENANT_OWNER', 'TENANT_ADMIN', 'TENANT_MEMBER', 'TENANT_VIEWER') THEN 'TENANT'
    WHEN r."code" IN ('SUBSCRIPTION_ADMIN', 'BILLING_ADMIN') THEN 'SUBSCRIPTION'
    ELSE 'APPLICATION'
END
FROM "Application" a
WHERE a."id" = r."applicationId"
  AND a."applicationCode" = 'NEX-IDENTITY'
  AND r."isSystemRole" = true
  AND r."code" IN (
      'PLATFORM_SUPER_ADMIN', 'NEXA_ADMIN', 'PLATFORM_SUPPORT',
      'TENANT_OWNER', 'TENANT_ADMIN', 'TENANT_MEMBER', 'TENANT_VIEWER',
      'SUBSCRIPTION_ADMIN', 'BILLING_ADMIN',
      'APPLICATION_ADMIN', 'APPLICATION_USER', 'APPLICATION_VIEWER'
  );
