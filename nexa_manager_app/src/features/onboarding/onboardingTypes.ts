export const SUBSCRIBER_TYPE_LOOKUP_CATEGORY = 'SUBSCRIBER_TYPE';

export interface ApplicationSelectionInput {
  applicationId: string;
  packageId?: string;
  requestedRole?: string;
  requestedEnd?: string;
}

export interface RegisterSubscriberInput {
  subscriberType: string;
  displayName: string;
  organizationName?: string;
  contactEmail: string;
  initialTenantName?: string;
  initialTenantCode?: string;
  applications?: ApplicationSelectionInput[];
}

export interface RegisterTenantInput {
  subscriberId: string;
  name: string;
  code?: string;
  applications?: ApplicationSelectionInput[];
}

export interface EligiblePackageOption {
  id: string;
  packageCode: string;
  packageName: string;
  tier: string;
  minimumUsers: number;
  maximumUsers: number;
  monthlyPrice?: number | null;
  currency?: string | null;
}

export interface EligibleApplication {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  iconUrl?: string | null;
  status: string;
  packages: EligiblePackageOption[];
}

export interface SubscriberRecord {
  id: string;
  ownerUserId: string;
  ownerDisplayName?: string | null;
  ownerEmail?: string | null;
  subscriberType: string;
  displayName: string;
  organizationName?: string | null;
  contactEmail: string;
  status: string;
  reviewedBy?: string | null;
  reviewedAt?: string | null;
  reviewNotes?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface OnboardingTenantRecord {
  id: string;
  subscriberId?: string | null;
  ownerUserId?: string | null;
  ownerDisplayName?: string | null;
  ownerEmail?: string | null;
  code: string;
  name: string;
  status: string;
  reviewedBy?: string | null;
  reviewedAt?: string | null;
  reviewNotes?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface PendingApplicationRequestRecord {
  id: string;
  applicationId: string;
  applicationCode?: string | null;
  applicationName?: string | null;
  tenantId: string;
  tenantName?: string | null;
  userId: string;
  userDisplayName?: string | null;
  userEmail?: string | null;
  packageId?: string | null;
  packageName?: string | null;
  requestedRole?: string | null;
  requestedStart: string;
  requestedEnd?: string | null;
  status: string;
  requestedAt: string;
  reviewedBy?: string | null;
  reviewedAt?: string | null;
  reviewNotes?: string | null;
  requestMessage?: string | null;
}

export interface ApprovalHistoryRecord {
  id: string;
  entityType: string;
  entityId: string;
  tenantId?: string | null;
  applicationId?: string | null;
  action: string;
  previousStatus?: string | null;
  newStatus: string;
  actorUserId: string;
  actorDisplayName?: string | null;
  comments?: string | null;
  createdAt: string;
}

export interface PendingApprovalsSummary {
  subscribers: SubscriberRecord[];
  tenants: OnboardingTenantRecord[];
  applicationRequests: PendingApplicationRequestRecord[];
  history: ApprovalHistoryRecord[];
}

export interface RegistrationSubmissionResult {
  subscriber?: SubscriberRecord | null;
  tenant?: OnboardingTenantRecord | null;
  applicationRequests: PendingApplicationRequestRecord[];
}

export interface TenantMemberRecord {
  membershipId: string;
  tenantId: string;
  userId: string;
  email: string;
  displayName: string;
  status: string;
  tenantRoles: string[];
  allocatedApplicationIds: string[];
  joinedAt: string;
}

export interface DashboardApplicationRecord {
  applicationId: string;
  applicationCode: string;
  applicationName: string;
  iconUrl?: string | null;
  tenantId: string;
  tenantName: string;
  packageId?: string | null;
  packageCode?: string | null;
  packageName?: string | null;
  accessStatus: 'ACTIVE' | 'PENDING' | 'REJECTED' | 'SUSPENDED' | 'EXPIRED' | string;
  subscriptionStatus: string;
  expiresAt?: string | null;
  expiringSoon: boolean;
  launchUrl?: string | null;
  canManageUsers: boolean;
  requestedRole?: string | null;
  reviewNotes?: string | null;
}

export interface LaunchAuthorizationResponse {
  allowed: boolean;
  launchUrl?: string | null;
  reasonCode?: string | null;
  message?: string | null;
}
