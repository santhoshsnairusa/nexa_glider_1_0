export interface HelpRouteTarget {
  projectCode?: string;
  moduleCode?: string;
  topicSlug?: string;
  query?: string;
  anchor?: string;
  includeArchived?: boolean;
}

const FORBIDDEN_PARAM_PATTERN = /(token|password|passwd|secret|apikey|api_key|authorization|bearer|email|phone|ssn|credential|jwt)/i;

function sanitizeSegment(segment: string): string {
  return encodeURIComponent(segment.trim());
}

export function sanitizeHelpSearchQuery(query?: string): string | undefined {
  if (!query) return undefined;
  const trimmed = query.trim();
  if (!trimmed) return undefined;
  if (FORBIDDEN_PARAM_PATTERN.test(trimmed)) {
    return trimmed
      .split(/\s+/)
      .filter((word) => !FORBIDDEN_PARAM_PATTERN.test(word) && !word.includes('@'))
      .join(' ')
      .trim() || undefined;
  }
  return trimmed.replace(/\S+@\S+\.\S+/g, '').trim() || undefined;
}

export function buildHelpPath(target: HelpRouteTarget = {}): string {
  let pathname = '/';
  if (target.projectCode?.trim()) {
    pathname = `/help/${sanitizeSegment(target.projectCode)}`;
    if (target.moduleCode?.trim()) {
      pathname += `/${sanitizeSegment(target.moduleCode)}`;
      if (target.topicSlug?.trim()) {
        pathname += `/${sanitizeSegment(target.topicSlug)}`;
      }
    }
  }

  const params = new URLSearchParams();
  const safeQuery = sanitizeHelpSearchQuery(target.query);
  if (safeQuery) {
    params.set('q', safeQuery);
  }
  if (target.includeArchived) {
    params.set('archived', 'true');
  }

  const search = params.toString();
  const safeAnchor = target.anchor?.trim().replace(/^#/, '').replace(/[^a-zA-Z0-9_-]/g, '');
  return `${pathname}${search ? `?${search}` : ''}${safeAnchor ? `#${safeAnchor}` : ''}`;
}

export function buildAbsoluteHelpUrl(origin: string, target: HelpRouteTarget = {}): string {
  const cleanOrigin = origin.trim().replace(/\/+$/, '');
  const path = buildHelpPath(target);
  return cleanOrigin ? `${cleanOrigin}${path}` : path;
}
