import type { AxiosInstance } from 'axios';
import type { CreatePackageRequest, PackageRecord, PublicPricingResult, UpdatePackageRequest } from './packageTypes';

export interface IPackageService {
  list(applicationId: string): Promise<PackageRecord[]>;
  getById(packageId: string): Promise<PackageRecord>;
  create(request: CreatePackageRequest): Promise<PackageRecord>;
  update(packageId: string, request: UpdatePackageRequest): Promise<PackageRecord>;
  remove(packageId: string): Promise<void>;
  publish(applicationId: string, changeNote?: string): Promise<unknown>;
  publicPricing(applicationId: string): Promise<PublicPricingResult | null>;
}

export class PackageService implements IPackageService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async list(applicationId: string): Promise<PackageRecord[]> {
    const { data } = await this.client.get('/api/v1/packages', { params: { applicationId } });
    return data as PackageRecord[];
  }

  async getById(packageId: string): Promise<PackageRecord> {
    const { data } = await this.client.get(`/api/v1/packages/${encodeURIComponent(packageId)}`);
    return data as PackageRecord;
  }

  async create(request: CreatePackageRequest): Promise<PackageRecord> {
    const { data } = await this.client.post('/api/v1/packages', request);
    return data as PackageRecord;
  }

  async update(packageId: string, request: UpdatePackageRequest): Promise<PackageRecord> {
    const { data } = await this.client.put(`/api/v1/packages/${encodeURIComponent(packageId)}`, request);
    return data as PackageRecord;
  }

  async remove(packageId: string): Promise<void> {
    await this.client.delete(`/api/v1/packages/${encodeURIComponent(packageId)}`);
  }

  async publish(applicationId: string, changeNote?: string): Promise<unknown> {
    const { data } = await this.client.post(`/api/v1/applications/${encodeURIComponent(applicationId)}/publish-packages`, { changeNote });
    return data;
  }

  async publicPricing(applicationId: string): Promise<PublicPricingResult | null> {
    try {
      const { data } = await this.client.get(`/api/v1/public/applications/${encodeURIComponent(applicationId)}/pricing`);
      return data as PublicPricingResult;
    } catch (reason) {
      if (reason && typeof reason === 'object' && 'response' in reason) {
        const status = (reason as { response?: { status?: number } }).response?.status;
        if (status === 404) return null;
      }
      throw reason;
    }
  }
}
