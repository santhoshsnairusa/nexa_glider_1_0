export interface SubscriptionRecord {
  id: string;
  applicationId: string;
  applicationName?: string | null;
  tenantId: string;
  tenantName?: string | null;
  tenantCode?: string | null;
  packageId: string;
  packageCode?: string | null;
  packageName?: string | null;
  packageTier?: string | null;
  subscriptionStart: string;
  subscriptionEnd?: string | null;
  licensedUserLimit: number;
  activeAllocationCount?: number;
  status: string;
  externalBillingReference?: string | null;
  billingPeriod?: string | null;
  priceAgreed?: number | null;
  currency?: string | null;
  subscriberUserId?: string | null;
  approvalStatus: string;
  paymentStatus: string;
  createdAt: string;
  updatedAt: string;
  application?: { id: string; code: string; name: string };
  package?: { id: string; packageCode: string; packageName: string; tier: string };
  _count?: { allocations: number };
}

export interface CreateSubscriptionRequest {
  applicationId: string;
  tenantId: string;
  packageId: string;
  subscriptionStart: string;
  subscriptionEnd?: string | null;
  licensedUserLimit?: number;
  status?: string;
  billingPeriod?: string;
  priceAgreed?: number;
  currency?: string;
  externalBillingReference?: string;
}

export interface AllocationRecord {
  id: string;
  applicationId: string;
  subscriptionId: string;
  tenantId: string;
  tenantName?: string | null;
  tenantCode?: string | null;
  userId: string;
  userDisplayName?: string | null;
  userEmail?: string | null;
  packageId?: string | null;
  packageName?: string | null;
  roleId?: string | null;
  allocationStart: string;
  allocationEnd?: string | null;
  approvalStatus: string;
  allocationStatus: string;
  allocatedBy?: string | null;
  allocatedAt?: string | null;
  approvedBy?: string | null;
  approvedAt?: string | null;
  revokedBy?: string | null;
  revokedAt?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateAllocationRequest {
  applicationId: string;
  subscriptionId: string;
  tenantId: string;
  userId: string;
  roleId?: string;
  allocationStart: string;
  allocationEnd?: string | null;
}
