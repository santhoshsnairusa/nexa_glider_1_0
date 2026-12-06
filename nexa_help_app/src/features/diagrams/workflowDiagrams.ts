export interface WorkflowStepNode {
  id: string;
  label: string;
  shortTooltip: string;
  actorRole: string;
  statusTransition: string;
  apiEndpoint: string;
  validationNotes: string;
  nextStepIds: string[];
}

export interface WorkflowDiagramDefinition {
  id: string;
  title: string;
  description: string;
  steps: WorkflowStepNode[];
}

export const WORKFLOW_DIAGRAMS: Record<string, WorkflowDiagramDefinition> = {
  'application-lifecycle': {
    id: 'application-lifecycle',
    title: 'Application Registration & Publication Workflow',
    description: 'Click any step to inspect actor permissions, status transitions, and backend validation rules.',
    steps: [
      {
        id: 'create',
        label: '1. Register App',
        shortTooltip: 'Create application as DRAFT (default) or ACTIVE',
        actorRole: 'Platform Super Admin / Nexa Admin',
        statusTransition: 'NEW → DRAFT | ACTIVE',
        apiEndpoint: 'POST /api/applications',
        validationNotes: 'Auto-generates unique code via ApplicationCodeSequence; defaults owner to creator; validates lookup IDs and HTTP/HTTPS URLs.',
        nextStepIds: ['activate'],
      },
      {
        id: 'activate',
        label: '2. Activate Status',
        shortTooltip: 'Transition DRAFT → ACTIVE to unlock publication controls',
        actorRole: 'Platform Admin / Scoped Application Admin',
        statusTransition: 'DRAFT → ACTIVE',
        apiEndpoint: 'PATCH /api/applications/{id}',
        validationNotes: 'Validated against APPLICATION_STATUS lookup transition matrix; writes STATUS_CHANGE audit record.',
        nextStepIds: ['publish'],
      },
      {
        id: 'publish',
        label: '3. Publish to Catalog',
        shortTooltip: 'Enable Publication status and Public visibility once ACTIVE',
        actorRole: 'Platform Admin / Scoped Application Admin',
        statusTransition: 'ACTIVE → PUBLISHED',
        apiEndpoint: 'PATCH /api/applications/{id}',
        validationNotes: 'Backend rejects publishing while status is DRAFT, SUSPENDED, DISABLED, RETIRED, or ARCHIVED.',
        nextStepIds: ['lifecycle'],
      },
      {
        id: 'lifecycle',
        label: '4. Suspend / Retire / Archive',
        shortTooltip: 'Controlled post-activation lifecycle transitions',
        actorRole: 'Platform Admin',
        statusTransition: 'ACTIVE/PUBLISHED → SUSPENDED | DISABLED | RETIRED → ARCHIVED',
        apiEndpoint: 'PATCH /api/applications/{id}',
        validationNotes: 'ARCHIVED is terminal; archived projects remain inspectable in the Help Portal via the explicit archived filter.',
        nextStepIds: [],
      },
    ],
  },
  'package-feature-generation': {
    id: 'package-feature-generation',
    title: 'Automatic Feature & Package Code Generation',
    description: 'Interactive view of lookup validation, atomic sequencing, and code immutability.',
    steps: [
      {
        id: 'lookup',
        label: '1. Resolve Lookup Type',
        shortTooltip: 'Read active PACKAGE_TIER or FeatureType value',
        actorRole: 'AppsAdminAccess Administrator',
        statusTransition: 'Lookup validation',
        apiEndpoint: 'GET /api/auth/lookups/PACKAGE_TIER',
        validationNotes: 'Backend validates package type via LookupQuery and maps short codes (e.g., BASIC → BSC, ADVANCED → ADV).',
        nextStepIds: ['sequence'],
      },
      {
        id: 'sequence',
        label: '2. Allocate Sequence',
        shortTooltip: 'Concurrency-safe 4-digit sequence per app & type',
        actorRole: 'Backend ICodeSequenceGenerator',
        statusTransition: 'Atomic PostgreSQL upsert',
        apiEndpoint: 'POST /api/v1/packages',
        validationNotes: 'Uses ApplicationCodeSequence row lock with GREATEST(lastValue, maxExisting) + 1 so concurrent requests receive 0001, 0002, ...',
        nextStepIds: ['persist'],
      },
      {
        id: 'persist',
        label: '3. Enforce Uniqueness',
        shortTooltip: 'Format PKG_{APP_CODE}_{PKG_TYPE}_{SEQUENCE} and lock',
        actorRole: 'ApplicationPackageRepository',
        statusTransition: 'INSERT ON CONFLICT DO NOTHING',
        apiEndpoint: 'POST /api/v1/packages',
        validationNotes: 'Backed by unique index ApplicationPackage_applicationId_packageCode_key; existing legacy codes are preserved untouched.',
        nextStepIds: ['immutable'],
      },
      {
        id: 'immutable',
        label: '4. Keep Immutable',
        shortTooltip: 'Package code is read-only on edit and immutable on backend',
        actorRole: 'ApplicationPackageCommand',
        statusTransition: 'Reject code edits',
        apiEndpoint: 'PUT /api/v1/packages/{packageId}',
        validationNotes: 'Any attempt to modify packageCode returns PACKAGE_CODE_IMMUTABLE while allowing price/name/status updates.',
        nextStepIds: [],
      },
    ],
  },
  'onboarding-approval': {
    id: 'onboarding-approval',
    title: 'Subscriber, Tenant & Application Approval Pipeline',
    description: 'End-to-end onboarding from PENDING submission through administrator approval and entitlement activation.',
    steps: [
      {
        id: 'register',
        label: '1. Submit Registration',
        shortTooltip: 'Individual/Org subscriber + tenant + multi-app requests',
        actorRole: 'Authenticated User / Subscriber',
        statusTransition: 'NEW → PENDING',
        apiEndpoint: 'POST /api/apps/onboarding/subscribers',
        validationNotes: 'Validates SUBSCRIBER_TYPE lookup, defaults tenant owner to authenticated sub claim, prevents duplicate PENDING/ACTIVE records.',
        nextStepIds: ['approve-sub'],
      },
      {
        id: 'approve-sub',
        label: '2. Approve Subscriber & Tenant',
        shortTooltip: 'Activate subscriber profile and tenant workspace with comments',
        actorRole: 'Nexa Application Administrator',
        statusTransition: 'PENDING → ACTIVE (or REJECTED/CLOSED)',
        apiEndpoint: 'POST /api/apps/approvals/tenants/{tenantId}/approve',
        validationNotes: 'Activates TenantUser and TENANT_OWNER role in nexa_auth; logs approval_history; blocks repeated decisions (ALREADY_PROCESSED).',
        nextStepIds: ['approve-app'],
      },
      {
        id: 'approve-app',
        label: '3. Approve Individual App',
        shortTooltip: 'Validate subscription, create entitlements, grant owner access',
        actorRole: 'Nexa Application Administrator',
        statusTransition: 'PENDING → APPROVED (or REJECTED)',
        apiEndpoint: 'POST /api/apps/approvals/applications/{requestId}/approve',
        validationNotes: 'Activates ApplicationSubscription, materializes subscription_entitlements, and grants tenant owner an ACTIVE allocation.',
        nextStepIds: ['tenant-users'],
      },
      {
        id: 'tenant-users',
        label: '4. Tenant Admin Allocates Users',
        shortTooltip: 'Invite, approve, and allocate registered users within seat limits',
        actorRole: 'Tenant Owner / Tenant Admin',
        statusTransition: 'INVITED/PENDING → ACTIVE → ALLOCATED',
        apiEndpoint: 'POST /api/apps/tenants/{tenantId}/allocations',
        validationNotes: 'Enforces tenant isolation, active membership, subscription expiry, and single/multi-user seat limits on backend.',
        nextStepIds: [],
      },
    ],
  },
  'access-validation': {
    id: 'access-validation',
    title: 'Runtime Application Access & Launch Validation',
    description: 'Server-side gates enforced before returning registry launch URLs or feature entitlements.',
    steps: [
      {
        id: 'identity',
        label: '1. Verify Identity & Tenant',
        shortTooltip: 'Validate JWT authVersion and active TenantUser membership',
        actorRole: 'NexaAuth Middleware & AuthTenantRepository',
        statusTransition: 'Identity + Tenant Isolation Check',
        apiEndpoint: 'GET /api/apps/dashboard/applications',
        validationNotes: 'Rejects disabled users, revoked tokens, inactive tenants, and cross-tenant requests (TENANT_ISOLATION_VIOLATION).',
        nextStepIds: ['subscription'],
      },
      {
        id: 'subscription',
        label: '2. Check Subscription & Expiry',
        shortTooltip: 'Ensure subscription is ACTIVE, APPROVED, and unexpired',
        actorRole: 'SubscriberOnboardingRepository',
        statusTransition: 'Subscription + Expiry Gate',
        apiEndpoint: 'GET /api/apps/dashboard/tenants/{tenantId}/applications/{applicationId}/authorize',
        validationNotes: 'Hides launchUrl and returns 403 Forbidden for PENDING, REJECTED, SUSPENDED, or EXPIRED subscriptions.',
        nextStepIds: ['allocation'],
      },
      {
        id: 'allocation',
        label: '3. Validate User Allocation',
        shortTooltip: 'Verify approved ACTIVE allocation within seat limits',
        actorRole: 'ApplicationAccessRepository',
        statusTransition: 'Seat + Allocation Gate',
        apiEndpoint: 'POST /api/apps/access/validate',
        validationNotes: 'Confirms AllocationStatus = ACTIVE, ApprovalStatus = APPROVED, and AllocationEnd has not passed.',
        nextStepIds: ['launch'],
      },
      {
        id: 'launch',
        label: '4. Launch Registry URL',
        shortTooltip: 'Return validated Application.url from application registry',
        actorRole: 'Authenticated User',
        statusTransition: '200 OK → Open Registry URL',
        apiEndpoint: 'POST /api/apps/entitlements/check',
        validationNotes: 'Launch URL is fetched exclusively from Application.url; no credentials or tokens are ever placed in URLs.',
        nextStepIds: [],
      },
    ],
  },
};

export function getWorkflowDiagram(id?: string): WorkflowDiagramDefinition | undefined {
  if (!id) return undefined;
  return WORKFLOW_DIAGRAMS[id];
}
