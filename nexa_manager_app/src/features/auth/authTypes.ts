export interface LoginRequest {
  email: string;
  password: string;
  applicationCode: string;
}

export interface LoginResponse {
  accessToken: string;
  refreshToken?: string;
  refreshTokenId?: string;
}
