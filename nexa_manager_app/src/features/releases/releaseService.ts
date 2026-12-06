import type { AxiosInstance } from 'axios';
import type { CreateReleaseRequest, ReleaseRecord, UpdateReleaseRequest } from './releaseTypes';

export interface IReleaseService {
  list(applicationId: string): Promise<ReleaseRecord[]>;
  create(applicationId: string, request: CreateReleaseRequest): Promise<ReleaseRecord>;
  update(applicationId: string, releaseId: string, request: UpdateReleaseRequest): Promise<ReleaseRecord>;
  publish(applicationId: string, releaseId: string): Promise<ReleaseRecord>;
  rollback(applicationId: string, releaseId: string): Promise<ReleaseRecord>;
}

export class ReleaseService implements IReleaseService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async list(applicationId: string): Promise<ReleaseRecord[]> {
    const { data } = await this.client.get(`/api/apps/${encodeURIComponent(applicationId)}/releases`);
    return data.data as ReleaseRecord[];
  }

  async create(applicationId: string, request: CreateReleaseRequest): Promise<ReleaseRecord> {
    const { data } = await this.client.post(`/api/apps/${encodeURIComponent(applicationId)}/releases`, request);
    return data.data as ReleaseRecord;
  }

  async update(applicationId: string, releaseId: string, request: UpdateReleaseRequest): Promise<ReleaseRecord> {
    const { data } = await this.client.patch(
      `/api/apps/${encodeURIComponent(applicationId)}/releases/${encodeURIComponent(releaseId)}`,
      request,
    );
    return data.data as ReleaseRecord;
  }

  async publish(applicationId: string, releaseId: string): Promise<ReleaseRecord> {
    const { data } = await this.client.post(`/api/apps/${encodeURIComponent(applicationId)}/releases/${encodeURIComponent(releaseId)}/publish`);
    return data.data as ReleaseRecord;
  }

  async rollback(applicationId: string, releaseId: string): Promise<ReleaseRecord> {
    const { data } = await this.client.post(`/api/apps/${encodeURIComponent(applicationId)}/releases/${encodeURIComponent(releaseId)}/rollback`);
    return data.data.release as ReleaseRecord;
  }
}
