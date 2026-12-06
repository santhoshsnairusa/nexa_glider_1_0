export type EmbedColorScheme = 'dark' | 'light';

export interface NexawareInjectStylePayload {
  type: 'NEXAWARE_INJECT_STYLE';
  embed?: boolean | string;
  theme?: EmbedColorScheme | string;
  backgroundColor?: string;
  backgroundImage?: string;
  styleUrl?: string;
  fontStylesheetUrl?: string;
  colors?: Record<string, string | undefined>;
  fonts?: Record<string, string | undefined>;
  layout?: Record<string, string | undefined>;
  cssVariables?: Record<string, string | undefined>;
  cssText?: string;
}

export interface EmbedThemeState {
  /** True when explicitly embedded (embed=true query param, NEXAWARE_INJECT_STYLE in iframe, or persisted embed session). */
  embed: boolean;
  /** True when embed=true OR any website theme/style injection (query params or postMessage) is active. */
  hasInjectedTheme: boolean;
  theme?: EmbedColorScheme;
  styleUrl?: string;
  fontStylesheetUrl?: string;
  backgroundColor?: string;
  backgroundImage?: string;
  colors: Record<string, string>;
  fonts: Record<string, string>;
  layout: Record<string, string>;
  cssVariables: Record<string, string>;
  cssText?: string;
  parentOrigin?: string;
}

export const EMBED_THEME_STORAGE_KEY = 'nw_products_embed_theme_v1';
export const WEBSITE_THEME_LINK_ID = 'nw-website-theme-css';
export const WEBSITE_FONTS_LINK_ID = 'nw-website-fonts-css';
export const WEBSITE_DYNAMIC_STYLE_ID = 'nw-website-dynamic-style';

const SAFE_HTTP_PROTOCOLS = new Set(['http:', 'https:']);
const DEFAULT_ALLOWED_EMBED_HOSTS = new Set([
  'localhost',
  '127.0.0.1',
  'www.nexawaretech.com',
  'nexawaretech.com',
]);
const GOOGLE_FONTS_HOST = 'fonts.googleapis.com';

const CSS_VAR_NAME_PATTERN = /^--[a-zA-Z0-9_-]{1,80}$/;
const UNSAFE_CSS_VALUE_PATTERN = /(url\s*\(|expression\s*\(|javascript:|vbscript:|data:|@import|;|[{}<>\\]|<\/style)/i;
const UNSAFE_BG_IMAGE_PATTERN = /(expression\s*\(|javascript:|vbscript:|data:|@import|;|[{}<>\\]|<\/style)/i;
const CSS_URL_EXTRACT_PATTERN = /url\(\s*(['"]?)([^'")]+)\1\s*\)/gi;

const appliedRootVarKeys = new Set<string>();

export function createEmptyEmbedThemeState(): EmbedThemeState {
  return {
    embed: false,
    hasInjectedTheme: false,
    colors: {},
    fonts: {},
    layout: {},
    cssVariables: {},
  };
}

export function isInIframe(): boolean {
  if (typeof window === 'undefined') return false;
  try {
    return window.self !== window.top;
  } catch {
    return true;
  }
}

export function isAllowedEmbedOrigin(
  origin: string,
  extraAllowedOrigins: readonly string[] = [],
): boolean {
  if (!origin || typeof origin !== 'string') return false;

  let parsed: URL;
  try {
    parsed = new URL(origin.trim());
  } catch {
    return false;
  }

  if (!SAFE_HTTP_PROTOCOLS.has(parsed.protocol)) return false;

  const host = parsed.hostname.toLowerCase();
  if (DEFAULT_ALLOWED_EMBED_HOSTS.has(host)) {
    return true;
  }

  return extraAllowedOrigins.some((candidate) => {
    const trimmed = candidate.trim();
    if (!trimmed || trimmed === '*') return false;
    try {
      const allowedUrl = new URL(trimmed);
      return SAFE_HTTP_PROTOCOLS.has(allowedUrl.protocol) && allowedUrl.origin === parsed.origin;
    } catch {
      return false;
    }
  });
}

export function validateStylesheetUrl(
  rawUrl: unknown,
  extraAllowedOrigins: readonly string[] = [],
): string | undefined {
  if (typeof rawUrl !== 'string') return undefined;
  const trimmed = rawUrl.trim();
  if (!trimmed || trimmed.length > 1024 || /[\s<>'"\\]/.test(trimmed)) return undefined;

  let parsed: URL;
  try {
    parsed = new URL(trimmed);
  } catch {
    return undefined;
  }

  if (!SAFE_HTTP_PROTOCOLS.has(parsed.protocol)) return undefined;

  const host = parsed.hostname.toLowerCase();
  if (host === GOOGLE_FONTS_HOST || DEFAULT_ALLOWED_EMBED_HOSTS.has(host)) {
    return parsed.toString();
  }

  if (isAllowedEmbedOrigin(parsed.origin, extraAllowedOrigins)) {
    return parsed.toString();
  }

  return undefined;
}

export function sanitizeEmbedCssValue(candidate: unknown, maxLength = 240): string | undefined {
  if (typeof candidate !== 'string') return undefined;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > maxLength || UNSAFE_CSS_VALUE_PATTERN.test(trimmed)) {
    return undefined;
  }
  return trimmed;
}

export function sanitizeEmbedBackgroundImage(
  candidate: unknown,
  extraAllowedOrigins: readonly string[] = [],
): string | undefined {
  if (typeof candidate !== 'string') return undefined;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > 1500 || UNSAFE_BG_IMAGE_PATTERN.test(trimmed)) {
    return undefined;
  }

  // Allow CSS gradients/none, and validate any url(...) references against allowed origins
  const matches = trimmed.matchAll(CSS_URL_EXTRACT_PATTERN);
  for (const match of matches) {
    const rawTarget = (match[2] ?? '').trim();
    if (!rawTarget || !validateStylesheetUrl(rawTarget, extraAllowedOrigins)) {
      return undefined;
    }
  }

  return trimmed;
}

export function sanitizeEmbedCssText(candidate: unknown): string | undefined {
  if (typeof candidate !== 'string') return undefined;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > 65536) return undefined;

  const cleaned = trimmed
    .replace(/<\/?style\b[^>]*>/gi, '')
    .replace(/<\/?script\b[^>]*>/gi, '')
    .replace(/@import\b[^;]*;?/gi, '')
    .replace(/expression\s*\(/gi, '')
    .replace(/javascript:/gi, '')
    .replace(/vbscript:/gi, '')
    .trim();

  return cleaned || undefined;
}

function normalizeThemeScheme(raw: unknown): EmbedColorScheme | undefined {
  if (typeof raw !== 'string') return undefined;
  const lower = raw.trim().toLowerCase();
  if (lower === 'dark' || lower === 'light') return lower;
  return undefined;
}

function normalizeEmbedFlag(raw: unknown): boolean | undefined {
  if (typeof raw === 'boolean') return raw;
  if (typeof raw !== 'string') return undefined;
  const lower = raw.trim().toLowerCase();
  if (lower === 'true' || lower === '1') return true;
  if (lower === 'false' || lower === '0') return false;
  return undefined;
}

function sanitizeStringRecord(
  raw: unknown,
  allowCssVarNamesOnly = false,
  extraAllowedOrigins: readonly string[] = [],
): Record<string, string> {
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return {};
  const result: Record<string, string> = {};

  for (const [key, value] of Object.entries(raw as Record<string, unknown>)) {
    const trimmedKey = key.trim();
    if (!trimmedKey) continue;
    if (allowCssVarNamesOnly && !CSS_VAR_NAME_PATTERN.test(trimmedKey)) continue;

    const sanitized =
      sanitizeEmbedCssValue(value, 320) ??
      (trimmedKey.toLowerCase().includes('bg') || trimmedKey.toLowerCase().includes('background')
        ? sanitizeEmbedBackgroundImage(value, extraAllowedOrigins)
        : undefined);
    if (sanitized) {
      result[trimmedKey] = sanitized;
    }
  }

  return result;
}

export function loadPersistedEmbedThemeState(
  extraAllowedOrigins: readonly string[] = [],
): EmbedThemeState | null {
  if (typeof window === 'undefined') return null;
  try {
    const raw = window.sessionStorage.getItem(EMBED_THEME_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<EmbedThemeState>;
    if (!parsed || typeof parsed !== 'object') return null;

    const state: EmbedThemeState = {
      embed: parsed.embed === true,
      hasInjectedTheme: parsed.hasInjectedTheme === true || parsed.embed === true,
      theme: normalizeThemeScheme(parsed.theme),
      styleUrl: validateStylesheetUrl(parsed.styleUrl, extraAllowedOrigins),
      fontStylesheetUrl: validateStylesheetUrl(parsed.fontStylesheetUrl, extraAllowedOrigins),
      backgroundColor: sanitizeEmbedCssValue(parsed.backgroundColor),
      backgroundImage: sanitizeEmbedBackgroundImage(parsed.backgroundImage, extraAllowedOrigins),
      colors: sanitizeStringRecord(parsed.colors, false, extraAllowedOrigins),
      fonts: sanitizeStringRecord(parsed.fonts, false, extraAllowedOrigins),
      layout: sanitizeStringRecord(parsed.layout, false, extraAllowedOrigins),
      cssVariables: sanitizeStringRecord(parsed.cssVariables, true, extraAllowedOrigins),
      cssText: sanitizeEmbedCssText(parsed.cssText),
      parentOrigin:
        typeof parsed.parentOrigin === 'string' && isAllowedEmbedOrigin(parsed.parentOrigin, extraAllowedOrigins)
          ? parsed.parentOrigin
          : undefined,
    };

    return state;
  } catch {
    return null;
  }
}

export function persistEmbedThemeState(state: EmbedThemeState): void {
  if (typeof window === 'undefined') return;
  try {
    if (!state.embed && !state.hasInjectedTheme) {
      window.sessionStorage.removeItem(EMBED_THEME_STORAGE_KEY);
      return;
    }
    window.sessionStorage.setItem(EMBED_THEME_STORAGE_KEY, JSON.stringify(state));
  } catch {
    // Ignore storage quota or private browsing restrictions
  }
}

export function clearPersistedEmbedThemeState(): void {
  if (typeof window === 'undefined') return;
  try {
    window.sessionStorage.removeItem(EMBED_THEME_STORAGE_KEY);
  } catch {
    // Ignore storage errors
  }
}

export interface ParsedEmbedQueryResult {
  explicitEmbedFlag?: boolean;
  hasAnyThemeParam: boolean;
  patch: Partial<EmbedThemeState>;
}

export function parseEmbedThemeQueryParams(
  search: string,
  extraAllowedOrigins: readonly string[] = [],
): ParsedEmbedQueryResult {
  const params = new URLSearchParams(search);
  const explicitEmbedFlag = normalizeEmbedFlag(params.get('embed'));

  const theme = normalizeThemeScheme(params.get('theme'));
  const styleUrl = validateStylesheetUrl(params.get('style'), extraAllowedOrigins);
  const fontStylesheetUrl = validateStylesheetUrl(
    params.get('fontStylesheetUrl') ?? params.get('fontStyle'),
    extraAllowedOrigins,
  );

  const bg = sanitizeEmbedCssValue(params.get('bg'));
  const color = sanitizeEmbedCssValue(params.get('color'));
  const muted = sanitizeEmbedCssValue(params.get('muted'));
  const surface = sanitizeEmbedCssValue(params.get('surface'));
  const primary = sanitizeEmbedCssValue(params.get('primary'));
  const accent = sanitizeEmbedCssValue(params.get('accent'));

  const font = sanitizeEmbedCssValue(params.get('font'));
  const headingFont = sanitizeEmbedCssValue(params.get('headingFont'));
  const fontSize = sanitizeEmbedCssValue(params.get('fontSize'));

  const margin = sanitizeEmbedCssValue(params.get('margin'));
  const marginX = sanitizeEmbedCssValue(params.get('marginX'));
  const marginY = sanitizeEmbedCssValue(params.get('marginY'));
  const maxWidth = sanitizeEmbedCssValue(params.get('maxWidth'));

  const colors: Record<string, string> = {};
  if (bg) colors.background = bg;
  if (surface) colors.surface = surface;
  if (color) colors.color = color;
  if (muted) colors.muted = muted;
  if (primary) colors.primary = primary;
  if (accent) colors.accent = accent;

  const fonts: Record<string, string> = {};
  if (font) fonts.body = font;
  if (headingFont) fonts.headline = headingFont;
  if (fontSize) fonts.fontSize = fontSize;

  const layout: Record<string, string> = {};
  if (margin) layout.margin = margin;
  if (marginX) layout.marginX = marginX;
  if (marginY) layout.marginY = marginY;
  if (maxWidth) layout.maxWidth = maxWidth;

  const hasAnyThemeParam = Boolean(
    theme ||
      styleUrl ||
      fontStylesheetUrl ||
      bg ||
      Object.keys(colors).length > 0 ||
      Object.keys(fonts).length > 0 ||
      Object.keys(layout).length > 0,
  );

  const patch: Partial<EmbedThemeState> = {};
  if (explicitEmbedFlag !== undefined) patch.embed = explicitEmbedFlag;
  if (theme) patch.theme = theme;
  if (styleUrl) patch.styleUrl = styleUrl;
  if (fontStylesheetUrl) patch.fontStylesheetUrl = fontStylesheetUrl;
  if (bg) patch.backgroundColor = bg;
  if (Object.keys(colors).length > 0) patch.colors = colors;
  if (Object.keys(fonts).length > 0) patch.fonts = fonts;
  if (Object.keys(layout).length > 0) patch.layout = layout;

  return {
    explicitEmbedFlag,
    hasAnyThemeParam,
    patch,
  };
}

export function parseNexawareInjectStyleMessage(
  event: Pick<MessageEvent, 'origin' | 'data'>,
  extraAllowedOrigins: readonly string[] = [],
): Partial<EmbedThemeState> | null {
  if (!isAllowedEmbedOrigin(event.origin, extraAllowedOrigins)) {
    return null;
  }

  if (!event.data || typeof event.data !== 'object') {
    return null;
  }

  const payload = event.data as Partial<NexawareInjectStylePayload>;
  if (payload.type !== 'NEXAWARE_INJECT_STYLE') {
    return null;
  }

  let normalizedOrigin: string | undefined;
  try {
    normalizedOrigin = new URL(event.origin).origin;
  } catch {
    normalizedOrigin = undefined;
  }

  const embedFlag = normalizeEmbedFlag(payload.embed);
  const theme = normalizeThemeScheme(payload.theme);
  const backgroundColor = sanitizeEmbedCssValue(payload.backgroundColor);
  const backgroundImage = sanitizeEmbedBackgroundImage(payload.backgroundImage, extraAllowedOrigins);
  const styleUrl = validateStylesheetUrl(payload.styleUrl, extraAllowedOrigins);
  const fontStylesheetUrl = validateStylesheetUrl(payload.fontStylesheetUrl, extraAllowedOrigins);
  const colors = sanitizeStringRecord(payload.colors, false, extraAllowedOrigins);
  const fonts = sanitizeStringRecord(payload.fonts, false, extraAllowedOrigins);
  const layout = sanitizeStringRecord(payload.layout, false, extraAllowedOrigins);
  const cssVariables = sanitizeStringRecord(payload.cssVariables, true, extraAllowedOrigins);
  const cssText = sanitizeEmbedCssText(payload.cssText);

  return {
    embed: embedFlag,
    hasInjectedTheme: true,
    theme,
    backgroundColor,
    backgroundImage,
    styleUrl,
    fontStylesheetUrl,
    colors,
    fonts,
    layout,
    cssVariables,
    cssText,
    parentOrigin: normalizedOrigin,
  };
}

export function mergeEmbedThemeState(
  base: EmbedThemeState,
  patch: Partial<EmbedThemeState>,
): EmbedThemeState {
  const nextEmbed = patch.embed !== undefined ? patch.embed : base.embed;
  const mergedColors = { ...base.colors, ...(patch.colors ?? {}) };
  const mergedFonts = { ...base.fonts, ...(patch.fonts ?? {}) };
  const mergedLayout = { ...base.layout, ...(patch.layout ?? {}) };
  const mergedCssVariables = { ...base.cssVariables, ...(patch.cssVariables ?? {}) };

  const hasInjectedTheme = Boolean(
    nextEmbed ||
      base.hasInjectedTheme ||
      patch.hasInjectedTheme ||
      patch.theme ||
      patch.styleUrl ||
      patch.fontStylesheetUrl ||
      patch.backgroundColor ||
      patch.backgroundImage ||
      patch.cssText ||
      Object.keys(mergedColors).length > 0 ||
      Object.keys(mergedFonts).length > 0 ||
      Object.keys(mergedLayout).length > 0 ||
      Object.keys(mergedCssVariables).length > 0,
  );

  return {
    embed: nextEmbed,
    hasInjectedTheme,
    theme: patch.theme ?? base.theme,
    styleUrl: patch.styleUrl ?? base.styleUrl,
    fontStylesheetUrl: patch.fontStylesheetUrl ?? base.fontStylesheetUrl,
    backgroundColor: patch.backgroundColor ?? base.backgroundColor,
    backgroundImage: patch.backgroundImage ?? base.backgroundImage,
    colors: mergedColors,
    fonts: mergedFonts,
    layout: mergedLayout,
    cssVariables: mergedCssVariables,
    cssText: patch.cssText !== undefined ? patch.cssText : base.cssText,
    parentOrigin: patch.parentOrigin ?? base.parentOrigin,
  };
}

export function buildResolvedEmbedCssVariables(state: EmbedThemeState): Record<string, string> {
  const vars: Record<string, string> = {};

  const background =
    state.backgroundColor || state.colors.background || state.colors.bg;
  const surface =
    state.colors.surfaceContainer || state.colors.surface;
  const onSurface =
    state.colors.onSurface || state.colors.text || state.colors.color;
  const onSurfaceVariant =
    state.colors.onSurfaceVariant || state.colors.muted;
  const outlineVariant =
    state.colors.outlineVariant || state.colors.border;
  const primary = state.colors.primary;
  const tertiary = state.colors.tertiary || state.colors.accent;

  const bodyFont = state.fonts.body || state.fonts.font;
  const headlineFont =
    state.fonts.headline || state.fonts.heading || state.fonts.headingFont || bodyFont;
  const fontSize = state.fonts.fontSize || state.fonts.size;

  const marginX = state.layout.marginX || state.layout.margin;
  const marginY = state.layout.marginY || state.layout.margin;
  const contentMaxWidth = state.layout.contentMaxWidth || state.layout.maxWidth;

  if (background) vars['--color-background'] = background;
  if (surface) vars['--color-surface-container'] = surface;
  if (onSurface) vars['--color-on-surface'] = onSurface;
  if (onSurfaceVariant) vars['--color-on-surface-variant'] = onSurfaceVariant;
  if (outlineVariant) vars['--color-outline-variant'] = outlineVariant;
  if (primary) vars['--color-primary'] = primary;
  if (tertiary) vars['--color-tertiary'] = tertiary;

  if (bodyFont) vars['--nw-font-body'] = bodyFont;
  if (headlineFont) vars['--nw-font-headline'] = headlineFont;
  if (fontSize) vars['--nw-font-size'] = fontSize;

  if (marginX) vars['--nw-margin-x'] = marginX;
  if (marginY) vars['--nw-margin-y'] = marginY;
  if (contentMaxWidth) vars['--nw-content-max-width'] = contentMaxWidth;

  // Explicit cssVariables from NEXAWARE_INJECT_STYLE override derived fallbacks
  for (const [key, value] of Object.entries(state.cssVariables)) {
    if (CSS_VAR_NAME_PATTERN.test(key) && value) {
      vars[key] = value;
    }
  }

  return vars;
}

function syncHeadLink(id: string, href?: string): void {
  if (typeof document === 'undefined' || !document.head) return;
  const existing = document.getElementById(id) as HTMLLinkElement | null;

  if (!href) {
    existing?.remove();
    return;
  }

  if (existing && existing.tagName.toLowerCase() === 'link') {
    if (existing.getAttribute('href') !== href) {
      existing.setAttribute('href', href);
    }
    return;
  }

  existing?.remove();
  const link = document.createElement('link');
  link.id = id;
  link.rel = 'stylesheet';
  link.href = href;
  document.head.appendChild(link);
}

export function buildDynamicEmbedStyleCss(state: EmbedThemeState): string {
  const vars = buildResolvedEmbedCssVariables(state);
  const blocks: string[] = [];

  const varLines = Object.entries(vars).map(([k, v]) => `  ${k}: ${v};`);
  if (varLines.length > 0) {
    blocks.push(`:root {\n${varLines.join('\n')}\n}`);
  }

  const bodyRules: string[] = [
    'margin: 0;',
    'min-height: 0;',
    'height: auto;',
    'background-color: var(--color-background, transparent);',
    'color: var(--color-on-surface, inherit);',
    'font-family: var(--nw-font-body, inherit);',
    'font-size: var(--nw-font-size, inherit);',
  ];

  if (state.backgroundImage) {
    bodyRules.push(`background-image: ${state.backgroundImage};`);
  }

  blocks.push(
    [
      'html {',
      '  min-height: 0;',
      '  height: auto;',
      '  background-color: var(--color-background, transparent);',
      '}',
      'body {',
      ...bodyRules.map((line) => `  ${line}`),
      '}',
      'html[data-nw-embed="true"] #root,',
      'html[data-nw-embed="true"] #public-products-root,',
      'html[data-nw-embed="true"] .nexa-pricing-root,',
      'html[data-nw-embed="true"] .bg-white,',
      'html[data-nw-embed="true"] .bg-gray-50,',
      'html[data-nw-embed="true"] .bg-slate-50 {',
      '  background: transparent !important;',
      '  background-color: transparent !important;',
      '  min-height: 0 !important;',
      '}',
    ].join('\n'),
  );

  if (state.cssText) {
    blocks.push(state.cssText);
  }

  return blocks.join('\n\n');
}

export function applyEmbedThemeToDocument(
  state: EmbedThemeState,
  extraAllowedOrigins: readonly string[] = [],
): void {
  if (typeof document === 'undefined' || !document.documentElement) return;

  const root = document.documentElement;
  const active = state.embed || state.hasInjectedTheme;

  // Clear previously set inline variables before applying current set
  for (const key of appliedRootVarKeys) {
    root.style.removeProperty(key);
  }
  appliedRootVarKeys.clear();

  const validStyleUrl = validateStylesheetUrl(state.styleUrl, extraAllowedOrigins);
  const validFontUrl = validateStylesheetUrl(state.fontStylesheetUrl, extraAllowedOrigins);

  if (!active) {
    root.removeAttribute('data-nw-embed');
    root.classList.remove('nw-embedded');
    root.removeAttribute('data-theme');
    root.classList.remove('dark', 'light');
    syncHeadLink(WEBSITE_THEME_LINK_ID, undefined);
    syncHeadLink(WEBSITE_FONTS_LINK_ID, undefined);
    document.getElementById(WEBSITE_DYNAMIC_STYLE_ID)?.remove();
    return;
  }

  root.setAttribute('data-nw-embed', 'true');
  root.classList.add('nw-embedded');

  if (state.theme === 'dark' || state.theme === 'light') {
    root.classList.remove('dark', 'light');
    root.classList.add(state.theme);
    root.setAttribute('data-theme', state.theme);
  }

  syncHeadLink(WEBSITE_THEME_LINK_ID, validStyleUrl);
  syncHeadLink(WEBSITE_FONTS_LINK_ID, validFontUrl);

  const resolvedVars = buildResolvedEmbedCssVariables(state);
  for (const [key, value] of Object.entries(resolvedVars)) {
    root.style.setProperty(key, value);
    appliedRootVarKeys.add(key);
  }

  const dynamicCss = buildDynamicEmbedStyleCss(state);
  let styleEl = document.getElementById(WEBSITE_DYNAMIC_STYLE_ID) as HTMLStyleElement | null;
  if (!styleEl || styleEl.tagName.toLowerCase() !== 'style') {
    styleEl?.remove();
    styleEl = document.createElement('style');
    styleEl.id = WEBSITE_DYNAMIC_STYLE_ID;
    document.head?.appendChild(styleEl);
  } else if (document.head && document.head.lastElementChild !== styleEl) {
    // Keep dynamic website style last in <head> so it overrides default / Emotion base backgrounds
    document.head.appendChild(styleEl);
  }
  if (styleEl.textContent !== dynamicCss) {
    styleEl.textContent = dynamicCss;
  }
}

export function resetEmbedThemeDocumentArtifacts(): void {
  if (typeof document === 'undefined' || !document.documentElement) return;
  const root = document.documentElement;
  for (const key of appliedRootVarKeys) {
    root.style.removeProperty(key);
  }
  appliedRootVarKeys.clear();
  root.removeAttribute('data-nw-embed');
  root.classList.remove('nw-embedded', 'dark', 'light');
  root.removeAttribute('data-theme');
  document.getElementById(WEBSITE_THEME_LINK_ID)?.remove();
  document.getElementById(WEBSITE_FONTS_LINK_ID)?.remove();
  document.getElementById(WEBSITE_DYNAMIC_STYLE_ID)?.remove();
}

export function bootstrapEmbedTheme(
  extraAllowedOrigins: readonly string[] = [],
  search?: string,
): EmbedThemeState {
  const currentSearch =
    search ?? (typeof window !== 'undefined' ? window.location.search : '');

  const parsedQuery = parseEmbedThemeQueryParams(currentSearch, extraAllowedOrigins);

  if (parsedQuery.explicitEmbedFlag === false) {
    clearPersistedEmbedThemeState();
    const empty = createEmptyEmbedThemeState();
    applyEmbedThemeToDocument(empty, extraAllowedOrigins);
    return empty;
  }

  const persisted = loadPersistedEmbedThemeState(extraAllowedOrigins);
  let state = persisted ?? createEmptyEmbedThemeState();

  if (parsedQuery.explicitEmbedFlag === true || parsedQuery.hasAnyThemeParam) {
    state = mergeEmbedThemeState(state, {
      ...parsedQuery.patch,
      embed: parsedQuery.explicitEmbedFlag === true ? true : state.embed,
      hasInjectedTheme: true,
    });
    persistEmbedThemeState(state);
  }

  applyEmbedThemeToDocument(state, extraAllowedOrigins);
  return state;
}

export function requestParentEmbedStyles(): void {
  if (!isInIframe() || typeof window === 'undefined') return;
  try {
    window.parent?.postMessage({ type: 'NEXAWARE_REQUEST_STYLE' }, '*');
  } catch {
    // Ignore cross-origin postMessage restrictions
  }
}

export function postParentEmbedResize(
  height?: number,
  targetOrigin = '*',
): number | null {
  if (!isInIframe() || typeof window === 'undefined' || typeof document === 'undefined') {
    return null;
  }

  const measuredHeight =
    height ??
    Math.ceil(
      Math.max(
        document.documentElement?.scrollHeight ?? 0,
        document.body?.scrollHeight ?? 0,
      ),
    );

  if (!Number.isFinite(measuredHeight) || measuredHeight <= 0) {
    return null;
  }

  try {
    window.parent?.postMessage(
      { type: 'NEXAWARE_RESIZE', height: measuredHeight },
      targetOrigin,
    );
  } catch {
    // Ignore cross-origin postMessage restrictions
  }

  return measuredHeight;
}
