import type { CSSProperties } from 'react';
import { resolveAssetUrl } from '../../core/publicProducts/urlResolver';

export type BackgroundMode = 'transparent' | 'color' | 'gradient' | 'image';
export type SupportedAuthBrand = 'nexa' | 'ocean' | 'slate' | 'emerald';

export interface NexaPricingThemeOverrides {
  // Fonts
  fontFamily?: string;
  headingFontFamily?: string;
  // Colors
  canvasBg?: string;
  cardBg?: string;
  navy?: string;
  navyHover?: string;
  textPrimary?: string;
  textMuted?: string;
  borderColor?: string;
  accent?: string;
  success?: string;
  // Inputs & Buttons
  inputBg?: string;
  inputBorder?: string;
  inputText?: string;
  buttonBg?: string;
  buttonText?: string;
  buttonHoverBg?: string;
  // Spacing, Borders, Radius, Shadows
  sectionPadding?: string;
  cardPadding?: string;
  gridGap?: string;
  borderWidth?: string;
  cardRadius?: string;
  buttonRadius?: string;
  inputRadius?: string;
  cardShadow?: string;
  // Backgrounds
  backgroundType?: BackgroundMode;
  backgroundGradient?: string;
  backgroundImageUrl?: string;
  // Branding
  brandName?: string;
  brandLogoUrl?: string;
  authBrandKey?: SupportedAuthBrand;
}

export interface ThemeBuildOptions {
  inheritHostStyles?: boolean;
  assetBaseUrl?: string;
  embedThemeActive?: boolean;
  colorScheme?: 'dark' | 'light';
}

export const DEFAULT_NEXA_PRICING_THEME = {
  fontFamily: 'inherit',
  headingFontFamily: 'inherit',
  canvasBg: '#eef4fc',
  cardBg: '#ffffff',
  navy: '#0d2144',
  navyHover: '#173569',
  textPrimary: '#0f2345',
  textMuted: '#536582',
  borderColor: '#d7e3f4',
  accent: '#1d5fd6',
  success: '#0f7a53',
  inputBg: '#ffffff',
  inputBorder: '#cbd5e1',
  inputText: '#0f2345',
  buttonBg: '#0d2144',
  buttonText: '#ffffff',
  buttonHoverBg: '#173569',
  sectionPadding: '32px',
  cardPadding: '24px',
  gridGap: '24px',
  borderWidth: '1px',
  cardRadius: '18px',
  buttonRadius: '10px',
  inputRadius: '8px',
  cardShadow: '0 12px 32px rgba(13, 33, 68, 0.06)',
  backgroundType: 'gradient' as BackgroundMode,
  backgroundGradient: 'linear-gradient(180deg, #eef4fc 0%, #f6f9fe 100%)',
  authBrandKey: 'nexa' as SupportedAuthBrand,
};

const ALLOWLISTED_THEME_KEYS = new Set<keyof NexaPricingThemeOverrides>([
  'fontFamily',
  'headingFontFamily',
  'canvasBg',
  'cardBg',
  'navy',
  'navyHover',
  'textPrimary',
  'textMuted',
  'borderColor',
  'accent',
  'success',
  'inputBg',
  'inputBorder',
  'inputText',
  'buttonBg',
  'buttonText',
  'buttonHoverBg',
  'sectionPadding',
  'cardPadding',
  'gridGap',
  'borderWidth',
  'cardRadius',
  'buttonRadius',
  'inputRadius',
  'cardShadow',
  'backgroundType',
  'backgroundGradient',
  'backgroundImageUrl',
  'brandName',
  'brandLogoUrl',
  'authBrandKey',
]);

const ALLOWLISTED_BACKGROUND_TYPES = new Set<BackgroundMode>(['transparent', 'color', 'gradient', 'image']);
const ALLOWLISTED_AUTH_BRANDS = new Set<SupportedAuthBrand>(['nexa', 'ocean', 'slate', 'emerald']);
const UNSAFE_CSS_VALUE = /(url\s*\(|expression\s*\(|javascript:|data:|@import|;|[{}<>\\])/i;
const SAFE_GRADIENT_PATTERN = /^(linear-gradient|radial-gradient)\([^;{}<>\\]+\)$/i;

function sanitizeCssValue(candidate: unknown, fallback: string, maxLength = 140): string {
  if (typeof candidate !== 'string') return fallback;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > maxLength || UNSAFE_CSS_VALUE.test(trimmed)) {
    return fallback;
  }
  return trimmed;
}

function sanitizeGradientValue(candidate: unknown, fallback: string): string {
  if (typeof candidate !== 'string') return fallback;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > 260 || UNSAFE_CSS_VALUE.test(trimmed) || !SAFE_GRADIENT_PATTERN.test(trimmed)) {
    return fallback;
  }
  return trimmed;
}

function sanitizeImageUrl(candidate: unknown, assetBaseUrl?: string): string | undefined {
  if (typeof candidate !== 'string') return undefined;
  const trimmed = candidate.trim();
  if (!trimmed || trimmed.length > 500 || /[;{}<>'"\\]/.test(trimmed)) return undefined;

  if (/^https:\/\//i.test(trimmed)) {
    try {
      const parsed = new URL(trimmed);
      return parsed.protocol === 'https:' ? parsed.toString() : undefined;
    } catch {
      return undefined;
    }
  }

  if (assetBaseUrl && !/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(trimmed)) {
    return resolveAssetUrl(assetBaseUrl, trimmed) ?? undefined;
  }

  return undefined;
}

function sanitizeBrandName(candidate: unknown): string | undefined {
  if (typeof candidate !== 'string') return undefined;
  const trimmed = candidate.trim().replace(/[<>]/g, '');
  if (!trimmed || trimmed.length > 80) return undefined;
  return trimmed;
}

export function sanitizeThemeOverrides(
  raw: unknown,
  assetBaseUrl?: string,
): NexaPricingThemeOverrides {
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) {
    return {};
  }

  const input = raw as Record<string, unknown>;
  const cleaned: NexaPricingThemeOverrides = {};

  for (const key of ALLOWLISTED_THEME_KEYS) {
    const val = input[key];
    if (val === undefined || val === null) continue;

    if (key === 'backgroundType') {
      if (typeof val === 'string' && ALLOWLISTED_BACKGROUND_TYPES.has(val as BackgroundMode)) {
        cleaned.backgroundType = val as BackgroundMode;
      }
      continue;
    }

    if (key === 'authBrandKey') {
      if (typeof val === 'string' && ALLOWLISTED_AUTH_BRANDS.has(val as SupportedAuthBrand)) {
        cleaned.authBrandKey = val as SupportedAuthBrand;
      }
      continue;
    }

    if (key === 'backgroundGradient') {
      const grad = sanitizeGradientValue(val, '');
      if (grad) cleaned.backgroundGradient = grad;
      continue;
    }

    if (key === 'backgroundImageUrl' || key === 'brandLogoUrl') {
      const url = sanitizeImageUrl(val, assetBaseUrl);
      if (url) cleaned[key] = url;
      continue;
    }

    if (key === 'brandName') {
      const brand = sanitizeBrandName(val);
      if (brand) cleaned.brandName = brand;
      continue;
    }

    const safe = sanitizeCssValue(val, '');
    if (safe) {
      cleaned[key] = safe;
    }
  }

  return cleaned;
}

export function resolveSupportedAuthBrandKey(overrides?: NexaPricingThemeOverrides): SupportedAuthBrand {
  if (overrides?.authBrandKey && ALLOWLISTED_AUTH_BRANDS.has(overrides.authBrandKey)) {
    return overrides.authBrandKey;
  }
  return DEFAULT_NEXA_PRICING_THEME.authBrandKey;
}

/**
 * Validates an incoming iframe postMessage theme payload against an exact origin allowlist.
 * Rejects wildcard/unlisted origins, unknown message types, arbitrary CSS/scripts, and any
 * attempt to override service URLs or security settings.
 */
export function validateHostThemeMessage(
  event: Pick<MessageEvent, 'origin' | 'data'>,
  allowedOrigins: readonly string[],
  assetBaseUrl?: string,
): NexaPricingThemeOverrides | null {
  if (!event.origin || allowedOrigins.length === 0) return null;

  let normalizedEventOrigin: string;
  try {
    normalizedEventOrigin = new URL(event.origin).origin;
  } catch {
    return null;
  }

  const originMatched = allowedOrigins.some((candidate) => {
    const trimmed = candidate.trim();
    if (!trimmed || trimmed === '*') return false;
    try {
      return new URL(trimmed).origin === normalizedEventOrigin;
    } catch {
      return false;
    }
  });

  if (!originMatched) return null;
  if (!event.data || typeof event.data !== 'object') return null;

  const payload = event.data as { type?: unknown; theme?: unknown };
  if (payload.type !== 'NEXA_HOST_THEME' || !payload.theme || typeof payload.theme !== 'object') {
    return null;
  }

  return sanitizeThemeOverrides(payload.theme, assetBaseUrl);
}

/**
 * Produces scoped CSS custom properties for the Nexa public pricing & request surfaces so
 * same-document hosts inherit naturally and iframe embeds apply allowlisted themes safely.
 */
export function buildScopedPricingThemeVars(
  overrides?: NexaPricingThemeOverrides,
  options: ThemeBuildOptions = {},
): CSSProperties {
  const safe = sanitizeThemeOverrides(overrides, options.assetBaseUrl);

  if (options.embedThemeActive) {
    const isDark = options.colorScheme === 'dark';
    const fallbackSurface = safe.cardBg ?? (isDark ? '#131c31' : DEFAULT_NEXA_PRICING_THEME.cardBg);
    const fallbackText = safe.textPrimary ?? (isDark ? '#f1f5f9' : DEFAULT_NEXA_PRICING_THEME.textPrimary);
    const fallbackMuted = safe.textMuted ?? (isDark ? '#94a3b8' : DEFAULT_NEXA_PRICING_THEME.textMuted);
    const fallbackBorder = safe.borderColor ?? (isDark ? 'rgba(148, 163, 184, 0.24)' : DEFAULT_NEXA_PRICING_THEME.borderColor);
    const fallbackPrimary = safe.navy ?? (isDark ? '#38bdf8' : DEFAULT_NEXA_PRICING_THEME.navy);
    const fallbackAccent = safe.accent ?? (isDark ? '#818cf8' : DEFAULT_NEXA_PRICING_THEME.accent);
    const fallbackSuccess = safe.success ?? (isDark ? '#34d399' : DEFAULT_NEXA_PRICING_THEME.success);
    const fallbackShadow = safe.cardShadow ?? (isDark ? '0 12px 32px rgba(0, 0, 0, 0.3)' : DEFAULT_NEXA_PRICING_THEME.cardShadow);

    return {
      ['--nexa-pricing-font' as string]: `var(--nw-font-body, ${safe.fontFamily ?? DEFAULT_NEXA_PRICING_THEME.fontFamily})`,
      ['--nexa-pricing-heading-font' as string]: `var(--nw-font-headline, var(--nw-font-body, ${safe.headingFontFamily ?? safe.fontFamily ?? DEFAULT_NEXA_PRICING_THEME.headingFontFamily}))`,
      ['--nexa-pricing-font-size' as string]: 'var(--nw-font-size, inherit)',
      ['--nexa-pricing-bg' as string]: 'var(--color-background, transparent)',
      ['--nexa-pricing-bg-css' as string]: 'transparent',
      ['--nexa-pricing-surface' as string]: `var(--color-surface-container, ${fallbackSurface})`,
      ['--nexa-pricing-heading' as string]: `var(--color-on-surface, ${fallbackText})`,
      ['--nexa-pricing-navy' as string]: `var(--color-primary, ${fallbackPrimary})`,
      ['--nexa-pricing-navy-hover' as string]: `var(--color-tertiary, var(--color-primary, ${fallbackAccent}))`,
      ['--nexa-pricing-text' as string]: `var(--color-on-surface, ${fallbackText})`,
      ['--nexa-pricing-muted' as string]: `var(--color-on-surface-variant, ${fallbackMuted})`,
      ['--nexa-pricing-border' as string]: `var(--color-outline-variant, ${fallbackBorder})`,
      ['--nexa-pricing-accent' as string]: `var(--color-tertiary, var(--color-primary, ${fallbackAccent}))`,
      ['--nexa-pricing-success' as string]: fallbackSuccess,
      ['--nexa-pricing-input-bg' as string]: `var(--color-surface-container, ${safe.inputBg ?? fallbackSurface})`,
      ['--nexa-pricing-input-border' as string]: `var(--color-outline-variant, ${safe.inputBorder ?? fallbackBorder})`,
      ['--nexa-pricing-input-text' as string]: `var(--color-on-surface, ${safe.inputText ?? fallbackText})`,
      ['--nexa-pricing-button-bg' as string]: `var(--color-primary, ${safe.buttonBg ?? fallbackPrimary})`,
      ['--nexa-pricing-button-text' as string]: safe.buttonText ?? (isDark ? '#0b1120' : DEFAULT_NEXA_PRICING_THEME.buttonText),
      ['--nexa-pricing-button-hover' as string]: `var(--color-tertiary, var(--color-primary, ${safe.buttonHoverBg ?? fallbackAccent}))`,
      ['--nexa-pricing-row-tint' as string]: isDark ? 'rgba(255, 255, 255, 0.04)' : 'rgba(13, 33, 68, 0.04)',
      ['--nexa-pricing-highlight-bg' as string]: isDark ? 'rgba(56, 189, 248, 0.08)' : 'rgba(13, 33, 68, 0.05)',
      ['--nexa-pricing-section-padding' as string]: safe.sectionPadding ?? DEFAULT_NEXA_PRICING_THEME.sectionPadding,
      ['--nexa-pricing-card-padding' as string]: safe.cardPadding ?? DEFAULT_NEXA_PRICING_THEME.cardPadding,
      ['--nexa-pricing-grid-gap' as string]: safe.gridGap ?? DEFAULT_NEXA_PRICING_THEME.gridGap,
      ['--nexa-pricing-border-width' as string]: safe.borderWidth ?? DEFAULT_NEXA_PRICING_THEME.borderWidth,
      ['--nexa-pricing-radius' as string]: safe.cardRadius ?? DEFAULT_NEXA_PRICING_THEME.cardRadius,
      ['--nexa-pricing-button-radius' as string]: safe.buttonRadius ?? DEFAULT_NEXA_PRICING_THEME.buttonRadius,
      ['--nexa-pricing-input-radius' as string]: safe.inputRadius ?? DEFAULT_NEXA_PRICING_THEME.inputRadius,
      ['--nexa-pricing-shadow' as string]: fallbackShadow,
    };
  }

  const canvasBg = safe.canvasBg ?? DEFAULT_NEXA_PRICING_THEME.canvasBg;
  const navy = safe.navy ?? DEFAULT_NEXA_PRICING_THEME.navy;
  const navyHover = safe.navyHover ?? DEFAULT_NEXA_PRICING_THEME.navyHover;
  const bgMode: BackgroundMode =
    safe.backgroundType ??
    (safe.backgroundImageUrl
      ? 'image'
      : safe.backgroundGradient
        ? 'gradient'
        : safe.canvasBg
          ? 'color'
          : options.inheritHostStyles
            ? 'transparent'
            : DEFAULT_NEXA_PRICING_THEME.backgroundType);

  let backgroundCss: string;
  switch (bgMode) {
    case 'transparent':
      backgroundCss = 'transparent';
      break;
    case 'color':
      backgroundCss = canvasBg;
      break;
    case 'image':
      backgroundCss = safe.backgroundImageUrl
        ? `url("${safe.backgroundImageUrl}") center / cover no-repeat, ${canvasBg}`
        : canvasBg;
      break;
    case 'gradient':
    default:
      backgroundCss = safe.backgroundGradient ?? `linear-gradient(180deg, ${canvasBg} 0%, #f6f9fe 100%)`;
      break;
  }

  return {
    ['--nexa-pricing-font' as string]: safe.fontFamily ?? DEFAULT_NEXA_PRICING_THEME.fontFamily,
    ['--nexa-pricing-heading-font' as string]: safe.headingFontFamily ?? safe.fontFamily ?? DEFAULT_NEXA_PRICING_THEME.headingFontFamily,
    ['--nexa-pricing-font-size' as string]: 'inherit',
    ['--nexa-pricing-bg' as string]: canvasBg,
    ['--nexa-pricing-bg-css' as string]: backgroundCss,
    ['--nexa-pricing-surface' as string]: safe.cardBg ?? DEFAULT_NEXA_PRICING_THEME.cardBg,
    ['--nexa-pricing-heading' as string]: navy,
    ['--nexa-pricing-navy' as string]: navy,
    ['--nexa-pricing-navy-hover' as string]: navyHover,
    ['--nexa-pricing-text' as string]: safe.textPrimary ?? DEFAULT_NEXA_PRICING_THEME.textPrimary,
    ['--nexa-pricing-muted' as string]: safe.textMuted ?? DEFAULT_NEXA_PRICING_THEME.textMuted,
    ['--nexa-pricing-border' as string]: safe.borderColor ?? DEFAULT_NEXA_PRICING_THEME.borderColor,
    ['--nexa-pricing-accent' as string]: safe.accent ?? DEFAULT_NEXA_PRICING_THEME.accent,
    ['--nexa-pricing-success' as string]: safe.success ?? DEFAULT_NEXA_PRICING_THEME.success,
    ['--nexa-pricing-input-bg' as string]: safe.inputBg ?? DEFAULT_NEXA_PRICING_THEME.inputBg,
    ['--nexa-pricing-input-border' as string]: safe.inputBorder ?? safe.borderColor ?? DEFAULT_NEXA_PRICING_THEME.inputBorder,
    ['--nexa-pricing-input-text' as string]: safe.inputText ?? safe.textPrimary ?? DEFAULT_NEXA_PRICING_THEME.inputText,
    ['--nexa-pricing-button-bg' as string]: safe.buttonBg ?? navy,
    ['--nexa-pricing-button-text' as string]: safe.buttonText ?? DEFAULT_NEXA_PRICING_THEME.buttonText,
    ['--nexa-pricing-button-hover' as string]: safe.buttonHoverBg ?? navyHover,
    ['--nexa-pricing-row-tint' as string]: 'rgba(13, 33, 68, 0.04)',
    ['--nexa-pricing-highlight-bg' as string]: 'rgba(13, 33, 68, 0.05)',
    ['--nexa-pricing-section-padding' as string]: safe.sectionPadding ?? DEFAULT_NEXA_PRICING_THEME.sectionPadding,
    ['--nexa-pricing-card-padding' as string]: safe.cardPadding ?? DEFAULT_NEXA_PRICING_THEME.cardPadding,
    ['--nexa-pricing-grid-gap' as string]: safe.gridGap ?? DEFAULT_NEXA_PRICING_THEME.gridGap,
    ['--nexa-pricing-border-width' as string]: safe.borderWidth ?? DEFAULT_NEXA_PRICING_THEME.borderWidth,
    ['--nexa-pricing-radius' as string]: safe.cardRadius ?? DEFAULT_NEXA_PRICING_THEME.cardRadius,
    ['--nexa-pricing-button-radius' as string]: safe.buttonRadius ?? DEFAULT_NEXA_PRICING_THEME.buttonRadius,
    ['--nexa-pricing-input-radius' as string]: safe.inputRadius ?? DEFAULT_NEXA_PRICING_THEME.inputRadius,
    ['--nexa-pricing-shadow' as string]: safe.cardShadow ?? DEFAULT_NEXA_PRICING_THEME.cardShadow,
  };
}
