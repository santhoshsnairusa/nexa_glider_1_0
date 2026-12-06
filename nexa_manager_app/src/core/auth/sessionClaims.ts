import { container } from '../di/container';

export type DashboardRole = 'platform' | 'tenant' | 'subscriber';

export interface SessionClaims {
  roles: string[];
  permissions: string[];
  userId?: string;
  applicationId?: string;
  tenantId?: string;
}

export function getSessionClaims(): SessionClaims {
  const token = container.tokens.getAccessToken();
  if (!token) return { roles: [], permissions: [] };

  try {
    const encoded = token.split('.')[1];
    if (!encoded) return { roles: [], permissions: [] };
    const base64 = encoded.replace(/-/g, '+').replace(/_/g, '/');
    const payload = JSON.parse(atob(base64.padEnd(base64.length + (4 - base64.length % 4) % 4, '='))) as Record<string, unknown>;
    const splitClaim = (value: unknown) => typeof value === 'string'
      ? value.split(/\s+/).filter(Boolean)
      : [];

    return {
      roles: splitClaim(payload.roles),
      permissions: splitClaim(payload.permissions),
      userId: typeof payload.sub === 'string' ? payload.sub : undefined,
      applicationId: typeof payload.applicationId === 'string' ? payload.applicationId : undefined,
      tenantId: typeof payload.tenantId === 'string' ? payload.tenantId : undefined,
    };
  } catch {
    return { roles: [], permissions: [] };
  }
}

export function getDashboardRole(): DashboardRole {
  const claims = getSessionClaims();
  if (claims.roles.some((role) =>
    role === 'PLATFORM_SUPER_ADMIN' || role === 'NEXA_APPS_ADMIN' ||
    role === 'SUPER_ADMIN' || role === 'ADMIN' || role === 'NEXA_ADMIN')) {
    return 'platform';
  }
  if (claims.roles.some((role) => role.includes('TENANT'))) return 'tenant';
  return 'subscriber';
}

export function hasPermission(permission: string): boolean {
  const claims = getSessionClaims();
  return claims.permissions.includes(permission) ||
    claims.roles.includes('PLATFORM_SUPER_ADMIN') ||
    claims.roles.includes('SUPER_ADMIN') ||
    claims.roles.includes('ADMIN') ||
    claims.roles.includes('NEXA_ADMIN') ||
    claims.roles.includes('SUPER_ADMIN') ||
    claims.roles.includes('NEXA_APPS_ADMIN');
}
