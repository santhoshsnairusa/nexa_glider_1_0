import { runtimeConfig } from '../config/runtimeConfig';

export interface ContextualHelpTarget {
  projectCode?: string;
  moduleCode?: string;
  topicSlug?: string;
  query?: string;
  anchor?: string;
}

const FORBIDDEN_TERM_PATTERN = /(token|password|passwd|secret|apikey|api_key|bearer|email|phone|ssn|jwt|credential)/i;

function sanitizeQuery(query?: string): string | undefined {
  if (!query) return undefined;
  const filtered = query
    .trim()
    .split(/\s+/)
    .filter((word) => word && !FORBIDDEN_TERM_PATTERN.test(word) && !word.includes('@'))
    .join(' ')
    .trim();
  return filtered || undefined;
}

export function buildHelpUrl(target: ContextualHelpTarget = {}, originOverride?: string): string {
  const origin = (originOverride ?? runtimeConfig.helpUrl).trim().replace(/\/+$/, '');
  let path = '/';

  if (target.projectCode?.trim()) {
    path = `/help/${encodeURIComponent(target.projectCode.trim())}`;
    if (target.moduleCode?.trim()) {
      path += `/${encodeURIComponent(target.moduleCode.trim())}`;
      if (target.topicSlug?.trim()) {
        path += `/${encodeURIComponent(target.topicSlug.trim())}`;
      }
    }
  }

  const params = new URLSearchParams();
  const safeQuery = sanitizeQuery(target.query);
  if (safeQuery) params.set('q', safeQuery);
  const queryString = params.toString();
  const safeAnchor = target.anchor?.trim().replace(/^#/, '').replace(/[^a-zA-Z0-9_-]/g, '');

  return `${origin}${path}${queryString ? `?${queryString}` : ''}${safeAnchor ? `#${safeAnchor}` : ''}`;
}

export function resolveManagerHelpTarget(pathname: string): ContextualHelpTarget {
  if (pathname.startsWith('/applications/')) {
    return { projectCode: 'nexa-manager', moduleCode: 'packages-features', topicSlug: 'packages-and-features' };
  }
  if (pathname.startsWith('/applications')) {
    return { projectCode: 'nexa-manager', moduleCode: 'applications', topicSlug: 'application-registration' };
  }
  if (pathname.startsWith('/onboarding')) {
    return { projectCode: 'nexa-manager', moduleCode: 'subscribers', topicSlug: 'subscriber-onboarding' };
  }
  if (pathname.startsWith('/tenants')) {
    return { projectCode: 'nexa-manager', moduleCode: 'tenants', topicSlug: 'tenant-management' };
  }
  if (pathname.startsWith('/subscriptions')) {
    return { projectCode: 'nexa-manager', moduleCode: 'subscriptions', topicSlug: 'subscriptions-and-seats' };
  }
  if (pathname.startsWith('/approvals')) {
    return { projectCode: 'nexa-manager', moduleCode: 'approvals', topicSlug: 'approval-workflows' };
  }
  if (pathname.startsWith('/sales-requests')) {
    return { projectCode: 'nexa-manager', moduleCode: 'public-products', topicSlug: 'public-product-micro-ui' };
  }
  if (pathname.startsWith('/permissions') || pathname.startsWith('/audit')) {
    return { projectCode: 'nexa-auth', moduleCode: 'roles', topicSlug: 'roles-and-permissions' };
  }
  if (pathname.startsWith('/dashboard')) {
    return { projectCode: 'nexa-auth', moduleCode: 'access', topicSlug: 'application-access' };
  }
  return { projectCode: 'nexa-manager' };
}
