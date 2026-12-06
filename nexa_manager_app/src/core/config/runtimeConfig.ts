export interface RuntimeConfig {
  authServiceUrl: string;
  appServiceUrl: string;
  authApplicationCode: string;
  hubUrl: string;
  authUrl: string;
  appManagerUrl: string;
  helpUrl: string;
  notifySignalrUrl?: string;
}

declare global {
  interface Window {
    __NEXA_RUNTIME_CONFIG__?: Partial<RuntimeConfig>;
  }
}

const env = import.meta.env;
const runtimeOverrides = typeof window !== 'undefined' ? window.__NEXA_RUNTIME_CONFIG__ : undefined;

export const runtimeConfig: RuntimeConfig = {
  authServiceUrl: runtimeOverrides?.authServiceUrl || env.VITE_AUTH_SERVICE_URL || 'http://localhost:5080',
  appServiceUrl: runtimeOverrides?.appServiceUrl || env.VITE_APP_SERVICE_URL || '/service-api',
  authApplicationCode: runtimeOverrides?.authApplicationCode || env.VITE_AUTH_APPLICATION_CODE || 'NEX-IDENTITY',
  hubUrl: runtimeOverrides?.hubUrl || env.VITE_NEXA_HUB_URL || 'http://localhost:3001',
  authUrl: runtimeOverrides?.authUrl || env.VITE_NEXA_AUTH_URL || 'http://localhost:3000',
  appManagerUrl: runtimeOverrides?.appManagerUrl || env.VITE_NEXA_APP_MANAGER_URL || '/app-manager',
  helpUrl: runtimeOverrides?.helpUrl || env.VITE_NEXA_HELP_URL || 'http://localhost:5175',
  notifySignalrUrl: runtimeOverrides?.notifySignalrUrl || env.VITE_NOTIFY_SIGNALR_URL || '',
};
