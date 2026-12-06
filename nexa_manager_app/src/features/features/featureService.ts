import type { AxiosInstance } from 'axios';
import type {
  CreateFeatureRequest,
  FeatureCategoryRecord,
  FeatureRecord,
  FeatureSuggestionRecord,
  UpdateFeatureRequest,
} from './featureTypes';

export interface IFeatureService {
  list(applicationId: string): Promise<{ features: FeatureRecord[]; categories: FeatureCategoryRecord[] }>;
  listSuggestions(applicationId: string, featureType: string): Promise<FeatureSuggestionRecord[]>;
  create(applicationId: string, request: CreateFeatureRequest): Promise<FeatureRecord>;
  update(applicationId: string, featureId: string, request: UpdateFeatureRequest): Promise<FeatureRecord>;
  retire(applicationId: string, featureId: string): Promise<FeatureRecord>;
  createCategory(applicationId: string, request: { categoryCode: string; categoryName: string; description?: string; displayOrder: number }): Promise<FeatureCategoryRecord>;
}

export class FeatureService implements IFeatureService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async list(applicationId: string): Promise<{ features: FeatureRecord[]; categories: FeatureCategoryRecord[] }> {
    const { data } = await this.client.get(`/api/apps/${encodeURIComponent(applicationId)}/features`);
    return data.data as { features: FeatureRecord[]; categories: FeatureCategoryRecord[] };
  }

  async listSuggestions(applicationId: string, featureType: string): Promise<FeatureSuggestionRecord[]> {
    const { data } = await this.client.get(
      `/api/apps/${encodeURIComponent(applicationId)}/features/suggestions`,
      { params: { featureType } },
    );
    return (data.data ?? []) as FeatureSuggestionRecord[];
  }

  async create(applicationId: string, request: CreateFeatureRequest): Promise<FeatureRecord> {
    const { data } = await this.client.post(`/api/apps/${encodeURIComponent(applicationId)}/features`, request);
    return data.data as FeatureRecord;
  }

  async update(applicationId: string, featureId: string, request: UpdateFeatureRequest): Promise<FeatureRecord> {
    const { data } = await this.client.put(`/api/apps/${encodeURIComponent(applicationId)}/features/${encodeURIComponent(featureId)}`, request);
    return data.data as FeatureRecord;
  }

  async retire(applicationId: string, featureId: string): Promise<FeatureRecord> {
    const { data } = await this.client.delete(`/api/apps/${encodeURIComponent(applicationId)}/features/${encodeURIComponent(featureId)}`);
    return data.data.feature as FeatureRecord;
  }

  async createCategory(applicationId: string, request: { categoryCode: string; categoryName: string; description?: string; displayOrder: number }): Promise<FeatureCategoryRecord> {
    const { data } = await this.client.post(`/api/apps/${encodeURIComponent(applicationId)}/features/categories`, request);
    return data.data as FeatureCategoryRecord;
  }
}
