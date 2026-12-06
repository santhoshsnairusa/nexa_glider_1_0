import type { AxiosInstance } from 'axios';
import type {
  AllocationRecord,
  CreateAllocationRequest,
  CreateSubscriptionRequest,
  SubscriptionRecord,
} from './subscriptionTypes';

export interface ISubscriptionService {
  list(applicationId?: string, tenantId?: string): Promise<SubscriptionRecord[]>;
  create(request: CreateSubscriptionRequest): Promise<SubscriptionRecord>;
  listAllocations(applicationId: string): Promise<AllocationRecord[]>;
  createAllocation(applicationId: string, request: CreateAllocationRequest): Promise<AllocationRecord>;
  revokeAllocation(allocationId: string): Promise<AllocationRecord>;
}

export class SubscriptionService implements ISubscriptionService {
  private readonly centralClient: AxiosInstance;

  constructor(centralClient: AxiosInstance, _appManagerClient?: AxiosInstance) {
    this.centralClient = centralClient;
  }

  async list(applicationId?: string, tenantId?: string): Promise<SubscriptionRecord[]> {
    const { data } = await this.centralClient.get('/api/v1/subscriptions', {
      params: { applicationId, tenantId },
    });
    if (Array.isArray(data)) return data as SubscriptionRecord[];
    if (Array.isArray(data?.data)) return data.data as SubscriptionRecord[];
    return [];
  }

  async create(request: CreateSubscriptionRequest): Promise<SubscriptionRecord> {
    const { data } = await this.centralClient.post('/api/v1/subscriptions', request);
    return (data?.data ?? data) as SubscriptionRecord;
  }

  async listAllocations(applicationId: string): Promise<AllocationRecord[]> {
    const { data } = await this.centralClient.get(`/api/apps/${encodeURIComponent(applicationId)}/allocations`);
    if (Array.isArray(data)) return data as AllocationRecord[];
    if (Array.isArray(data?.data)) return data.data as AllocationRecord[];
    return [];
  }

  async createAllocation(applicationId: string, request: CreateAllocationRequest): Promise<AllocationRecord> {
    const { data } = await this.centralClient.post(`/api/apps/${encodeURIComponent(applicationId)}/allocations`, request);
    return data.data as AllocationRecord;
  }

  async revokeAllocation(allocationId: string): Promise<AllocationRecord> {
    const { data } = await this.centralClient.post(`/api/apps/allocations/${encodeURIComponent(allocationId)}/revoke`);
    return data.data as AllocationRecord;
  }
}
