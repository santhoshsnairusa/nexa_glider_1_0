import type { AxiosInstance } from 'axios';
import type { TokenManager } from '../../core/auth/tokenManager';
import type { LoginRequest, LoginResponse } from './authTypes';

export interface IAuthService {
  login(request: LoginRequest): Promise<LoginResponse>;
  logout(): Promise<void>;
}

export class AuthService implements IAuthService {
  private readonly client: AxiosInstance;
  private readonly tokens: TokenManager;

  constructor(client: AxiosInstance, tokens: TokenManager) {
    this.client = client;
    this.tokens = tokens;
  }

  async login(request: LoginRequest): Promise<LoginResponse> {
    const { data } = await this.client.post('/api/auth/login', request);
    const payload = data.data as LoginResponse;
    this.tokens.setTokens(payload);
    return payload;
  }

  async logout(): Promise<void> {
    try {
      await this.client.post('/api/auth/logout');
    } finally {
      this.tokens.clear();
    }
  }
}
