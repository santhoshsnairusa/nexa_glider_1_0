import type { AxiosInstance } from 'axios';
import type {
  SalesRequestDetailRecord,
  SalesRequestListFilter,
  SalesRequestPagedResult,
  SalesRequestRecord,
} from './salesRequestTypes';

export interface ISalesRequestService {
  list(filter: SalesRequestListFilter): Promise<SalesRequestPagedResult>;
  getDetail(id: string): Promise<SalesRequestDetailRecord>;
  assign(id: string, assignedToUserId: string | null): Promise<SalesRequestRecord>;
  addNote(id: string, note: string): Promise<SalesRequestRecord>;
  recordContact(
    id: string,
    payload: { lastContactedAt?: string; nextFollowUpAt?: string; summary?: string },
  ): Promise<SalesRequestRecord>;
  updateStatus(
    id: string,
    payload: { status: string; reason?: string; comments?: string },
  ): Promise<SalesRequestRecord>;
  linkCustomer(
    id: string,
    payload: { subscriberId?: string; tenantId?: string; comments?: string },
  ): Promise<SalesRequestRecord>;
  createOnboarding(
    id: string,
    payload: {
      ownerUserId?: string;
      subscriberType?: string;
      displayName?: string;
      organizationName?: string;
      tenantName?: string;
      tenantCode?: string;
      createPendingAccessRequest?: boolean;
      comments?: string;
    },
  ): Promise<SalesRequestRecord>;
  convert(id: string, comments?: string): Promise<SalesRequestRecord>;
}

const ENDPOINTS = {
  base: '/api/apps/sales-requests',
  detail: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}`,
  assign: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/assign`,
  notes: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/notes`,
  contact: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/contact`,
  status: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/status`,
  linkCustomer: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/link-customer`,
  createOnboarding: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/create-onboarding`,
  convert: (id: string) => `/api/apps/sales-requests/${encodeURIComponent(id)}/convert`,
} as const;

export class SalesRequestService implements ISalesRequestService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async list(filter: SalesRequestListFilter): Promise<SalesRequestPagedResult> {
    const { data } = await this.client.get(ENDPOINTS.base, {
      params: {
        q: filter.q || undefined,
        status: filter.status || undefined,
        relationship: filter.relationship || undefined,
        accountType: filter.accountType || undefined,
        applicationId: filter.applicationId || undefined,
        assignedToUserId: filter.assignedToUserId || undefined,
        source: filter.source || undefined,
        page: filter.page ?? 1,
        pageSize: filter.pageSize ?? 20,
      },
    });
    return data.data as SalesRequestPagedResult;
  }

  async getDetail(id: string): Promise<SalesRequestDetailRecord> {
    const { data } = await this.client.get(ENDPOINTS.detail(id));
    return data.data as SalesRequestDetailRecord;
  }

  async assign(id: string, assignedToUserId: string | null): Promise<SalesRequestRecord> {
    const { data } = await this.client.patch(ENDPOINTS.assign(id), { assignedToUserId });
    return data.data as SalesRequestRecord;
  }

  async addNote(id: string, note: string): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.notes(id), { note });
    return data.data as SalesRequestRecord;
  }

  async recordContact(
    id: string,
    payload: { lastContactedAt?: string; nextFollowUpAt?: string; summary?: string },
  ): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.contact(id), payload);
    return data.data as SalesRequestRecord;
  }

  async updateStatus(
    id: string,
    payload: { status: string; reason?: string; comments?: string },
  ): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.status(id), payload);
    return data.data as SalesRequestRecord;
  }

  async linkCustomer(
    id: string,
    payload: { subscriberId?: string; tenantId?: string; comments?: string },
  ): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.linkCustomer(id), payload);
    return data.data as SalesRequestRecord;
  }

  async createOnboarding(
    id: string,
    payload: {
      ownerUserId?: string;
      subscriberType?: string;
      displayName?: string;
      organizationName?: string;
      tenantName?: string;
      tenantCode?: string;
      createPendingAccessRequest?: boolean;
      comments?: string;
    },
  ): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.createOnboarding(id), payload);
    return data.data as SalesRequestRecord;
  }

  async convert(id: string, comments?: string): Promise<SalesRequestRecord> {
    const { data } = await this.client.post(ENDPOINTS.convert(id), { comments });
    return data.data as SalesRequestRecord;
  }
}
