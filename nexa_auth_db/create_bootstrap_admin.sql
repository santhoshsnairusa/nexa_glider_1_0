-- Purpose: Create or reactivate the bootstrap administrator and related access records.
-- Warning: This script changes authentication data; review its configured credentials before use.
-- NexAware bootstrap administrator creation
-- Target database: nexaware
-- Target schemas: nexa_auth and nexa_app_manager
-- Password: Admin@123
-- This script does not change schemas or delete existing records.

\set ON_ERROR_STOP on

-- Replace these values only if you want a different admin or identity UUID.
\set admin_email 'admin@nexawaretech.com'
\set admin_password_hash '$2b$10$RywkBN1tD0hbbvd76ha4Wec4yWGlDglXPgp/3oKWp44jB8kRkMDS2'
\set admin_user_number 'NEX-ADMIN0000000001'
\set admin_user_id '00000000-0000-4000-8000-000000000001'

BEGIN;

-- 1. Create or activate the local administrator account.
-- Existing users are matched by email; this does not create a duplicate user.
-- The password hash is bcrypt cost 10 and matches the requested password Admin@123.
WITH params AS (
    SELECT
        :'admin_email'::text AS email,
        :'admin_password_hash'::text AS password_hash,
        :'admin_user_number'::text AS user_number,
        :'admin_user_id'::uuid AS user_id
)
INSERT INTO nexa_auth."User"
    ("id", "userNumber", "email", "passwordHash", "firstName", "lastName",
     "displayName", "status", "authVersion", "emailVerified", "createdAt", "updatedAt")
SELECT
    params.user_id,
    params.user_number,
    params.email,
    params.password_hash,
    'NexAware',
    'Administrator',
    'NexAware Administrator',
    'ACTIVE',
    0,
    NOW(),
    NOW(),
    NOW()
FROM params
ON CONFLICT ("email") DO UPDATE SET
    "passwordHash" = EXCLUDED."passwordHash",
    "status" = 'ACTIVE',
    "authVersion" = nexa_auth."User"."authVersion" + 1,
    "updatedAt" = NOW();

-- 2. Assign the platform-super-administrator role using the scope-aware model.
-- PLATFORM scope grants no tenant, application or subscription target.
WITH target AS (
    SELECT "id"
    FROM nexa_auth."User"
    WHERE "email" = :'admin_email'
),
platform_super_admin_role AS (
    SELECT r."id"
    FROM nexa_auth."Role" r
    JOIN nexa_auth."Application" a ON a."id" = r."applicationId"
    WHERE a."applicationCode" = 'NEX-IDENTITY'
      AND r."code" = 'PLATFORM_SUPER_ADMIN'
      AND r."isActive" = TRUE
)
INSERT INTO nexa_auth."UserRoleAssignment"
    ("id", "userId", "roleId", "scopeType", "tenantId", "subscriptionId",
     "applicationId", "assignedBy", "effectiveAt", "assignedAt", "expiresAt",
     "revokedBy", "revokedAt", "status", "reason", "createdAt", "updatedAt")
SELECT
    gen_random_uuid(),
    target."id",
    platform_super_admin_role."id",
    'PLATFORM',
    NULL,
    NULL,
    NULL,
    target."id",
    NOW(),
    NOW(),
    NULL,
    NULL,
    NULL,
    'ACTIVE',
    'Initial platform administrator bootstrap',
    NOW(),
    NOW()
FROM target
CROSS JOIN platform_super_admin_role
WHERE NOT EXISTS (
    SELECT 1
    FROM nexa_auth."UserRoleAssignment" assignment
    WHERE assignment."userId" = target."id"
      AND assignment."roleId" = platform_super_admin_role."id"
      AND assignment."scopeType" = 'PLATFORM'
      AND assignment."status" = 'ACTIVE'
      AND assignment."revokedAt" IS NULL
);

-- 3. Preserve compatibility with legacy NexaAuth SUPER_ADMIN checks.
-- This legacy role assignment is supplementary; new authorization should use
-- PLATFORM_SUPER_ADMIN in UserRoleAssignment.
WITH target AS (
    SELECT "id"
    FROM nexa_auth."User"
    WHERE "email" = :'admin_email'
),
legacy_super_admin_role AS (
    SELECT r."id", r."applicationId"
    FROM nexa_auth."Role" r
    JOIN nexa_auth."Application" a ON a."id" = r."applicationId"
    WHERE a."applicationCode" = 'NEX-IDENTITY'
      AND r."code" = 'SUPER_ADMIN'
      AND r."isActive" = TRUE
)
INSERT INTO nexa_auth."UserRole"
    ("userId", "applicationId", "roleId")
SELECT
    target."id",
    legacy_super_admin_role."applicationId",
    legacy_super_admin_role."id"
FROM target
CROSS JOIN legacy_super_admin_role
ON CONFLICT ("userId", "applicationId", "roleId") DO NOTHING;

-- 4. Grant active access to every existing NexaAuth application.
-- This is safe for repeated execution because duplicate user/application pairs
-- are updated instead of duplicated.
WITH target AS (
    SELECT "id"
    FROM nexa_auth."User"
    WHERE "email" = :'admin_email'
)
INSERT INTO nexa_auth."UserApplicationAccess"
    ("id", "userId", "applicationId", "status", "grantedBy", "grantedAt",
     "revokedBy", "revokedAt", "createdAt", "updatedAt")
SELECT
    gen_random_uuid(),
    target."id",
    application."id",
    'ACTIVE',
    target."id"::text,
    NOW(),
    NULL,
    NULL,
    NOW(),
    NOW()
FROM target
CROSS JOIN nexa_auth."Application" application
ON CONFLICT ("userId", "applicationId") DO UPDATE SET
    "status" = 'ACTIVE',
    "grantedBy" = EXCLUDED."grantedBy",
    "grantedAt" = NOW(),
    "revokedBy" = NULL,
    "revokedAt" = NULL,
    "updatedAt" = NOW();

-- 5. Grant administrator mapping to every NexaAppManager application catalog row.
-- This writes ApplicationUser, not administrative authorization for the manager UI;
-- full authorization also comes from PLATFORM_SUPER_ADMIN above.
WITH target AS (
    SELECT "id"
    FROM nexa_auth."User"
    WHERE "email" = :'admin_email'
)
INSERT INTO nexa_app_manager."ApplicationUser"
    ("id", "applicationId", "nexaAuthUserId", "createdBy", "createdAt", "updatedAt")
SELECT
    gen_random_uuid(),
    application."id",
    target."id"::text,
    target."id"::text,
    NOW(),
    NOW()
FROM target
CROSS JOIN nexa_app_manager."Application" application
ON CONFLICT ("applicationId", "nexaAuthUserId") DO NOTHING;

COMMIT;
