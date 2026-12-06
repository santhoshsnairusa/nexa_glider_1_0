export interface TenantRecord {
  id: string;
  name: string;
  code?: string;
  status?: string;
  createdAt?: string;
  updatedAt?: string;
}

export interface CreateTenantRequest {
  name: string;
  code?: string;
  status?: string;
}

export interface TenantMembershipRecord {
  id: string;
  tenantId: string;
  userId: string;
  role?: string | null;
  status: string;
  joinedAt?: string | null;
}

export interface ApplicationAllocationRecord {
  applicationId: string;
  status: string;
  roleIds?: string[];
  allocationStatus?: string;
  allocationStart?: string | null;
  allocationEnd?: string | null;
}

export interface AllocateApplicationRequest {
  roleIds: string[];
}
