import type { AxiosInstance } from 'axios';
import type {
  AllocateApplicationRequest,
  ApplicationAllocationRecord,
  CreateTenantRequest,
  TenantMembershipRecord,
  TenantRecord,
} from './tenantTypes';

export interface ITenantService {
  listTenants(): Promise<TenantRecord[]>;
  createTenant(request: CreateTenantRequest): Promise<TenantRecord>;
  listMemberships(userId: string): Promise<TenantMembershipRecord[]>;
  addMembership(userId: string, tenantId: string, role?: string): Promise<TenantMembershipRecord>;
  listApplicationAllocations(userId: string): Promise<ApplicationAllocationRecord[]>;
  allocateApplication(userId: string, applicationId: string, request: AllocateApplicationRequest): Promise<ApplicationAllocationRecord>;
}

export class TenantService implements ITenantService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async listTenants(): Promise<TenantRecord[]> {
    const { data } = await this.client.get('/api/tenants');
    return (data.data ?? data.tenants ?? []) as TenantRecord[];
  }

  async createTenant(request: CreateTenantRequest): Promise<TenantRecord> {
    const { data } = await this.client.post('/api/tenants', request);
    return (data.data ?? data) as TenantRecord;
  }

  async listMemberships(userId: string): Promise<TenantMembershipRecord[]> {
    const { data } = await this.client.get(`/api/users/${encodeURIComponent(userId)}/tenants`);
    return (data.data ?? data) as TenantMembershipRecord[];
  }

  async addMembership(userId: string, tenantId: string, role?: string): Promise<TenantMembershipRecord> {
    const { data } = await this.client.post(`/api/users/${encodeURIComponent(userId)}/tenants`, { tenantId, role });
    return (data.data ?? data) as TenantMembershipRecord;
  }

  async listApplicationAllocations(userId: string): Promise<ApplicationAllocationRecord[]> {
    const { data } = await this.client.get(`/api/users/${encodeURIComponent(userId)}/applications`);
    return (data.data ?? data) as ApplicationAllocationRecord[];
  }

  async allocateApplication(userId: string, applicationId: string, request: AllocateApplicationRequest): Promise<ApplicationAllocationRecord> {
    const { data } = await this.client.put(
      `/api/users/${encodeURIComponent(userId)}/applications/${encodeURIComponent(applicationId)}/allocation`,
      request,
    );
    return (data.data ?? data) as ApplicationAllocationRecord;
  }
}
