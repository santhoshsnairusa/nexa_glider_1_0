import axios, { type AxiosInstance } from 'axios';
import type { NotifyUrlResolver } from '../config/urlResolver';
import type { InMemoryTokenStore } from '../auth/tokenStore';
import type {
  ApiCredential,
  AuditLogEntry,
  ConnectorCatalogItem,
  DeliveryJob,
  EventDefinition,
  InboxNotification,
  InboxPage,
  IssuedApiCredential,
  NotificationRule,
  NotificationTemplate,
  NotifyApplication,
  NotifyConnection,
  RuleTestPreview,
  UsageSummary,
  UserPreference,
} from '../types/notifyTypes';

interface ApiEnvelope<T> {
  success: boolean;
  data: T;
  error?: { code?: string; message?: string } | null;
}

export interface INotifyApiService {
  signInWithNexaAuth(email: string, password: string, applicationCode: string): Promise<string>;
  listApplications(): Promise<NotifyApplication[]>;
  createApplication(body: { code: string; name: string; description?: string; capabilities?: NotifyApplication['capabilities'] }): Promise<NotifyApplication>;
  listCredentials(applicationId: string): Promise<ApiCredential[]>;
  issueCredential(applicationId: string, body: { name: string; scopes: string[] }): Promise<IssuedApiCredential>;
  revokeCredential(applicationId: string, credentialId: string): Promise<boolean>;
  listEvents(applicationId?: string): Promise<EventDefinition[]>;
  createEvent(body: { applicationId: string; eventType: string; version: string; displayName: string; description?: string; category?: string; payloadSchema: Record<string, unknown>; samplePayload?: Record<string, unknown> }): Promise<EventDefinition>;
  publishEvent(body: { applicationId: string; eventType: string; version?: string; idempotencyKey?: string; payload: Record<string, unknown> }): Promise<{ eventId: string; deduplicated: boolean }>;
  listConnections(): Promise<{ connections: NotifyConnection[]; catalog: ConnectorCatalogItem[] }>;
  createConnection(body: { applicationId?: string; name: string; channelType: string; endpointUrl?: string; config?: Record<string, unknown>; secret?: string; isApproved?: boolean }): Promise<NotifyConnection>;
  listTemplates(): Promise<NotificationTemplate[]>;
  createTemplate(body: { code: string; name: string; channelType: string; subjectTemplate?: string; titleTemplate?: string; bodyTemplate: string; variables?: string[] }): Promise<NotificationTemplate>;
  previewTemplate(body: { subjectTemplate?: string; titleTemplate?: string; bodyTemplate: string; channelType: string; samplePayload: Record<string, unknown> }): Promise<{ subject?: string | null; title?: string | null; body: string }>;
  listRules(status?: string): Promise<NotificationRule[]>;
  createRule(body: Omit<NotificationRule, 'id' | 'tenantId' | 'createdAt' | 'updatedAt'>): Promise<NotificationRule>;
  updateRuleStatus(ruleId: string, status: 'DRAFT' | 'ACTIVE' | 'PAUSED'): Promise<NotificationRule>;
  testRule(ruleId: string, samplePayload: Record<string, unknown>): Promise<RuleTestPreview>;
  listInbox(params?: { unreadOnly?: boolean; sinceUtc?: string; limit?: number }): Promise<InboxPage>;
  syncInbox(sinceIso?: string): Promise<InboxPage>;
  markInboxRead(id: string): Promise<InboxNotification>;
  acknowledgeInbox(id: string): Promise<InboxNotification>;
  markAllInboxRead(): Promise<{ updatedCount: number }>;
  getPreferences(): Promise<UserPreference>;
  updatePreferences(body: Omit<UserPreference, 'tenantId' | 'userId' | 'updatedAt'>): Promise<UserPreference>;
  listDeliveries(params?: { status?: string; actionType?: string }): Promise<DeliveryJob[]>;
  retryDelivery(id: string): Promise<DeliveryJob>;
  listAudit(): Promise<AuditLogEntry[]>;
  getUsage(): Promise<UsageSummary>;
}

export class HttpNotifyApiService implements INotifyApiService {
  private readonly http: AxiosInstance;
  private readonly resolver: NotifyUrlResolver;
  private readonly tokens: InMemoryTokenStore;

  constructor(resolver: NotifyUrlResolver, tokens: InMemoryTokenStore) {
    this.resolver = resolver;
    this.tokens = tokens;
    this.http = axios.create({ timeout: 15000 });
    this.http.interceptors.request.use((config) => {
      const token = this.tokens.getAccessToken();
      if (token) config.headers.Authorization = `Bearer ${token}`;
      const tenantId = this.tokens.getTenantId();
      if (tenantId) config.headers['X-Nexa-Tenant-Id'] = tenantId;
      return config;
    });
  }

  private unwrap<T>(envelope: ApiEnvelope<T>): T {
    if (!envelope.success) {
      throw new Error(envelope.error?.message || envelope.error?.code || 'API error');
    }
    return envelope.data;
  }

  async signInWithNexaAuth(email: string, password: string, applicationCode: string): Promise<string> {
    const loginRes = await axios.post<ApiEnvelope<{ accessToken?: string; token?: string; tokens?: { accessToken?: string } }>>(
      this.resolver.authApiUrl('api/auth/login'),
      { email, password, applicationCode },
    );
    const data = this.unwrap(loginRes.data);
    const accessToken = data.accessToken || data.token || data.tokens?.accessToken;
    if (!accessToken) throw new Error('Authentication succeeded without an access token.');
    this.tokens.setSession(accessToken, undefined, email);
    return accessToken;
  }

  async listApplications(): Promise<NotifyApplication[]> {
    const { data } = await this.http.get<ApiEnvelope<NotifyApplication[]>>(this.resolver.apiUrl('api/v1/applications'));
    return this.unwrap(data);
  }

  async createApplication(body: { code: string; name: string; description?: string; capabilities?: NotifyApplication['capabilities'] }): Promise<NotifyApplication> {
    const { data } = await this.http.post<ApiEnvelope<NotifyApplication>>(this.resolver.apiUrl('api/v1/applications'), body);
    return this.unwrap(data);
  }

  async listCredentials(applicationId: string): Promise<ApiCredential[]> {
    const { data } = await this.http.get<ApiEnvelope<ApiCredential[]>>(this.resolver.apiUrl(`api/v1/applications/${applicationId}/credentials`));
    return this.unwrap(data);
  }

  async issueCredential(applicationId: string, body: { name: string; scopes: string[] }): Promise<IssuedApiCredential> {
    const { data } = await this.http.post<ApiEnvelope<IssuedApiCredential>>(this.resolver.apiUrl(`api/v1/applications/${applicationId}/credentials`), body);
    return this.unwrap(data);
  }

  async revokeCredential(applicationId: string, credentialId: string): Promise<boolean> {
    const { data } = await this.http.delete<ApiEnvelope<boolean>>(this.resolver.apiUrl(`api/v1/applications/${applicationId}/credentials/${credentialId}`));
    return this.unwrap(data);
  }

  async listEvents(applicationId?: string): Promise<EventDefinition[]> {
    const { data } = await this.http.get<ApiEnvelope<EventDefinition[]>>(this.resolver.apiUrl('api/v1/events/catalog', { applicationId }));
    return this.unwrap(data);
  }

  async createEvent(body: { applicationId: string; eventType: string; version: string; displayName: string; description?: string; category?: string; payloadSchema: Record<string, unknown>; samplePayload?: Record<string, unknown> }): Promise<EventDefinition> {
    const { data } = await this.http.post<ApiEnvelope<EventDefinition>>(this.resolver.apiUrl('api/v1/events/catalog'), body);
    return this.unwrap(data);
  }

  async publishEvent(body: { applicationId: string; eventType: string; version?: string; idempotencyKey?: string; payload: Record<string, unknown> }): Promise<{ eventId: string; deduplicated: boolean }> {
    const { data } = await this.http.post<ApiEnvelope<{ eventId: string; deduplicated: boolean }>>(this.resolver.apiUrl('api/v1/events/publish'), body);
    return this.unwrap(data);
  }

  async listConnections(): Promise<{ connections: NotifyConnection[]; catalog: ConnectorCatalogItem[] }> {
    const { data } = await this.http.get<ApiEnvelope<{ connections: NotifyConnection[]; catalog: ConnectorCatalogItem[] }>>(this.resolver.apiUrl('api/v1/connections'));
    return this.unwrap(data);
  }

  async createConnection(body: { applicationId?: string; name: string; channelType: string; endpointUrl?: string; config?: Record<string, unknown>; secret?: string; isApproved?: boolean }): Promise<NotifyConnection> {
    const { data } = await this.http.post<ApiEnvelope<NotifyConnection>>(this.resolver.apiUrl('api/v1/connections'), body);
    return this.unwrap(data);
  }

  async listTemplates(): Promise<NotificationTemplate[]> {
    const { data } = await this.http.get<ApiEnvelope<NotificationTemplate[]>>(this.resolver.apiUrl('api/v1/templates'));
    return this.unwrap(data);
  }

  async createTemplate(body: { code: string; name: string; channelType: string; subjectTemplate?: string; titleTemplate?: string; bodyTemplate: string; variables?: string[] }): Promise<NotificationTemplate> {
    const { data } = await this.http.post<ApiEnvelope<NotificationTemplate>>(this.resolver.apiUrl('api/v1/templates'), body);
    return this.unwrap(data);
  }

  async previewTemplate(body: { subjectTemplate?: string; titleTemplate?: string; bodyTemplate: string; channelType: string; samplePayload: Record<string, unknown> }): Promise<{ subject?: string | null; title?: string | null; body: string }> {
    const { data } = await this.http.post<ApiEnvelope<{ subject?: string | null; title?: string | null; body: string }>>(this.resolver.apiUrl('api/v1/templates/preview'), body);
    return this.unwrap(data);
  }

  async listRules(status?: string): Promise<NotificationRule[]> {
    const { data } = await this.http.get<ApiEnvelope<NotificationRule[]>>(this.resolver.apiUrl('api/v1/rules', { status }));
    return this.unwrap(data);
  }

  async createRule(body: Omit<NotificationRule, 'id' | 'tenantId' | 'createdAt' | 'updatedAt'>): Promise<NotificationRule> {
    const { data } = await this.http.post<ApiEnvelope<NotificationRule>>(this.resolver.apiUrl('api/v1/rules'), body);
    return this.unwrap(data);
  }

  async updateRuleStatus(ruleId: string, status: 'DRAFT' | 'ACTIVE' | 'PAUSED'): Promise<NotificationRule> {
    const { data } = await this.http.patch<ApiEnvelope<NotificationRule>>(this.resolver.apiUrl(`api/v1/rules/${ruleId}`), { status });
    return this.unwrap(data);
  }

  async testRule(ruleId: string, samplePayload: Record<string, unknown>): Promise<RuleTestPreview> {
    const { data } = await this.http.post<ApiEnvelope<RuleTestPreview>>(this.resolver.apiUrl(`api/v1/rules/${ruleId}/test`), { samplePayload });
    return this.unwrap(data);
  }

  async listInbox(params?: { unreadOnly?: boolean; sinceUtc?: string; limit?: number }): Promise<InboxPage> {
    const { data } = await this.http.get<ApiEnvelope<InboxPage>>(this.resolver.apiUrl('api/v1/inbox', params));
    return this.unwrap(data);
  }

  async syncInbox(sinceIso?: string): Promise<InboxPage> {
    const { data } = await this.http.get<ApiEnvelope<InboxPage>>(this.resolver.apiUrl('api/v1/inbox/sync', { since: sinceIso }));
    return this.unwrap(data);
  }

  async markInboxRead(id: string): Promise<InboxNotification> {
    const { data } = await this.http.post<ApiEnvelope<InboxNotification>>(this.resolver.apiUrl(`api/v1/inbox/${id}/read`));
    return this.unwrap(data);
  }

  async acknowledgeInbox(id: string): Promise<InboxNotification> {
    const { data } = await this.http.post<ApiEnvelope<InboxNotification>>(this.resolver.apiUrl(`api/v1/inbox/${id}/acknowledge`));
    return this.unwrap(data);
  }

  async markAllInboxRead(): Promise<{ updatedCount: number }> {
    const { data } = await this.http.post<ApiEnvelope<{ updatedCount: number }>>(this.resolver.apiUrl('api/v1/inbox/read-all'));
    return this.unwrap(data);
  }

  async getPreferences(): Promise<UserPreference> {
    const { data } = await this.http.get<ApiEnvelope<UserPreference>>(this.resolver.apiUrl('api/v1/preferences'));
    return this.unwrap(data);
  }

  async updatePreferences(body: Omit<UserPreference, 'tenantId' | 'userId' | 'updatedAt'>): Promise<UserPreference> {
    const { data } = await this.http.put<ApiEnvelope<UserPreference>>(this.resolver.apiUrl('api/v1/preferences'), body);
    return this.unwrap(data);
  }

  async listDeliveries(params?: { status?: string; actionType?: string }): Promise<DeliveryJob[]> {
    const { data } = await this.http.get<ApiEnvelope<DeliveryJob[]>>(this.resolver.apiUrl('api/v1/deliveries', params));
    return this.unwrap(data);
  }

  async retryDelivery(id: string): Promise<DeliveryJob> {
    const { data } = await this.http.post<ApiEnvelope<DeliveryJob>>(this.resolver.apiUrl(`api/v1/deliveries/${id}/retry`));
    return this.unwrap(data);
  }

  async listAudit(): Promise<AuditLogEntry[]> {
    const { data } = await this.http.get<ApiEnvelope<AuditLogEntry[]>>(this.resolver.apiUrl('api/v1/audit'));
    return this.unwrap(data);
  }

  async getUsage(): Promise<UsageSummary> {
    const { data } = await this.http.get<ApiEnvelope<UsageSummary>>(this.resolver.apiUrl('api/v1/usage'));
    return this.unwrap(data);
  }
}
