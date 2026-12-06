export interface ApplicationCapabilities {
  pages: string[];
  components: string[];
  resources: string[];
  supportedActions: string[];
}

export interface NotifyApplication {
  id: string;
  tenantId: string;
  code: string;
  name: string;
  description?: string | null;
  status: string;
  capabilities: ApplicationCapabilities;
  createdBy: string;
  createdAt: string;
  updatedAt: string;
}

export interface ApiCredential {
  id: string;
  applicationId: string;
  tenantId: string;
  name: string;
  keyPrefix: string;
  scopes: string[];
  status: string;
  expiresAt?: string | null;
  lastUsedAt?: string | null;
  revokedAt?: string | null;
  createdAt: string;
}

export interface IssuedApiCredential {
  credential: ApiCredential;
  plainTextApiKey: string;
}

export interface EventDefinition {
  id: string;
  tenantId: string;
  applicationId: string;
  eventType: string;
  version: string;
  displayName: string;
  description?: string | null;
  category: string;
  payloadSchema: Record<string, unknown>;
  samplePayload: Record<string, unknown>;
  status: string;
  createdAt: string;
  updatedAt: string;
}

export interface ConnectorCatalogItem {
  channelType: string;
  displayName: string;
  category: string;
  availability: 'AVAILABLE' | 'COMING_SOON';
  isPaidChannel: boolean;
  description: string;
  requiredSecrets: string[];
}

export interface NotifyConnection {
  id: string;
  tenantId: string;
  applicationId?: string | null;
  name: string;
  channelType: string;
  endpointUrl?: string | null;
  config: Record<string, unknown>;
  hasSecret: boolean;
  status: string;
  isApproved: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface NotificationTemplate {
  id: string;
  tenantId: string;
  code: string;
  name: string;
  channelType: string;
  subjectTemplate?: string | null;
  titleTemplate?: string | null;
  bodyTemplate: string;
  variables: string[];
  status: string;
  createdAt: string;
  updatedAt: string;
}

export interface RuleConditionSpec {
  field: string;
  operator: string;
  value?: unknown;
}

export interface RuleTargetSpec {
  targetType: string;
  value: string;
  email?: string | null;
}

export interface RuleActionSpec {
  actionType: string;
  templateId?: string | null;
  connectionId?: string | null;
  titleTemplate?: string | null;
  bodyTemplate?: string | null;
  subjectTemplate?: string | null;
  severity?: string | null;
  actionUrlTemplate?: string | null;
  refreshKey?: string | null;
}

export interface NotificationRule {
  id: string;
  tenantId: string;
  applicationId: string;
  eventDefinitionId: string;
  name: string;
  description?: string | null;
  status: 'DRAFT' | 'ACTIVE' | 'PAUSED';
  priority: number;
  conditions: RuleConditionSpec[];
  targets: RuleTargetSpec[];
  actions: RuleActionSpec[];
  createdAt: string;
  updatedAt: string;
}

export interface RuleTestPreview {
  matched: boolean;
  schemaErrors: string[];
  plannedDeliveries: Array<{
    actionType: string;
    targetType: string;
    targetValue: string;
    renderedTitle?: string | null;
    renderedSubject?: string | null;
    renderedBody: string;
  }>;
}

export interface InboxNotification {
  id: string;
  tenantId: string;
  userId: string;
  publishedEventId: string;
  deliveryJobId: string;
  eventType: string;
  category: string;
  severity: string;
  title: string;
  body: string;
  actionUrl?: string | null;
  metadata: Record<string, unknown>;
  isRead: boolean;
  readAt?: string | null;
  acknowledgedAt?: string | null;
  createdAt: string;
}

export interface InboxPage {
  items: InboxNotification[];
  unreadCount: number;
  totalCount: number;
  serverTimestampUtc: string;
}

export interface UserPreference {
  tenantId: string;
  userId: string;
  inAppEnabled: boolean;
  emailEnabled: boolean;
  toastEnabled: boolean;
  quietHoursEnabled: boolean;
  quietHoursStart?: string | null;
  quietHoursEnd?: string | null;
  timeZoneId: string;
  mutedCategories: string[];
  updatedAt: string;
}

export interface DeliveryJob {
  id: string;
  tenantId: string;
  publishedEventId: string;
  ruleId: string;
  connectionId?: string | null;
  actionType: string;
  targetType: string;
  targetValue: string;
  recipientEmail?: string | null;
  status: string;
  attemptCount: number;
  maxAttempts: number;
  nextAttemptAt: string;
  lastStatusCode?: number | null;
  lastError?: string | null;
  providerMessageId?: string | null;
  createdAt: string;
  completedAt?: string | null;
}

export interface AuditLogEntry {
  id: string;
  tenantId: string;
  actorId: string;
  action: string;
  entityType: string;
  entityId: string;
  details: Record<string, unknown>;
  createdAt: string;
}

export interface UsageSummary {
  tenantId: string;
  registeredApplications: number;
  eventDefinitions: number;
  activeRules: number;
  publishedEventsLast30Days: number;
  deliveriesSucceeded: number;
  deliveriesFailed: number;
  deliveriesSuppressed: number;
  deliveriesPending: number;
  deliveriesByAction: Record<string, number>;
  quota: {
    monthlyEventLimit: number;
    monthlyEventsUsed: number;
    hardEnforced: boolean;
    note: string;
  };
  billing: {
    paidChannelsEnabled: boolean;
    creditBalance: number;
    monthlySpendingLimit: number;
    status: string;
    note: string;
  };
}

export interface RealtimeNotificationMessage {
  tenantId: string;
  eventId: string;
  deliveryJobId: string;
  inboxNotificationId?: string | null;
  actionType: 'INBOX' | 'TOAST' | 'BADGE_INVALIDATE' | 'DATA_INVALIDATE' | 'UPDATE_PROMPT' | string;
  targetType: string;
  targetValue: string;
  eventType: string;
  category: string;
  severity: string;
  title: string;
  body: string;
  actionUrl?: string | null;
  refreshKey?: string | null;
  createdAtUtc: string;
}
