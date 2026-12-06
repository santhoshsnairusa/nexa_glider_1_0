import type { AxiosInstance } from 'axios';
import type { UserDashboardContext } from './dashboardContextTypes';

export interface IDashboardContextService {
  getContext(): Promise<UserDashboardContext>;
}

export class DashboardContextService implements IDashboardContextService {
  private readonly http: AxiosInstance;

  constructor(http: AxiosInstance) {
    this.http = http;
  }

  async getContext(): Promise<UserDashboardContext> {
    const response = await this.http.get<{ data?: UserDashboardContext } | UserDashboardContext>(
      '/api/apps/dashboard/context',
    );
    const body = response.data;
    if (body && typeof body === 'object' && 'data' in body && body.data) {
      return body.data;
    }
    return body as UserDashboardContext;
  }
}
