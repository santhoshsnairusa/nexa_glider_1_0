import type { AxiosInstance } from 'axios';

export interface UserOption {
  id: string;
  email: string;
  displayName: string | null;
  firstName?: string | null;
  lastName?: string | null;
  userNumber?: string;
}

export interface UserSearchPage {
  items: UserOption[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface IUserDirectoryService {
  getCurrentUser(): Promise<UserOption>;
  getUser(id: string): Promise<UserOption>;
  searchUsers(query: string, page: number, pageSize: number): Promise<UserSearchPage>;
}

const endpoints = {
  currentUser: '/api/auth/me',
  searchUsers: '/api/auth/users/search',
} as const;

export class UserDirectoryService implements IUserDirectoryService {
  private readonly client: AxiosInstance;

  constructor(client: AxiosInstance) {
    this.client = client;
  }

  async getCurrentUser(): Promise<UserOption> {
    const { data } = await this.client.get(endpoints.currentUser);
    return data.data as UserOption;
  }

  async getUser(id: string): Promise<UserOption> {
    const { data } = await this.client.get(`/api/auth/users/${encodeURIComponent(id)}`);
    return data.data as UserOption;
  }

  async searchUsers(query: string, page: number, pageSize: number): Promise<UserSearchPage> {
    const { data } = await this.client.get(endpoints.searchUsers, {
      params: { query: query.trim(), status: 'ACTIVE', page, pageSize },
    });
    return data.data as UserSearchPage;
  }
}