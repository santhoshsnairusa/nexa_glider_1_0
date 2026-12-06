import type { AxiosInstance } from 'axios';

export interface LookupValue {
  id: string;
  code: string;
  displayName: string;
  sortOrder: number;
  isActive: boolean;
  isSystem?: boolean;
}

export interface LookupCategory {
  code: string;
  values: LookupValue[];
}

export interface LookupValueInput {
  displayName: string;
  sortOrder: number;
  isActive: boolean;
}

export interface CreateLookupValueInput extends LookupValueInput {
  code: string;
}

export interface ILookupService {
  getActive(categoryCode: string): Promise<LookupCategory>;
  getManaged(categoryCode: string): Promise<LookupCategory>;
  create(categoryCode: string, value: CreateLookupValueInput): Promise<LookupValue>;
  update(categoryCode: string, id: string, value: LookupValueInput): Promise<LookupValue>;
}

export class LookupService implements ILookupService {
  private readonly authClient: AxiosInstance;

  constructor(authClient: AxiosInstance) {
    this.authClient = authClient;
  }

  async getActive(categoryCode: string): Promise<LookupCategory> {
    const { data } = await this.authClient.get(`/api/auth/lookups/${encodeURIComponent(categoryCode)}`);
    if (!data?.success) throw new Error(data?.error?.message || 'Unable to load lookup values.');
    return data.data as LookupCategory;
  }

  async getManaged(categoryCode: string): Promise<LookupCategory> {
    const { data } = await this.authClient.get(`/api/auth/lookups/${encodeURIComponent(categoryCode)}/manage`);
    if (!data?.success) throw new Error(data?.error?.message || 'Unable to load lookup values.');
    return data.data as LookupCategory;
  }

  async create(categoryCode: string, value: CreateLookupValueInput): Promise<LookupValue> {
    const { data } = await this.authClient.post(`/api/auth/lookups/${encodeURIComponent(categoryCode)}/values`, value);
    if (!data?.success) throw new Error(data?.error?.message || 'Unable to create lookup value.');
    return data.data as LookupValue;
  }

  async update(categoryCode: string, id: string, value: LookupValueInput): Promise<LookupValue> {
    const { data } = await this.authClient.patch(`/api/auth/lookups/${encodeURIComponent(categoryCode)}/values/${encodeURIComponent(id)}`, value);
    if (!data?.success) throw new Error(data?.error?.message || 'Unable to update lookup value.');
    return data.data as LookupValue;
  }
}
