import { NotifyUrlResolver, validateProductionBaseUrls, type NotifyBaseUrls } from './urlResolver';

export interface WindowNotifyConfig {
  RUNTIME_ENV?: string;
  APP_BASE_URL?: string;
  APP_BASE_PATH?: string;
  NOTIFY_API_BASE_URL?: string;
  NOTIFY_SIGNALR_URL?: string;
  AUTH_SERVICE_URL?: string;
  AUTH_UI_BASE_URL?: string;
  ASSET_BASE_URL?: string;
  HELP_BASE_URL?: string;
  CALLBACK_BASE_URL?: string;
  AUTH_APPLICATION_CODE?: string;
}

declare global {
  interface Window {
    __NEXA_NOTIFY_CONFIG__?: WindowNotifyConfig;
  }
}

export interface NotifyRuntimeSettings {
  runtimeEnv: string;
  isDevelopment: boolean;
  authApplicationCode: string;
  urls: NotifyBaseUrls;
  resolver: NotifyUrlResolver;
  configErrors: string[];
}

function readValue(runtimeVal: string | undefined, envVal: string | undefined, fallback: string): string {
  if (runtimeVal && runtimeVal.trim()) return runtimeVal.trim();
  if (envVal && envVal.trim()) return envVal.trim();
  return fallback;
}

export function loadNotifyRuntimeSettings(): NotifyRuntimeSettings {
  const win = typeof window !== 'undefined' ? window.__NEXA_NOTIFY_CONFIG__ : undefined;
  const origin = typeof window !== 'undefined' && window.location?.origin ? window.location.origin : '';
  const hostname = typeof window !== 'undefined' ? window.location?.hostname : undefined;
  const env = import.meta.env ?? {};

  const runtimeEnv = readValue(win?.RUNTIME_ENV, env.VITE_RUNTIME_ENV as string | undefined, env.MODE === 'development' ? 'development' : 'production');
  const appBasePath = readValue(win?.APP_BASE_PATH, env.VITE_APP_BASE_PATH as string | undefined, '/');
  const appBaseUrl = readValue(win?.APP_BASE_URL, env.VITE_APP_BASE_URL as string | undefined, origin ? `${origin}${appBasePath}` : '/');
  const notifyApiBaseUrl = readValue(win?.NOTIFY_API_BASE_URL, env.VITE_NOTIFY_API_BASE_URL as string | undefined, appBaseUrl);
  const signalrHubUrl = readValue(win?.NOTIFY_SIGNALR_URL, env.VITE_NOTIFY_SIGNALR_URL as string | undefined, `${notifyApiBaseUrl.replace(/\/+$/, '')}/hubs/notifications`);
  const authServiceUrl = readValue(win?.AUTH_SERVICE_URL, env.VITE_AUTH_SERVICE_URL as string | undefined, notifyApiBaseUrl);
  const authUiBaseUrl = readValue(win?.AUTH_UI_BASE_URL, env.VITE_AUTH_UI_BASE_URL as string | undefined, appBaseUrl);
  const assetBaseUrl = readValue(win?.ASSET_BASE_URL, env.VITE_ASSET_BASE_URL as string | undefined, appBaseUrl);
  const helpBaseUrl = readValue(win?.HELP_BASE_URL, env.VITE_HELP_BASE_URL as string | undefined, appBaseUrl);
  const callbackBaseUrl = readValue(win?.CALLBACK_BASE_URL, env.VITE_CALLBACK_BASE_URL as string | undefined, `${appBaseUrl.replace(/\/+$/, '')}/callback`);
  const authApplicationCode = readValue(win?.AUTH_APPLICATION_CODE, env.VITE_AUTH_APPLICATION_CODE as string | undefined, 'NEX-IDENTITY');

  const urls: NotifyBaseUrls = {
    appBaseUrl,
    appBasePath,
    notifyApiBaseUrl,
    signalrHubUrl,
    authServiceUrl,
    authUiBaseUrl,
    assetBaseUrl,
    helpBaseUrl,
    callbackBaseUrl,
  };

  const configErrors = validateProductionBaseUrls(urls, runtimeEnv, hostname);

  return {
    runtimeEnv,
    isDevelopment: runtimeEnv.toLowerCase() === 'development',
    authApplicationCode,
    urls,
    resolver: new NotifyUrlResolver(urls),
    configErrors,
  };
}
