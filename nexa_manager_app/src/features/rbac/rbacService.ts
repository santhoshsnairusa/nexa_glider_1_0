import type { AxiosInstance } from 'axios';
import type {
  AssignRoleRequest,
  AuditEntryRecord,
  AuditSearchRequest,
  RoleAssignmentRecord,
  RoleRecord,
} from './rbacTypes';

export interface IRbacService {
  listRoles(): Promise<RoleRecord[]>;
  listUserRoles(userId: string): Promise<RoleAssignmentRecord[]>;
  assignRole(userId: string, request: AssignRoleRequest): Promise<RoleAssignmentRecord>;
  revokeRole(userId: string, assignmentId: string, reason?: string): Promise<void>;
  searchAudit(request: AuditSearchRequest): Promise<AuditEntryRecord[]>;
}

export class RbacService implements IRbacService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async listRoles(): Promise<RoleRecord[]> {
    const { data } = await this.client.get('/api/auth/roles');
    return data.data as RoleRecord[];
  }

  async listUserRoles(userId: string): Promise<RoleAssignmentRecord[]> {
    const { data } = await this.client.get(`/api/auth/users/${encodeURIComponent(userId)}/roles`);
    return data.data as RoleAssignmentRecord[];
  }

  async assignRole(userId: string, request: AssignRoleRequest): Promise<RoleAssignmentRecord> {
    const { data } = await this.client.post(`/api/auth/users/${encodeURIComponent(userId)}/roles`, request);
    return data.data as RoleAssignmentRecord;
  }

  async revokeRole(userId: string, assignmentId: string, reason?: string): Promise<void> {
    await this.client.delete(`/api/auth/users/${encodeURIComponent(userId)}/roles/${encodeURIComponent(assignmentId)}`, {
      data: reason ? { reason } : undefined,
    });
  }

  async searchAudit(request: AuditSearchRequest): Promise<AuditEntryRecord[]> {
    const params = {
      userId: request.userId || undefined,
      actorUserId: request.actorUserId || undefined,
      applicationId: request.applicationId || undefined,
      tenantId: request.tenantId || undefined,
      eventType: request.eventType || undefined,
      outcome: request.outcome || undefined,
      fromUtc: request.fromUtc || undefined,
      toUtc: request.toUtc || undefined,
      page: request.page ?? 1,
      pageSize: request.pageSize ?? 20,
    };
    const { data } = await this.client.get('/api/auth/audit/search', { params });
    return data.data as AuditEntryRecord[];
  }
}
