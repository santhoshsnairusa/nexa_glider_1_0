export type DashboardScope =
  | 'PLATFORM_ADMIN'
  | 'APPLICATION_ADMIN'
  | 'TENANT_OWNER'
  | 'APPLICATION_USER';

export interface DashboardUserIdentity {
  id: string;
  email: string;
  displayName: string;
  status: string;
}

export interface DashboardTenantMembership {
  tenantId: string;
  tenantCode: string;
  tenantName: string;
  status: string;
  isOwner: boolean;
  isTenantAdmin: boolean;
  canManageUsers: boolean;
  canManageSubscriptions: boolean;
  roles: string[];
}

export interface DashboardEnrichedApplication {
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
  canRenewSubscription: boolean;
  canAdministerApplication: boolean;
  roleCode?: string | null;
  reviewNotes?: string | null;
}

export interface UserDashboardContext {
  user: DashboardUserIdentity;
  isPlatformAdmin: boolean;
  isApplicationAdmin: boolean;
  isSubscriber: boolean;
  canManageBilling: boolean;
  defaultScope: DashboardScope;
  availableScopes: DashboardScope[];
  effectiveRoles: string[];
  effectivePermissions: string[];
  administeredApplicationIds: string[];
  tenants: DashboardTenantMembership[];
  applications: DashboardEnrichedApplication[];
}
