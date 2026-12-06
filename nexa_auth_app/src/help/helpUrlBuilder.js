const FORBIDDEN_PATTERN = /(token|password|passwd|secret|apikey|api_key|bearer|email|phone|ssn|jwt|credential)/i

export function resolveHelpOrigin(overrideOrigin) {
  const configured = overrideOrigin || import.meta.env.VITE_NEXA_HELP_URL || 'http://localhost:5175'
  return String(configured).trim().replace(/\/+$/, '')
}

export function buildHelpUrl({ projectCode, moduleCode, topicSlug, query, anchor } = {}, originOverride) {
  const origin = resolveHelpOrigin(originOverride)
  let path = '/'
  if (projectCode && String(projectCode).trim()) {
    path = `/help/${encodeURIComponent(String(projectCode).trim())}`
    if (moduleCode && String(moduleCode).trim()) {
      path += `/${encodeURIComponent(String(moduleCode).trim())}`
      if (topicSlug && String(topicSlug).trim()) {
        path += `/${encodeURIComponent(String(topicSlug).trim())}`
      }
    }
  }

  const params = new URLSearchParams()
  if (query && String(query).trim()) {
    const safeQuery = String(query)
      .trim()
      .split(/\s+/)
      .filter((word) => word && !FORBIDDEN_PATTERN.test(word) && !word.includes('@'))
      .join(' ')
      .trim()
    if (safeQuery) params.set('q', safeQuery)
  }

  const qs = params.toString()
  const safeAnchor = anchor ? String(anchor).trim().replace(/^#/, '').replace(/[^a-zA-Z0-9_-]/g, '') : ''
  return `${origin}${path}${qs ? `?${qs}` : ''}${safeAnchor ? `#${safeAnchor}` : ''}`
}
