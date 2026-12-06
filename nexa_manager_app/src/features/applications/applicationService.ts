import type { AxiosInstance } from 'axios';
import type {
  ApplicationRecord,
  ApplicationUserRecord,
  CreateApplicationRequest,
  UpdateApplicationRequest,
} from './applicationTypes';
import type { UserSearchPage } from '../users/userDirectoryService';

export interface IApplicationService {
  list(search?: string): Promise<ApplicationRecord[]>;
  getById(id: string): Promise<ApplicationRecord>;
  listUsers(id: string): Promise<ApplicationUserRecord[]>;
  listUserIds(id: string): Promise<string[]>;
  searchEligibleUsers(id: string, query: string, page: number, pageSize: number): Promise<UserSearchPage>;
  create(request: CreateApplicationRequest): Promise<ApplicationRecord>;
  update(id: string, request: UpdateApplicationRequest): Promise<ApplicationRecord>;
}

const applicationEndpoints = {
  collection: '/api/applications',
  item: (id: string) => `/api/applications/${encodeURIComponent(id)}`,
  users: (id: string) => `/api/apps/${encodeURIComponent(id)}/users`,
  eligibleUsers: (id: string) => `/api/apps/${encodeURIComponent(id)}/users/eligible`,
} as const;

export class ApplicationService implements IApplicationService {
  private readonly centralClient: AxiosInstance;

  constructor(centralClient: AxiosInstance) {
    this.centralClient = centralClient;
  }

  async list(search?: string): Promise<ApplicationRecord[]> {
    const { data } = await this.centralClient.get(applicationEndpoints.collection, {
      params: search ? { search } : undefined,
    });
    return data as ApplicationRecord[];
  }

  async getById(id: string): Promise<ApplicationRecord> {
    const { data } = await this.centralClient.get(applicationEndpoints.item(id));
    if (data && typeof data === 'object' && 'data' in data) {
      return (data as { data: ApplicationRecord }).data;
    }
    return data as ApplicationRecord;
  }

  async listUsers(id: string): Promise<ApplicationUserRecord[]> {
    const { data } = await this.centralClient.get(applicationEndpoints.users(id));
    if (!data?.success || !Array.isArray(data.data)) throw new Error('Unable to load application users.');
    return data.data as ApplicationUserRecord[];
  }

  async listUserIds(id: string): Promise<string[]> {
    const users = await this.listUsers(id);
    return users.map((item) => item.nexaAuthUserId);
  }

  async searchEligibleUsers(id: string, query: string, page: number, pageSize: number): Promise<UserSearchPage> {
    const trimmed = query.trim();
    const { data } = await this.centralClient.get(applicationEndpoints.eligibleUsers(id), {
      params: {
        ...(trimmed ? { query: trimmed } : {}),
        page,
        pageSize,
      },
    });
    if (!data?.success || !data.data) throw new Error('Unable to load eligible users.');
    return data.data as UserSearchPage;
  }

  async create(request: CreateApplicationRequest): Promise<ApplicationRecord> {
    const { data } = await this.centralClient.post(applicationEndpoints.collection, request);
    return data.data as ApplicationRecord;
  }

  async update(id: string, request: UpdateApplicationRequest): Promise<ApplicationRecord> {
    const { data } = await this.centralClient.patch(applicationEndpoints.item(id), request);
    if (data && typeof data === 'object' && 'data' in data) {
      return (data as { data: ApplicationRecord }).data;
    }
    return data as ApplicationRecord;
  }
}
