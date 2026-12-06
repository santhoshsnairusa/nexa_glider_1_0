export interface UrlQueryParams {
  [key: string]: string | number | boolean | null | undefined;
}

export type PublicProductViewMode = 'cardview' | 'listview';

export function detectExplicitViewModeFromPathname(pathname?: string): PublicProductViewMode | null {
  if (!pathname) return null;
  const normalized = pathname.replace(/\/+$/, '').toLowerCase();
  if (normalized.endsWith('/products/listview')) return 'listview';
  if (normalized.endsWith('/products/cardview')) return 'cardview';
  return null;
}

export function parseInitialViewMode(
  explicit?: PublicProductViewMode,
  pathname?: string,
  search?: string,
): PublicProductViewMode {
  if (explicit) return explicit;
  const targetPathname = pathname ?? (typeof window !== 'undefined' ? window.location.pathname : '');
  const fromPath = detectExplicitViewModeFromPathname(targetPathname);
  if (fromPath) return fromPath;

  const targetSearch = search ?? (typeof window !== 'undefined' ? window.location.search : '');
  const rawView = new URLSearchParams(targetSearch).get('view')?.trim().toLowerCase();
  if (rawView === 'list' || rawView === 'listview' || rawView === 'matrix') return 'listview';
  return 'cardview';
}

export function buildViewModeLocationUrl(currentHref: string, nextView: PublicProductViewMode): string {
  const nextUrl = new URL(currentHref);
  const cleanedPath = nextUrl.pathname.replace(/\/{2,}/g, '/');

  if (/\/products\/(index\.html|cardview|listview)\/?$/i.test(cleanedPath)) {
    nextUrl.pathname = cleanedPath.replace(/\/products\/(index\.html|cardview|listview)\/?$/i, `/products/${nextView}`);
  } else if (/\/products\/?$/i.test(cleanedPath)) {
    nextUrl.pathname = cleanedPath.replace(/\/products\/?$/i, `/products/${nextView}`);
  } else {
    nextUrl.searchParams.set('view', nextView);
    return nextUrl.toString();
  }

  nextUrl.searchParams.delete('view');
  return nextUrl.toString();
}

export interface HelpLinkDescriptor {
  projectCode?: string;
  moduleCode?: string;
  topicSlug?: string;
  query?: string;
  anchor?: string;
}

export interface PublicProductBaseUrls {
  appBaseUrl: string;
  publicApiBaseUrl: string;
  assetBaseUrl: string;
  authBaseUrl: string;
  helpBaseUrl: string;
}

const FORBIDDEN_HELP_TERM = /(token|password|passwd|secret|apikey|api_key|authorization|bearer|email|phone|ssn|jwt|credential)/i;
const SAFE_HTTP_PROTOCOLS = new Set(['http:', 'https:']);

/**
 * Normalizes a base URL so trailing slashes are removed consistently while preserving
 * any configured deployment subpath (e.g. https://example.com/application_manager/).
 */
export function normalizeBaseUrl(baseUrl: string): string {
  const trimmed = baseUrl.trim();
  if (!trimmed) return '';

  // Relative base path (e.g. "/application_manager/" or "/")
  if (trimmed.startsWith('/')) {
    const collapsed = trimmed.replace(/\/{2,}/g, '/').replace(/\/+$/, '');
    return collapsed || '/';
  }

  const parsed = new URL(trimmed);
  if (!SAFE_HTTP_PROTOCOLS.has(parsed.protocol)) {
    throw new Error(`Unsupported URL protocol "${parsed.protocol}". Expected http: or https:.`);
  }

  const normalizedPath = parsed.pathname.replace(/\/{2,}/g, '/').replace(/\/+$/, '');
  return `${parsed.origin}${normalizedPath}`;
}

/**
 * Joins a base URL (preserving any subpath) with a relative endpoint/resource path,
 * optional query parameters, and optional hash anchor, avoiding duplicate slashes.
 */
export function joinUrl(
  baseUrl: string,
  path = '',
  options?: {
    query?: UrlQueryParams;
    anchor?: string;
  },
): string {
  const normalizedBase = normalizeBaseUrl(baseUrl);
  if (!normalizedBase) {
    throw new Error('Base URL is required to resolve URL.');
  }

  const trimmedPath = path.trim();
  let pathPart = trimmedPath;
  let embeddedQuery = '';
  let embeddedHash = '';

  const hashIndex = pathPart.indexOf('#');
  if (hashIndex >= 0) {
    embeddedHash = pathPart.slice(hashIndex + 1);
    pathPart = pathPart.slice(0, hashIndex);
  }

  const queryIndex = pathPart.indexOf('?');
  if (queryIndex >= 0) {
    embeddedQuery = pathPart.slice(queryIndex + 1);
    pathPart = pathPart.slice(0, queryIndex);
  }

  const cleanedSegments = pathPart
    .replace(/^\/+/, '')
    .replace(/\/{2,}/g, '/');

  let combined: string;
  if (!cleanedSegments) {
    combined = normalizedBase;
  } else if (normalizedBase === '/') {
    combined = `/${cleanedSegments}`;
  } else {
    combined = `${normalizedBase}/${cleanedSegments}`;
  }

  const searchParams = new URLSearchParams(embeddedQuery);
  if (options?.query) {
    for (const [key, value] of Object.entries(options.query)) {
      if (value === undefined || value === null || value === '') continue;
      searchParams.set(key, String(value));
    }
  }

  const queryString = searchParams.toString();
  const finalAnchor = (options?.anchor ?? embeddedHash).trim().replace(/^#/, '');
  return `${combined}${queryString ? `?${queryString}` : ''}${finalAnchor ? `#${finalAnchor}` : ''}`;
}

/**
 * Resolves an asset path against ASSET_BASE_URL while allowing already-absolute HTTP(S) URLs
 * and blocking unsafe schemes like javascript: or data:.
 */
export function resolveAssetUrl(assetBaseUrl: string, assetPath?: string | null): string | null {
  if (!assetPath) return null;
  const trimmed = assetPath.trim();
  if (!trimmed) return null;

  if (/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(trimmed)) {
    try {
      const parsed = new URL(trimmed);
      return SAFE_HTTP_PROTOCOLS.has(parsed.protocol) ? parsed.toString() : null;
    } catch {
      return null;
    }
  }

  return joinUrl(assetBaseUrl, trimmed);
}

function sanitizeHelpQuery(query?: string): string | undefined {
  if (!query) return undefined;
  const safe = query
    .trim()
    .split(/\s+/)
    .filter((word) => word && !FORBIDDEN_HELP_TERM.test(word) && !word.includes('@'))
    .join(' ')
    .trim();
  return safe || undefined;
}

export class PublicProductUrlResolver {
  private readonly bases: PublicProductBaseUrls;

  constructor(bases: PublicProductBaseUrls) {
    this.bases = {
      appBaseUrl: normalizeBaseUrl(bases.appBaseUrl),
      publicApiBaseUrl: normalizeBaseUrl(bases.publicApiBaseUrl),
      assetBaseUrl: normalizeBaseUrl(bases.assetBaseUrl),
      authBaseUrl: normalizeBaseUrl(bases.authBaseUrl),
      helpBaseUrl: normalizeBaseUrl(bases.helpBaseUrl),
    };
  }

  getBaseUrls(): PublicProductBaseUrls {
    return { ...this.bases };
  }

  appUrl(path = '', options?: { query?: UrlQueryParams; anchor?: string }): string {
    return joinUrl(this.bases.appBaseUrl, path, options);
  }

  apiUrl(endpoint: string, query?: UrlQueryParams): string {
    return joinUrl(this.bases.publicApiBaseUrl, endpoint, { query });
  }

  assetUrl(assetPath?: string | null): string | null {
    return resolveAssetUrl(this.bases.assetBaseUrl, assetPath);
  }

  authUrl(path = '', options?: { query?: UrlQueryParams; anchor?: string }): string {
    return joinUrl(this.bases.authBaseUrl, path, options);
  }

  helpUrl(target: HelpLinkDescriptor = {}): string {
    let path = '';
    if (target.projectCode?.trim()) {
      path = `help/${encodeURIComponent(target.projectCode.trim())}`;
      if (target.moduleCode?.trim()) {
        path += `/${encodeURIComponent(target.moduleCode.trim())}`;
        if (target.topicSlug?.trim()) {
          path += `/${encodeURIComponent(target.topicSlug.trim())}`;
        }
      }
    }

    const safeQuery = sanitizeHelpQuery(target.query);
    const safeAnchor = target.anchor?.trim().replace(/^#/, '').replace(/[^a-zA-Z0-9_-]/g, '');
    return joinUrl(this.bases.helpBaseUrl, path, {
      query: safeQuery ? { q: safeQuery } : undefined,
      anchor: safeAnchor || undefined,
    });
  }

  productCatalogUrl(query?: UrlQueryParams): string {
    return this.appUrl('products/index.html', { query });
  }

  productCatalogViewUrl(view: PublicProductViewMode, query?: UrlQueryParams): string {
    return this.appUrl(`products/${view}`, { query });
  }

  productDetailUrl(
    productId: string,
    options?: { anchor?: string; view?: PublicProductViewMode },
  ): string {
    const path = options?.view ? `products/${options.view}` : 'products/index.html';
    return this.appUrl(path, {
      query: { productId },
      anchor: options?.anchor,
    });
  }

  packageDetailUrl(
    productId: string,
    packageCode: string,
    options?: { view?: PublicProductViewMode },
  ): string {
    const path = options?.view ? `products/${options.view}` : 'products/index.html';
    return this.appUrl(path, {
      query: { productId, package: packageCode },
      anchor: 'pricing',
    });
  }

  subscribeActionUrl(productId: string, packageId?: string): string {
    return this.managerLoginUrl('/onboarding', {
      applicationId: productId,
      packageId,
    });
  }

  /**
   * Builds the Application Manager login URL from APP_BASE_URL with a validated
   * relative return destination (preserving intended product/subscription context).
   */
  managerLoginUrl(returnToPath = '/dashboard', query?: UrlQueryParams): string {
    const cleanedPath = `/${returnToPath.trim().replace(/^\/+/, '').replace(/\/{2,}/g, '/')}`;
    const returnParams = new URLSearchParams();
    if (query) {
      for (const [key, value] of Object.entries(query)) {
        if (value === undefined || value === null || value === '') continue;
        returnParams.set(key, String(value));
      }
    }
    const qs = returnParams.toString();
    const returnTo = `${cleanedPath}${qs ? `?${qs}` : ''}`;
    return this.appUrl('login', {
      query: { returnTo },
    });
  }

  authRedirectUrl(returnToAppPath: string, query?: UrlQueryParams): string {
    const redirectTarget = this.appUrl(returnToAppPath, { query });
    return this.authUrl('login', {
      query: { redirect: redirectTarget },
    });
  }
}
