export interface HelpRuntimeConfig {
  helpOrigin: string;
  appServiceUrl: string;
  managerUiUrl: string;
  authUiUrl: string;
}

declare global {
  interface Window {
    __NEXA_HELP_RUNTIME_CONFIG__?: Partial<HelpRuntimeConfig>;
  }
}

const env = import.meta.env;

function trimTrailingSlash(value: string): string {
  return value.trim().replace(/\/+$/, '');
}

export function resolveHelpRuntimeConfig(
  overrides?: Partial<HelpRuntimeConfig>,
  envSource: Record<string, string | undefined> = env,
): HelpRuntimeConfig {
  const winConfig = typeof window !== 'undefined' ? window.__NEXA_HELP_RUNTIME_CONFIG__ : undefined;
  const pick = (overrideVal?: string, winVal?: string, envVal?: string, fallback = '') =>
    trimTrailingSlash(overrideVal || winVal || envVal || fallback);

  return {
    helpOrigin: pick(overrides?.helpOrigin, winConfig?.helpOrigin, envSource.VITE_HELP_ORIGIN, 'http://localhost:5175'),
    appServiceUrl: pick(overrides?.appServiceUrl, winConfig?.appServiceUrl, envSource.VITE_APP_SERVICE_URL, '/service-api'),
    managerUiUrl: pick(overrides?.managerUiUrl, winConfig?.managerUiUrl, envSource.VITE_MANAGER_UI_URL, 'http://localhost:5173'),
    authUiUrl: pick(overrides?.authUiUrl, winConfig?.authUiUrl, envSource.VITE_AUTH_UI_URL, 'http://localhost:5174'),
  };
}

export const helpRuntimeConfig: HelpRuntimeConfig = resolveHelpRuntimeConfig();
