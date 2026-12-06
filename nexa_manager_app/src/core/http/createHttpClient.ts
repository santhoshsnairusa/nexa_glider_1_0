import axios, { type AxiosInstance } from 'axios';
import type { TokenManager } from '../auth/tokenManager';

export function createHttpClient(baseUrl: string, tokens: TokenManager): AxiosInstance {
  const client = axios.create({
    baseURL: baseUrl,
    timeout: 15000,
    headers: { 'Content-Type': 'application/json' },
  });

  client.interceptors.request.use((config) => {
    const token = tokens.getAccessToken();
    if (token) config.headers.Authorization = `Bearer ${token}`;
    return config;
  });

  client.interceptors.response.use(
    (response) => response,
    (error) => {
      if (error.response?.status === 401) {
        window.dispatchEvent(new CustomEvent('nexa:unauthorized'));
      }
      return Promise.reject(error);
    },
  );

  return client;
}
