export interface RoleRecord {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  scope: 'PLATFORM' | 'TENANT' | 'APPLICATION' | 'SUBSCRIPTION' | string;
  isActive: boolean;
  applicationId?: string | null;
  permissions: string[];
}

export interface RoleAssignmentRecord {
  id: string;
  userId: string;
  roleId: string;
  roleCode: string;
  scopeType: 'PLATFORM' | 'TENANT' | 'APPLICATION' | 'SUBSCRIPTION' | string;
  tenantId?: string | null;
  subscriptionId?: string | null;
  applicationId?: string | null;
  effectiveAt: string;
  expiresAt?: string | null;
  status: string;
}

export interface AssignRoleRequest {
  roleId: string;
  scopeType: 'PLATFORM' | 'TENANT' | 'APPLICATION';
  tenantId?: string;
  subscriptionId?: string;
  applicationId?: string;
  effectiveAt?: string;
  expiresAt?: string;
  reason?: string;
}

export interface AuditEntryRecord {
  id: string;
  userId?: string | null;
  actorUserId?: string | null;
  applicationId?: string | null;
  tenantId?: string | null;
  eventType: string;
  action: string;
  outcome?: string | null;
  createdAt: string;
  metadata?: Record<string, unknown> | null;
}

export interface AuditSearchRequest {
  userId?: string;
  actorUserId?: string;
  applicationId?: string;
  tenantId?: string;
  eventType?: string;
  outcome?: string;
  fromUtc?: string;
  toUtc?: string;
  page?: number;
  pageSize?: number;
}
