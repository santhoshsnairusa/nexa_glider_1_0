import type { AxiosInstance } from 'axios';
import type { AccessRequestRecord } from './approvalTypes';

export interface IApprovalService {
  list(status?: string): Promise<AccessRequestRecord[]>;
  approve(requestId: string): Promise<AccessRequestRecord>;
  reject(requestId: string, reviewNotes?: string): Promise<AccessRequestRecord>;
}

export class ApprovalService implements IApprovalService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async list(status?: string): Promise<AccessRequestRecord[]> {
    const { data } = await this.client.get('/api/apps/access-requests', {
      params: status ? { status } : undefined,
    });
    return data.data as AccessRequestRecord[];
  }

  async approve(requestId: string): Promise<AccessRequestRecord> {
    const { data } = await this.client.post(`/api/apps/access-requests/${encodeURIComponent(requestId)}/approve`);
    return data.data as AccessRequestRecord;
  }

  async reject(requestId: string, reviewNotes?: string): Promise<AccessRequestRecord> {
    const { data } = await this.client.post(
      `/api/apps/access-requests/${encodeURIComponent(requestId)}/reject`,
      reviewNotes ? { reviewNotes } : {},
    );
    return data.data as AccessRequestRecord;
  }
}
