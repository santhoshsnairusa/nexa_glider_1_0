-- Purpose: Additive, idempotent PostgreSQL schema for NexaNotify (nexa_notify).
-- Isolated from nexa_auth and nexa_app_manager; makes zero modifications to existing tables or data.

CREATE SCHEMA IF NOT EXISTS nexa_notify;

CREATE TABLE IF NOT EXISTS nexa_notify.applications (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "description" TEXT NULL,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "capabilitiesJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_applications_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_applications_tenant_code_key" UNIQUE ("tenantId", "code")
);

CREATE TABLE IF NOT EXISTS nexa_notify.api_credentials (
    "id" UUID NOT NULL,
    "applicationId" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "keyPrefix" TEXT NOT NULL,
    "keyHash" TEXT NOT NULL,
    "scopesCsv" TEXT NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "expiresAt" TIMESTAMP(3) NULL,
    "lastUsedAt" TIMESTAMP(3) NULL,
    "revokedAt" TIMESTAMP(3) NULL,
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_api_credentials_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_api_credentials_app_fk" FOREIGN KEY ("applicationId") REFERENCES nexa_notify.applications("id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "notify_api_credentials_prefix_idx" ON nexa_notify.api_credentials("keyPrefix");
CREATE INDEX IF NOT EXISTS "notify_api_credentials_tenant_idx" ON nexa_notify.api_credentials("tenantId", "applicationId");

CREATE TABLE IF NOT EXISTS nexa_notify.event_definitions (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "applicationId" UUID NOT NULL,
    "eventType" TEXT NOT NULL,
    "version" TEXT NOT NULL DEFAULT '1.0',
    "displayName" TEXT NOT NULL,
    "description" TEXT NULL,
    "category" TEXT NOT NULL DEFAULT 'GENERAL',
    "payloadSchemaJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "samplePayloadJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_event_definitions_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_event_definitions_unique" UNIQUE ("tenantId", "applicationId", "eventType", "version"),
    CONSTRAINT "notify_event_definitions_app_fk" FOREIGN KEY ("applicationId") REFERENCES nexa_notify.applications("id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS nexa_notify.connections (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "applicationId" UUID NULL,
    "name" TEXT NOT NULL,
    "channelType" TEXT NOT NULL,
    "endpointUrl" TEXT NULL,
    "configJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "encryptedSecret" TEXT NULL,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "isApproved" BOOLEAN NOT NULL DEFAULT TRUE,
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_connections_pkey" PRIMARY KEY ("id")
);
CREATE INDEX IF NOT EXISTS "notify_connections_tenant_channel_idx" ON nexa_notify.connections("tenantId", "channelType");

CREATE TABLE IF NOT EXISTS nexa_notify.templates (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "code" TEXT NOT NULL,
    "name" TEXT NOT NULL,
    "channelType" TEXT NOT NULL,
    "subjectTemplate" TEXT NULL,
    "titleTemplate" TEXT NULL,
    "bodyTemplate" TEXT NOT NULL,
    "variablesJson" JSONB NOT NULL DEFAULT '[]'::jsonb,
    "status" TEXT NOT NULL DEFAULT 'ACTIVE',
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_templates_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_templates_tenant_code_key" UNIQUE ("tenantId", "code")
);

CREATE TABLE IF NOT EXISTS nexa_notify.notification_rules (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "applicationId" UUID NOT NULL,
    "eventDefinitionId" UUID NOT NULL,
    "name" TEXT NOT NULL,
    "description" TEXT NULL,
    "status" TEXT NOT NULL DEFAULT 'DRAFT',
    "priority" INTEGER NOT NULL DEFAULT 100,
    "conditionsJson" JSONB NOT NULL DEFAULT '[]'::jsonb,
    "targetsJson" JSONB NOT NULL DEFAULT '[]'::jsonb,
    "actionsJson" JSONB NOT NULL DEFAULT '[]'::jsonb,
    "createdBy" TEXT NOT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_rules_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_rules_app_fk" FOREIGN KEY ("applicationId") REFERENCES nexa_notify.applications("id") ON DELETE CASCADE,
    CONSTRAINT "notify_rules_event_fk" FOREIGN KEY ("eventDefinitionId") REFERENCES nexa_notify.event_definitions("id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "notify_rules_lookup_idx" ON nexa_notify.notification_rules("tenantId", "eventDefinitionId", "status");

CREATE TABLE IF NOT EXISTS nexa_notify.published_events (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "applicationId" UUID NOT NULL,
    "eventDefinitionId" UUID NOT NULL,
    "eventType" TEXT NOT NULL,
    "eventVersion" TEXT NOT NULL,
    "idempotencyKey" TEXT NULL,
    "correlationId" TEXT NULL,
    "actorUserId" TEXT NULL,
    "payloadJson" JSONB NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'PENDING',
    "publishedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "processedAt" TIMESTAMP(3) NULL,
    CONSTRAINT "notify_published_events_pkey" PRIMARY KEY ("id")
);
CREATE UNIQUE INDEX IF NOT EXISTS "notify_published_events_idem_key"
    ON nexa_notify.published_events("tenantId", "applicationId", "idempotencyKey")
    WHERE "idempotencyKey" IS NOT NULL;
CREATE INDEX IF NOT EXISTS "notify_published_events_tenant_idx"
    ON nexa_notify.published_events("tenantId", "publishedAt" DESC);

CREATE TABLE IF NOT EXISTS nexa_notify.outbox_events (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "publishedEventId" UUID NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'PENDING',
    "attemptCount" INTEGER NOT NULL DEFAULT 0,
    "maxAttempts" INTEGER NOT NULL DEFAULT 5,
    "nextAttemptAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "lastError" TEXT NULL,
    "lockedUntil" TIMESTAMP(3) NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "processedAt" TIMESTAMP(3) NULL,
    CONSTRAINT "notify_outbox_events_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_outbox_event_fk" FOREIGN KEY ("publishedEventId") REFERENCES nexa_notify.published_events("id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "notify_outbox_poll_idx" ON nexa_notify.outbox_events("status", "nextAttemptAt");

CREATE TABLE IF NOT EXISTS nexa_notify.delivery_jobs (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "publishedEventId" UUID NOT NULL,
    "ruleId" UUID NOT NULL,
    "connectionId" UUID NULL,
    "templateId" UUID NULL,
    "idempotencyKey" TEXT NOT NULL,
    "actionType" TEXT NOT NULL,
    "targetType" TEXT NOT NULL,
    "targetValue" TEXT NOT NULL,
    "recipientEmail" TEXT NULL,
    "payloadJson" JSONB NOT NULL,
    "status" TEXT NOT NULL DEFAULT 'PENDING',
    "attemptCount" INTEGER NOT NULL DEFAULT 0,
    "maxAttempts" INTEGER NOT NULL DEFAULT 5,
    "nextAttemptAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "lastStatusCode" INTEGER NULL,
    "lastError" TEXT NULL,
    "providerMessageId" TEXT NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "completedAt" TIMESTAMP(3) NULL,
    CONSTRAINT "notify_delivery_jobs_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_delivery_jobs_idem_key" UNIQUE ("idempotencyKey")
);
CREATE INDEX IF NOT EXISTS "notify_delivery_jobs_poll_idx" ON nexa_notify.delivery_jobs("status", "nextAttemptAt");
CREATE INDEX IF NOT EXISTS "notify_delivery_jobs_tenant_idx" ON nexa_notify.delivery_jobs("tenantId", "createdAt" DESC);

CREATE TABLE IF NOT EXISTS nexa_notify.inbox_notifications (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "userId" TEXT NOT NULL,
    "publishedEventId" UUID NOT NULL,
    "deliveryJobId" UUID NOT NULL,
    "eventType" TEXT NOT NULL,
    "category" TEXT NOT NULL DEFAULT 'GENERAL',
    "severity" TEXT NOT NULL DEFAULT 'INFO',
    "title" TEXT NOT NULL,
    "body" TEXT NOT NULL,
    "actionUrl" TEXT NULL,
    "metadataJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "isRead" BOOLEAN NOT NULL DEFAULT FALSE,
    "readAt" TIMESTAMP(3) NULL,
    "acknowledgedAt" TIMESTAMP(3) NULL,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_inbox_notifications_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_inbox_delivery_user_key" UNIQUE ("deliveryJobId", "userId")
);
CREATE INDEX IF NOT EXISTS "notify_inbox_user_idx" ON nexa_notify.inbox_notifications("tenantId", "userId", "createdAt" DESC);

CREATE TABLE IF NOT EXISTS nexa_notify.user_preferences (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "userId" TEXT NOT NULL,
    "inAppEnabled" BOOLEAN NOT NULL DEFAULT TRUE,
    "emailEnabled" BOOLEAN NOT NULL DEFAULT TRUE,
    "toastEnabled" BOOLEAN NOT NULL DEFAULT TRUE,
    "quietHoursEnabled" BOOLEAN NOT NULL DEFAULT FALSE,
    "quietHoursStart" TEXT NULL,
    "quietHoursEnd" TEXT NULL,
    "timeZoneId" TEXT NOT NULL DEFAULT 'UTC',
    "mutedCategoriesJson" JSONB NOT NULL DEFAULT '[]'::jsonb,
    "updatedAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_user_preferences_pkey" PRIMARY KEY ("id"),
    CONSTRAINT "notify_user_preferences_unique" UNIQUE ("tenantId", "userId")
);

CREATE TABLE IF NOT EXISTS nexa_notify.audit_logs (
    "id" UUID NOT NULL,
    "tenantId" TEXT NOT NULL,
    "actorId" TEXT NOT NULL,
    "action" TEXT NOT NULL,
    "entityType" TEXT NOT NULL,
    "entityId" TEXT NOT NULL,
    "detailsJson" JSONB NOT NULL DEFAULT '{}'::jsonb,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "notify_audit_logs_pkey" PRIMARY KEY ("id")
);
CREATE INDEX IF NOT EXISTS "notify_audit_logs_tenant_idx" ON nexa_notify.audit_logs("tenantId", "createdAt" DESC);
