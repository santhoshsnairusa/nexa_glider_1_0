export interface AuthTokens {
  accessToken: string;
  refreshToken?: string;
  refreshTokenId?: string;
}

export class TokenManager {
  private readonly accessKey = 'nexa_apps_access_token';
  private readonly refreshKey = 'nexa_apps_refresh_token';
  private readonly refreshIdKey = 'nexa_apps_refresh_token_id';

  getAccessToken(): string | null {
    return localStorage.getItem(this.accessKey);
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(this.refreshKey);
  }

  getRefreshTokenId(): string | null {
    return localStorage.getItem(this.refreshIdKey);
  }

  setTokens(tokens: AuthTokens): void {
    localStorage.setItem(this.accessKey, tokens.accessToken);
    if (tokens.refreshToken) localStorage.setItem(this.refreshKey, tokens.refreshToken);
    if (tokens.refreshTokenId) localStorage.setItem(this.refreshIdKey, tokens.refreshTokenId);
  }

  clear(): void {
    localStorage.removeItem(this.accessKey);
    localStorage.removeItem(this.refreshKey);
    localStorage.removeItem(this.refreshIdKey);
  }

  isAuthenticated(): boolean {
    return Boolean(this.getAccessToken());
  }
}
