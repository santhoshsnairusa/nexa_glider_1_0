import { normalizeBaseUrl } from '../publicProducts/urlResolver';

function hasControlChars(value: string): boolean {
  for (let i = 0; i < value.length; i += 1) {
    const code = value.charCodeAt(i);
    if (code <= 31 || code === 127) return true;
  }
  return false;
}

/**
 * Validates and normalizes a return path after Application Manager sign-in.
 * Rejects external origins, protocol-relative URLs, non-HTTP(S) schemes, and path traversal.
 * Returns a safe app-internal relative path (starting with "/") or null if invalid.
 */
export function validateReturnPath(
  rawReturnTo: string | null | undefined,
  configuredAppBaseUrl?: string,
): string | null {
  if (!rawReturnTo) return null;
  const trimmed = rawReturnTo.trim();
  if (!trimmed || hasControlChars(trimmed)) return null;

  // Reject backslashes and protocol-relative URLs (e.g. "//evil.com", "/\evil.com")
  if (trimmed.includes('\\') || trimmed.startsWith('//')) {
    return null;
  }

  // Case 1: relative app path (e.g. "/onboarding?applicationId=123" or "/products/index.html?productId=123")
  if (trimmed.startsWith('/')) {
    try {
      const parsed = new URL(trimmed, 'https://nexa-internal.local');
      if (parsed.origin !== 'https://nexa-internal.local') {
        return null;
      }
      const normalizedPath = parsed.pathname.replace(/\/{2,}/g, '/');
      if (normalizedPath === '/login' || normalizedPath.startsWith('/login/')) {
        return null;
      }
      return `${normalizedPath}${parsed.search}${parsed.hash}`;
    } catch {
      return null;
    }
  }

  // Case 2: absolute URL — ONLY accepted if it matches the configured APP_BASE_URL origin & subpath prefix
  if (!configuredAppBaseUrl) {
    return null;
  }

  try {
    const normalizedBase = normalizeBaseUrl(configuredAppBaseUrl);
    if (!normalizedBase || normalizedBase.startsWith('/')) {
      return null;
    }
    const baseParsed = new URL(normalizedBase);
    const candidate = new URL(trimmed);

    if (candidate.protocol !== 'http:' && candidate.protocol !== 'https:') {
      return null;
    }
    if (candidate.origin !== baseParsed.origin) {
      return null;
    }

    const basePath = baseParsed.pathname.replace(/\/+$/, '');
    const candidatePath = candidate.pathname.replace(/\/{2,}/g, '/');
    if (basePath && candidatePath !== basePath && !candidatePath.startsWith(`${basePath}/`)) {
      return null;
    }

    const relativePath = basePath ? candidatePath.slice(basePath.length) || '/' : candidatePath;
    if (relativePath === '/login' || relativePath.startsWith('/login/')) {
      return null;
    }

    return `${relativePath}${candidate.search}${candidate.hash}`;
  } catch {
    return null;
  }
}

/**
 * Checks whether a validated return path is allowed for the user's backend-verified capabilities.
 */
export function isReturnPathAuthorized(
  returnPath: string,
  capabilities: {
    isPlatformAdmin: boolean;
    isApplicationAdmin: boolean;
    administeredApplicationIds: string[];
    canManageSubscriptions: boolean;
    canManageUsers: boolean;
    effectivePermissions: string[];
  },
): boolean {
  const pathOnly = returnPath.split(/[?#]/)[0].replace(/\/+$/, '') || '/';

  // Public product catalog, dashboard, and onboarding are accessible to any authenticated user
  if (
    pathOnly === '/dashboard' ||
    pathOnly === '/onboarding' ||
    pathOnly === '/products' ||
    pathOnly === '/products/index.html'
  ) {
    return true;
  }

  if (pathOnly === '/approvals' || pathOnly === '/sales-requests') {
    return capabilities.isPlatformAdmin;
  }

  if (pathOnly === '/application-lookups') {
    return capabilities.isPlatformAdmin || capabilities.effectivePermissions.includes('SETTINGS_MANAGE');
  }

  if (pathOnly === '/permissions') {
    return capabilities.isPlatformAdmin || capabilities.effectivePermissions.includes('ROLE_VIEW');
  }

  if (pathOnly === '/audit') {
    return capabilities.isPlatformAdmin || capabilities.effectivePermissions.includes('AUDIT_VIEW');
  }

  if (pathOnly === '/applications') {
    return capabilities.isPlatformAdmin || capabilities.isApplicationAdmin;
  }

  if (pathOnly.startsWith('/applications/')) {
    const appId = decodeURIComponent(pathOnly.slice('/applications/'.length));
    return (
      capabilities.isPlatformAdmin ||
      (capabilities.isApplicationAdmin && capabilities.administeredApplicationIds.includes(appId))
    );
  }

  if (pathOnly === '/subscriptions') {
    return capabilities.isPlatformAdmin || capabilities.canManageSubscriptions;
  }

  if (pathOnly === '/tenants' || pathOnly === '/users') {
    return capabilities.isPlatformAdmin || capabilities.canManageUsers;
  }

  return false;
}
