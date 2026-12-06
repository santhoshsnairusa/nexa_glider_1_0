-- Purpose: Idempotent seed registering Nexa Apps Manager (NEXA_APP_MANAGER) in NexaNotify
-- with the versioned sales_request.submitted (v1.0) event contract, templates, and Active admin notification rule.
-- Safe to run repeatedly; preserves any customized records via ON CONFLICT DO NOTHING.

-- 1. Register NEXA_APP_MANAGER application in nexa_notify
INSERT INTO nexa_notify.applications (
    "id", "tenantId", "code", "name", "description", "status",
    "capabilitiesJson", "createdBy", "createdAt", "updatedAt"
)
VALUES (
    '11111111-1111-4111-8111-111111111101',
    'default',
    'NEXA_APP_MANAGER',
    'Nexa Apps Manager',
    'Application catalog, subscriptions, onboarding approvals, and public sales requests.',
    'ACTIVE',
    '{"pages":["sales-requests","approvals","dashboard"],"components":["sales-requests-badge","sales-requests-table"],"resources":["sales-request"],"supportedActions":["INBOX","TOAST","BADGE_INVALIDATE","DATA_INVALIDATE","EMAIL","WEBHOOK"]}'::jsonb,
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT ("tenantId", "code") DO NOTHING;

-- 2. Register versioned event definition: sales_request.submitted v1.0
INSERT INTO nexa_notify.event_definitions (
    "id", "tenantId", "applicationId", "eventType", "version",
    "displayName", "description", "category",
    "payloadSchemaJson", "samplePayloadJson",
    "status", "createdBy", "createdAt", "updatedAt"
)
SELECT
    '22222222-2222-4222-8222-222222222201',
    'default',
    a."id",
    'sales_request.submitted',
    '1.0',
    'Sales Request Submitted',
    'Published when a new or existing customer submits a public product or package sales request.',
    'SALES',
    '{
      "type": "object",
      "required": ["requestId", "requestNumber", "applicationName", "packageName", "billingCycle", "requestedSeats", "accountType", "contactEmail", "requesterName"],
      "properties": {
        "requestId": { "type": "string", "minLength": 1 },
        "requestNumber": { "type": "string", "minLength": 3 },
        "applicationId": { "type": "string" },
        "applicationName": { "type": "string", "minLength": 1 },
        "packageId": { "type": "string" },
        "packageName": { "type": "string", "minLength": 1 },
        "billingCycle": { "type": "string", "enum": ["MONTHLY", "YEARLY"] },
        "requestedSeats": { "type": "integer", "minimum": 1 },
        "quotedPrice": { "type": "number" },
        "currency": { "type": "string" },
        "accountType": { "type": "string", "enum": ["BUSINESS", "INDIVIDUAL"] },
        "customerRelationship": { "type": "string", "enum": ["UNKNOWN", "PROSPECT", "EXISTING_CUSTOMER"] },
        "requesterName": { "type": "string", "minLength": 1 },
        "contactEmail": { "type": "string", "minLength": 3 },
        "source": { "type": "string" },
        "notes": { "type": "string" }
      }
    }'::jsonb,
    '{
      "requestId": "sr-sample-001",
      "requestNumber": "SRQ-2026-0001",
      "applicationId": "app-sample-001",
      "applicationName": "Nexa CRM",
      "packageId": "pkg-sample-001",
      "packageName": "Business Pro",
      "billingCycle": "YEARLY",
      "requestedSeats": 10,
      "quotedPrice": 490,
      "currency": "USD",
      "accountType": "BUSINESS",
      "customerRelationship": "PROSPECT",
      "requesterName": "Acme Marine",
      "contactEmail": "ops@acme.example",
      "source": "PUBLIC_CATALOG",
      "notes": "Interested in Q2 onboarding."
    }'::jsonb,
    'ACTIVE',
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
FROM nexa_notify.applications a
WHERE a."tenantId" = 'default' AND a."code" = 'NEXA_APP_MANAGER'
ON CONFLICT ("tenantId", "applicationId", "eventType", "version") DO NOTHING;

-- 3. Register reusable templates for Sales Request notifications
INSERT INTO nexa_notify.templates (
    "id", "tenantId", "code", "name", "channelType",
    "subjectTemplate", "titleTemplate", "bodyTemplate",
    "variablesJson", "status", "createdBy", "createdAt", "updatedAt"
)
VALUES
(
    '33333333-3333-4333-8333-333333333301',
    'default',
    'SALES_REQUEST_SUBMITTED',
    'Sales Request Submitted (In-App)',
    'IN_APP',
    'New Sales Request {{requestNumber}}',
    'New Sales Request {{requestNumber}}',
    '{{requesterName}} ({{contactEmail}}) requested {{applicationName}} — {{packageName}} ({{billingCycle}}, {{requestedSeats}} seat(s)).',
    '["requestNumber","requesterName","contactEmail","applicationName","packageName","billingCycle","requestedSeats"]'::jsonb,
    'ACTIVE',
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
),
(
    '33333333-3333-4333-8333-333333333302',
    'default',
    'SALES_REQUEST_SUBMITTED_EMAIL',
    'Sales Request Submitted (Email)',
    'SMTP_EMAIL',
    '[Nexa Apps Manager] New Sales Request {{requestNumber}} — {{applicationName}}',
    'New Sales Request {{requestNumber}}',
    'A new {{accountType}} sales request ({{requestNumber}}) was submitted by {{requesterName}} ({{contactEmail}}) for {{applicationName}} — {{packageName}} ({{billingCycle}}, {{requestedSeats}} seat(s)). Notes: {{notes}}',
    '["requestNumber","accountType","requesterName","contactEmail","applicationName","packageName","billingCycle","requestedSeats","notes"]'::jsonb,
    'ACTIVE',
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT ("tenantId", "code") DO NOTHING;

-- 4. Register Active notification rule: notify Platform/Apps Admins + refresh Sales Requests UI
INSERT INTO nexa_notify.notification_rules (
    "id", "tenantId", "applicationId", "eventDefinitionId",
    "name", "description", "status", "priority",
    "conditionsJson", "targetsJson", "actionsJson",
    "createdBy", "createdAt", "updatedAt"
)
SELECT
    '44444444-4444-4444-8444-444444444401',
    'default',
    a."id",
    e."id",
    'Sales Request Submitted — Admin Live Alert & Refresh',
    'Notifies platform/application administrators in real time and invalidates the Sales Requests queue whenever a public sales request is submitted.',
    'ACTIVE',
    10,
    '[]'::jsonb,
    '[
      {"targetType":"ROLE","value":"PLATFORM_SUPER_ADMIN"},
      {"targetType":"ROLE","value":"NEXA_APPS_ADMIN"},
      {"targetType":"PAGE","value":"sales-requests"},
      {"targetType":"COMPONENT","value":"sales-requests-table"}
    ]'::jsonb,
    '[
      {
        "actionType":"TOAST",
        "templateId":"33333333-3333-4333-8333-333333333301",
        "titleTemplate":"New Sales Request {{requestNumber}}",
        "bodyTemplate":"{{requesterName}} ({{contactEmail}}) requested {{applicationName}} — {{packageName}}.",
        "severity":"INFO",
        "actionUrlTemplate":"/sales-requests"
      },
      {
        "actionType":"DATA_INVALIDATE",
        "refreshKey":"sales-requests"
      },
      {
        "actionType":"BADGE_INVALIDATE",
        "refreshKey":"sales-requests-badge"
      }
    ]'::jsonb,
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
FROM nexa_notify.applications a
JOIN nexa_notify.event_definitions e
  ON e."applicationId" = a."id" AND e."eventType" = 'sales_request.submitted' AND e."version" = '1.0'
WHERE a."tenantId" = 'default' AND a."code" = 'NEXA_APP_MANAGER'
ON CONFLICT ("id") DO NOTHING;

-- 5. Register Draft email alert rule (activate after configuring SMTP in Connections or env)
INSERT INTO nexa_notify.notification_rules (
    "id", "tenantId", "applicationId", "eventDefinitionId",
    "name", "description", "status", "priority",
    "conditionsJson", "targetsJson", "actionsJson",
    "createdBy", "createdAt", "updatedAt"
)
SELECT
    '44444444-4444-4444-8444-444444444402',
    'default',
    a."id",
    e."id",
    'Sales Request Submitted — Sales Team Email (Draft)',
    'Sends an email alert when a sales request is submitted. Update recipient email and set status to ACTIVE after configuring SMTP.',
    'DRAFT',
    20,
    '[]'::jsonb,
    '[
      {"targetType":"USER","value":"sales-team","email":"sales@nexaware.local"}
    ]'::jsonb,
    '[
      {
        "actionType":"EMAIL",
        "templateId":"33333333-3333-4333-8333-333333333302"
      }
    ]'::jsonb,
    'system-seed',
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
FROM nexa_notify.applications a
JOIN nexa_notify.event_definitions e
  ON e."applicationId" = a."id" AND e."eventType" = 'sales_request.submitted' AND e."version" = '1.0'
WHERE a."tenantId" = 'default' AND a."code" = 'NEXA_APP_MANAGER'
ON CONFLICT ("id") DO NOTHING;
