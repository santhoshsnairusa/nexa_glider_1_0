import type { AxiosInstance } from 'axios';
import type {
  ApplicationSelectionInput,
  ApprovalHistoryRecord,
  DashboardApplicationRecord,
  EligibleApplication,
  LaunchAuthorizationResponse,
  OnboardingTenantRecord,
  PendingApplicationRequestRecord,
  PendingApprovalsSummary,
  RegisterSubscriberInput,
  RegisterTenantInput,
  RegistrationSubmissionResult,
  SubscriberRecord,
  TenantMemberRecord,
} from './onboardingTypes';

const ONBOARDING_ENDPOINTS = {
  eligibleApplications: '/api/apps/onboarding/eligible-applications',
  mySubscribers: '/api/apps/onboarding/my-subscribers',
  myTenants: '/api/apps/onboarding/my-tenants',
  registerSubscriber: '/api/apps/onboarding/subscribers',
  registerTenant: '/api/apps/onboarding/tenants',
  tenantApplicationRequests: (tenantId: string) =>
    `/api/apps/onboarding/tenants/${encodeURIComponent(tenantId)}/application-requests`,
  pendingApprovals: '/api/apps/approvals/pending',
  approvalHistory: '/api/apps/approvals/history',
  decideSubscriber: (subscriberId: string, action: 'approve' | 'reject') =>
    `/api/apps/approvals/subscribers/${encodeURIComponent(subscriberId)}/${action}`,
  decideTenant: (tenantId: string, action: 'approve' | 'reject') =>
    `/api/apps/approvals/tenants/${encodeURIComponent(tenantId)}/${action}`,
  decideApplicationRequest: (requestId: string, action: 'approve' | 'reject') =>
    `/api/apps/approvals/applications/${encodeURIComponent(requestId)}/${action}`,
  dashboardApplications: '/api/apps/dashboard/applications',
  authorizeLaunch: (tenantId: string, applicationId: string) =>
    `/api/apps/dashboard/tenants/${encodeURIComponent(tenantId)}/applications/${encodeURIComponent(applicationId)}/authorize`,
  tenantMembers: (tenantId: string) =>
    `/api/apps/tenants/${encodeURIComponent(tenantId)}/members`,
  inviteTenantMember: (tenantId: string) =>
    `/api/apps/tenants/${encodeURIComponent(tenantId)}/members/invite`,
  approveTenantMember: (tenantId: string, userId: string) =>
    `/api/apps/tenants/${encodeURIComponent(tenantId)}/members/${encodeURIComponent(userId)}/approve`,
  allocateTenantUser: (tenantId: string) =>
    `/api/apps/tenants/${encodeURIComponent(tenantId)}/allocations`,
} as const;

export interface IOnboardingService {
  listEligibleApplications(): Promise<EligibleApplication[]>;
  listMySubscribers(): Promise<SubscriberRecord[]>;
  listMyTenants(): Promise<OnboardingTenantRecord[]>;
  registerSubscriber(input: RegisterSubscriberInput): Promise<RegistrationSubmissionResult>;
  registerAdditionalTenant(input: RegisterTenantInput): Promise<RegistrationSubmissionResult>;
  submitTenantApplicationRequests(
    tenantId: string,
    applications: ApplicationSelectionInput[],
  ): Promise<PendingApplicationRequestRecord[]>;
  getPendingApprovals(status?: string): Promise<PendingApprovalsSummary>;
  getApprovalHistory(filters?: { entityType?: string; entityId?: string; tenantId?: string }): Promise<ApprovalHistoryRecord[]>;
  decideSubscriber(subscriberId: string, action: 'approve' | 'reject', comments?: string): Promise<SubscriberRecord>;
  decideTenant(tenantId: string, action: 'approve' | 'reject', comments?: string): Promise<OnboardingTenantRecord>;
  decideApplicationRequest(requestId: string, action: 'approve' | 'reject', comments?: string): Promise<PendingApplicationRequestRecord>;
  listDashboardApplications(): Promise<DashboardApplicationRecord[]>;
  authorizeLaunch(tenantId: string, applicationId: string): Promise<LaunchAuthorizationResponse>;
  listTenantMembers(tenantId: string): Promise<TenantMemberRecord[]>;
  inviteTenantMember(tenantId: string, emailOrUserId: string, roleCode?: string): Promise<TenantMemberRecord>;
  approveTenantMember(tenantId: string, userId: string, roleCode?: string): Promise<TenantMemberRecord>;
  allocateTenantUser(
    tenantId: string,
    input: { applicationId: string; userId: string; roleCode?: string; allocationEnd?: string },
  ): Promise<unknown>;
}

export class OnboardingService implements IOnboardingService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async listEligibleApplications(): Promise<EligibleApplication[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.eligibleApplications);
    return (data.data ?? []) as EligibleApplication[];
  }

  async listMySubscribers(): Promise<SubscriberRecord[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.mySubscribers);
    return (data.data ?? []) as SubscriberRecord[];
  }

  async listMyTenants(): Promise<OnboardingTenantRecord[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.myTenants);
    return (data.data ?? []) as OnboardingTenantRecord[];
  }

  async registerSubscriber(input: RegisterSubscriberInput): Promise<RegistrationSubmissionResult> {
    const { data } = await this.client.post(ONBOARDING_ENDPOINTS.registerSubscriber, input);
    return data.data as RegistrationSubmissionResult;
  }

  async registerAdditionalTenant(input: RegisterTenantInput): Promise<RegistrationSubmissionResult> {
    const { data } = await this.client.post(ONBOARDING_ENDPOINTS.registerTenant, input);
    return data.data as RegistrationSubmissionResult;
  }

  async submitTenantApplicationRequests(
    tenantId: string,
    applications: ApplicationSelectionInput[],
  ): Promise<PendingApplicationRequestRecord[]> {
    const { data } = await this.client.post(ONBOARDING_ENDPOINTS.tenantApplicationRequests(tenantId), { applications });
    return (data.data ?? []) as PendingApplicationRequestRecord[];
  }

  async getPendingApprovals(status = 'PENDING'): Promise<PendingApprovalsSummary> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.pendingApprovals, { params: { status } });
    return data.data as PendingApprovalsSummary;
  }

  async getApprovalHistory(filters?: { entityType?: string; entityId?: string; tenantId?: string }): Promise<ApprovalHistoryRecord[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.approvalHistory, { params: filters });
    return (data.data ?? []) as ApprovalHistoryRecord[];
  }

  async decideSubscriber(subscriberId: string, action: 'approve' | 'reject', comments?: string): Promise<SubscriberRecord> {
    const { data } = await this.client.post(
      ONBOARDING_ENDPOINTS.decideSubscriber(subscriberId, action),
      comments ? { comments } : {},
    );
    return data.data as SubscriberRecord;
  }

  async decideTenant(tenantId: string, action: 'approve' | 'reject', comments?: string): Promise<OnboardingTenantRecord> {
    const { data } = await this.client.post(
      ONBOARDING_ENDPOINTS.decideTenant(tenantId, action),
      comments ? { comments } : {},
    );
    return data.data as OnboardingTenantRecord;
  }

  async decideApplicationRequest(
    requestId: string,
    action: 'approve' | 'reject',
    comments?: string,
  ): Promise<PendingApplicationRequestRecord> {
    const { data } = await this.client.post(
      ONBOARDING_ENDPOINTS.decideApplicationRequest(requestId, action),
      comments ? { comments } : {},
    );
    return data.data as PendingApplicationRequestRecord;
  }

  async listDashboardApplications(): Promise<DashboardApplicationRecord[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.dashboardApplications);
    return (data.data ?? []) as DashboardApplicationRecord[];
  }

  async authorizeLaunch(tenantId: string, applicationId: string): Promise<LaunchAuthorizationResponse> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.authorizeLaunch(tenantId, applicationId));
    return data.data as LaunchAuthorizationResponse;
  }

  async listTenantMembers(tenantId: string): Promise<TenantMemberRecord[]> {
    const { data } = await this.client.get(ONBOARDING_ENDPOINTS.tenantMembers(tenantId));
    return (data.data ?? []) as TenantMemberRecord[];
  }

  async inviteTenantMember(tenantId: string, emailOrUserId: string, roleCode?: string): Promise<TenantMemberRecord> {
    const { data } = await this.client.post(ONBOARDING_ENDPOINTS.inviteTenantMember(tenantId), { emailOrUserId, roleCode });
    return data.data as TenantMemberRecord;
  }

  async approveTenantMember(tenantId: string, userId: string, roleCode?: string): Promise<TenantMemberRecord> {
    const { data } = await this.client.post(
      ONBOARDING_ENDPOINTS.approveTenantMember(tenantId, userId),
      roleCode ? { roleCode } : {},
    );
    return data.data as TenantMemberRecord;
  }

  async allocateTenantUser(
    tenantId: string,
    input: { applicationId: string; userId: string; roleCode?: string; allocationEnd?: string },
  ): Promise<unknown> {
    const { data } = await this.client.post(ONBOARDING_ENDPOINTS.allocateTenantUser(tenantId), input);
    return data.data;
  }
}
