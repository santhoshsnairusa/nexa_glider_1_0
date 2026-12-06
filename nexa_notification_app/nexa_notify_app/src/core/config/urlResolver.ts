export interface NotifyBaseUrls {
  appBaseUrl: string;
  appBasePath: string;
  notifyApiBaseUrl: string;
  signalrHubUrl: string;
  authServiceUrl: string;
  authUiBaseUrl: string;
  assetBaseUrl: string;
  helpBaseUrl: string;
  callbackBaseUrl: string;
}

const SAFE_PROTOCOLS = new Set(['http:', 'https:']);
const FORBIDDEN_HELP_TERMS = /(token|password|secret|apikey|api_key|bearer|jwt|authorization)/i;

export function normalizeBaseUrl(raw: string): string {
  const trimmed = raw.trim();
  if (!trimmed) return '';
  if (trimmed.startsWith('/')) {
    const collapsed = trimmed.replace(/\/{2,}/g, '/').replace(/\/+$/, '');
    return collapsed || '/';
  }
  const parsed = new URL(trimmed);
  if (!SAFE_PROTOCOLS.has(parsed.protocol)) {
    throw new Error(`Unsupported URL protocol "${parsed.protocol}". Expected http: or https:.`);
  }
  const path = parsed.pathname.replace(/\/{2,}/g, '/').replace(/\/+$/, '');
  return `${parsed.origin}${path}`;
}

export function joinUrl(
  baseUrl: string,
  path = '',
  query?: Record<string, string | number | boolean | null | undefined>,
): string {
  const normalizedBase = normalizeBaseUrl(baseUrl);
  if (!normalizedBase) throw new Error('Base URL is required.');

  const cleanedPath = path.trim().replace(/^\/+/, '').replace(/\/{2,}/g, '/');
  let combined = normalizedBase;
  if (cleanedPath) {
    combined = normalizedBase === '/' ? `/${cleanedPath}` : `${normalizedBase}/${cleanedPath}`;
  }

  if (query) {
    const params = new URLSearchParams();
    for (const [k, v] of Object.entries(query)) {
      if (v === undefined || v === null || v === '') continue;
      params.set(k, String(v));
    }
    const qs = params.toString();
    if (qs) combined += `?${qs}`;
  }

  return combined;
}

export function isLocalHostName(hostname: string): boolean {
  const h = hostname.trim().toLowerCase();
  return h === 'localhost' || h === '127.0.0.1' || h === '::1';
}

export function validateProductionBaseUrls(urls: NotifyBaseUrls, runtimeEnv: string, browserHostname?: string): string[] {
  const isProd =
    runtimeEnv.trim().toLowerCase() === 'production' ||
    (Boolean(browserHostname) && !isLocalHostName(browserHostname!));
  if (!isProd) return [];

  const errors: string[] = [];
  const entries: Array<[string, string]> = [
    ['APP_BASE_URL', urls.appBaseUrl],
    ['NOTIFY_API_BASE_URL', urls.notifyApiBaseUrl],
    ['NOTIFY_SIGNALR_URL', urls.signalrHubUrl],
    ['AUTH_SERVICE_URL', urls.authServiceUrl],
    ['AUTH_UI_BASE_URL', urls.authUiBaseUrl],
    ['HELP_BASE_URL', urls.helpBaseUrl],
  ];

  for (const [name, value] of entries) {
    if (!value) continue;
    try {
      const parsed = new URL(value);
      if (isLocalHostName(parsed.hostname)) {
        errors.push(`${name} must not point to localhost in production ("${value}").`);
      }
      if (parsed.protocol !== 'https:') {
        errors.push(`${name} must use HTTPS in production ("${value}").`);
      }
    } catch {
      if (!value.startsWith('/')) {
        errors.push(`${name} is not a valid URL ("${value}").`);
      }
    }
  }
  return errors;
}

export class NotifyUrlResolver {
  private readonly bases: NotifyBaseUrls;

  constructor(bases: NotifyBaseUrls) {
    this.bases = {
      ...bases,
      appBaseUrl: normalizeBaseUrl(bases.appBaseUrl),
      notifyApiBaseUrl: normalizeBaseUrl(bases.notifyApiBaseUrl),
      signalrHubUrl: normalizeBaseUrl(bases.signalrHubUrl),
      authServiceUrl: normalizeBaseUrl(bases.authServiceUrl),
      authUiBaseUrl: normalizeBaseUrl(bases.authUiBaseUrl),
      assetBaseUrl: normalizeBaseUrl(bases.assetBaseUrl),
      helpBaseUrl: normalizeBaseUrl(bases.helpBaseUrl),
      callbackBaseUrl: normalizeBaseUrl(bases.callbackBaseUrl),
    };
  }

  getBases(): NotifyBaseUrls {
    return { ...this.bases };
  }

  apiUrl(path: string, query?: Record<string, string | number | boolean | null | undefined>): string {
    return joinUrl(this.bases.notifyApiBaseUrl, path, query);
  }

  authApiUrl(path: string): string {
    return joinUrl(this.bases.authServiceUrl, path);
  }

  signalrUrl(tenantId?: string): string {
    return joinUrl(this.bases.signalrHubUrl, '', tenantId ? { tenantId } : undefined);
  }

  assetUrl(path: string): string {
    return joinUrl(this.bases.assetBaseUrl, path);
  }

  helpUrl(projectCode = 'nexa-notify', moduleCode?: string, topicSlug?: string): string {
    let path = `help/${encodeURIComponent(projectCode)}`;
    if (moduleCode && !FORBIDDEN_HELP_TERMS.test(moduleCode)) {
      path += `/${encodeURIComponent(moduleCode)}`;
      if (topicSlug && !FORBIDDEN_HELP_TERMS.test(topicSlug)) {
        path += `/${encodeURIComponent(topicSlug)}`;
      }
    }
    return joinUrl(this.bases.helpBaseUrl, path);
  }

  setupGuideUrl(anchor?: string): string {
    const base = joinUrl(this.bases.appBaseUrl, 'help.html');
    const safeAnchor = anchor?.trim().replace(/^#/, '').replace(/[^a-zA-Z0-9_-]/g, '');
    return safeAnchor ? `${base}#${safeAnchor}` : base;
  }
}
