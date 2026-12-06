import { joinUrl, normalizeBaseUrl, type PublicProductBaseUrls } from './urlResolver';
import type { NexaPricingThemeOverrides } from '../../features/publicProducts/pricingTheme';

export interface RawPublicProductConfig {
  APP_BASE_URL?: string;
  PUBLIC_API_BASE_URL?: string;
  ASSET_BASE_URL?: string;
  AUTH_BASE_URL?: string;
  HELP_BASE_URL?: string;
  /** Optional relative deployment base path when hosted on the same origin (e.g. "/application_manager/"). */
  APP_BASE_PATH?: string;
  /** Optional runtime environment name ("production" | "development" | "local"). */
  RUNTIME_ENV?: string;
  /** Optional comma-separated or array allowlist of exact parent origins allowed to send iframe host themes. */
  ALLOWED_EMBED_ORIGINS?: string | string[];
  /** Optional scoped CSS variable overrides from a trusted host configuration. */
  THEME?: NexaPricingThemeOverrides;
}

export interface ConfigResolutionContext {
  /** Runtime configuration injected via runtime-config.js or embed host options. */
  runtimeConfig?: Partial<RawPublicProductConfig>;
  /** Build-time Vite environment variables (browser-safe VITE_* only). */
  buildEnv?: Record<string, string | boolean | undefined>;
  /**
   * URL of the micro UI's own deployed document or bundle script (e.g. import.meta.url or iframe location),
   * NEVER the embedding host website's origin when embedded cross-origin.
   */
  deploymentUrl?: string;
  /** Optional explicit Vite BASE_URL (e.g. "/" or "/application_manager/"). */
  deploymentBasePath?: string;
  /** True in production builds / deployments; prohibits localhost fallbacks. */
  isProduction?: boolean;
}

export interface PublicProductConfigValidationError {
  key: keyof RawPublicProductConfig;
  message: string;
}

export interface PublicProductConfigResult {
  config: PublicProductBaseUrls | null;
  errors: PublicProductConfigValidationError[];
  configSource: 'runtime' | 'build' | 'mixed';
  allowedEmbedOrigins: string[];
  theme?: NexaPricingThemeOverrides;
}

declare global {
  interface Window {
    __NEXA_PRODUCT_CONFIG__?: Partial<RawPublicProductConfig>;
  }
}

const LOCALHOST_HOSTNAMES = new Set(['localhost', '127.0.0.1', '::1', '[::1]', '0.0.0.0']);
const SAFE_HTTP_PROTOCOLS = new Set(['http:', 'https:']);

function readString(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

function parseOrigin(urlString?: string): string | null {
  if (!urlString) return null;
  try {
    const parsed = new URL(urlString);
    if (!SAFE_HTTP_PROTOCOLS.has(parsed.protocol)) return null;
    return parsed.origin;
  } catch {
    return null;
  }
}

/**
 * Extracts the micro UI's deployment base path from a known deployment URL when
 * hosted at `/products/index.html` or `<subpath>/products/index.html` or `<subpath>/assets/...`.
 */
export function inferDeploymentBasePath(deploymentUrl?: string): string {
  if (!deploymentUrl) return '/';
  try {
    const parsed = new URL(deploymentUrl);
    const pathname = parsed.pathname.replace(/\/{2,}/g, '/');

    const productsIndex = pathname.indexOf('/products/');
    if (productsIndex >= 0) {
      const prefix = pathname.slice(0, productsIndex);
      return prefix ? `${prefix}/` : '/';
    }

    const assetsIndex = pathname.indexOf('/assets/');
    if (assetsIndex >= 0) {
      const prefix = pathname.slice(0, assetsIndex);
      return prefix ? `${prefix}/` : '/';
    }

    if (pathname === '/products' || pathname.endsWith('/products')) {
      const prefix = pathname.slice(0, -'/products'.length);
      return prefix ? `${prefix}/` : '/';
    }

    return '/';
  } catch {
    return '/';
  }
}

function isLocalhostUrl(value: string): boolean {
  try {
    const parsed = new URL(value);
    const host = parsed.hostname.toLowerCase();
    return LOCALHOST_HOSTNAMES.has(host) || host.endsWith('.localhost');
  } catch {
    return false;
  }
}

function resolveMaybeSameOriginUrl(
  rawValue: string,
  deploymentOrigin: string | null,
): string | null {
  const trimmed = rawValue.trim();
  if (!trimmed) return null;

  if (trimmed.startsWith('/')) {
    if (!deploymentOrigin) return null;
    return joinUrl(deploymentOrigin, trimmed);
  }

  try {
    const parsed = new URL(trimmed);
    if (!SAFE_HTTP_PROTOCOLS.has(parsed.protocol)) return null;
    return normalizeBaseUrl(trimmed);
  } catch {
    return null;
  }
}

function validateResolvedUrl(
  key: keyof RawPublicProductConfig,
  rawValue: string,
  resolvedValue: string | null,
  isProduction: boolean,
): PublicProductConfigValidationError | null {
  if (!rawValue && !resolvedValue) {
    return {
      key,
      message: `${key} is required. Configure it in runtime-config.js or VITE_${key}.`,
    };
  }

  if (!resolvedValue) {
    return {
      key,
      message: `${key} ("${rawValue}") must be a valid HTTP(S) URL or a same-origin path starting with "/".`,
    };
  }

  if (isProduction && isLocalhostUrl(resolvedValue)) {
    return {
      key,
      message: `${key} cannot point to localhost ("${resolvedValue}") in production.`,
    };
  }

  return null;
}

export function resolvePublicProductConfig(context: ConfigResolutionContext = {}): PublicProductConfigResult {
  const runtimeFromWindow =
    typeof window !== 'undefined'
      ? {
          ...(window.__NEXA_RUNTIME_CONFIG__
            ? {
                APP_BASE_URL: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).APP_BASE_URL,
                PUBLIC_API_BASE_URL: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).PUBLIC_API_BASE_URL,
                ASSET_BASE_URL: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).ASSET_BASE_URL,
                AUTH_BASE_URL: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).AUTH_BASE_URL,
                HELP_BASE_URL: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).HELP_BASE_URL,
                APP_BASE_PATH: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).APP_BASE_PATH,
                RUNTIME_ENV: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).RUNTIME_ENV,
                ALLOWED_EMBED_ORIGINS: (window.__NEXA_RUNTIME_CONFIG__ as Record<string, string | undefined>).ALLOWED_EMBED_ORIGINS,
              }
            : {}),
          ...(window.__NEXA_PRODUCT_CONFIG__ ?? {}),
        }
      : {};

  const runtime = { ...runtimeFromWindow, ...(context.runtimeConfig ?? {}) };
  const buildEnv = context.buildEnv ?? (import.meta.env as Record<string, string | boolean | undefined>);

  const deploymentUrl =
    context.deploymentUrl ??
    (typeof import.meta !== 'undefined' && typeof import.meta.url === 'string' && /^https?:/.test(import.meta.url)
      ? import.meta.url
      : typeof window !== 'undefined'
        ? window.location.href
        : undefined);

  const deploymentOrigin = parseOrigin(deploymentUrl);

  const runtimeEnvName = (readString(runtime.RUNTIME_ENV) || readString(buildEnv.VITE_RUNTIME_ENV)).toLowerCase();
  const isProduction =
    context.isProduction !== undefined
      ? context.isProduction
      : runtimeEnvName === 'production' || runtimeEnvName === 'prod'
        ? true
        : runtimeEnvName === 'development' || runtimeEnvName === 'dev' || runtimeEnvName === 'local'
          ? false
          : deploymentOrigin
            ? !isLocalhostUrl(deploymentOrigin)
            : buildEnv.PROD === true || String(buildEnv.MODE ?? '').toLowerCase() === 'production';

  const pick = (key: keyof RawPublicProductConfig): { value: string; fromRuntime: boolean } => {
    const runtimeVal = readString(runtime[key]);
    if (runtimeVal) return { value: runtimeVal, fromRuntime: true };
    const buildVal = readString(buildEnv[`VITE_${key}`]);
    if (buildVal) return { value: buildVal, fromRuntime: false };
    return { value: '', fromRuntime: false };
  };

  const rawApp = pick('APP_BASE_URL');
  const rawBasePath = pick('APP_BASE_PATH');
  const rawApi = pick('PUBLIC_API_BASE_URL');
  const rawAsset = pick('ASSET_BASE_URL');
  const rawAuth = pick('AUTH_BASE_URL');
  const rawHelp = pick('HELP_BASE_URL');

  const runtimeCount = [rawApp, rawApi, rawAsset, rawAuth, rawHelp].filter((entry) => entry.value && entry.fromRuntime).length;
  const buildCount = [rawApp, rawApi, rawAsset, rawAuth, rawHelp].filter((entry) => entry.value && !entry.fromRuntime).length;
  const configSource: 'runtime' | 'build' | 'mixed' =
    runtimeCount > 0 && buildCount === 0
      ? 'runtime'
      : buildCount > 0 && runtimeCount === 0
        ? 'build'
        : 'mixed';

  // For same-origin deployment, APP_BASE_URL defaults to the micro UI's deployment origin + configured base path
  let resolvedAppBaseUrl: string | null;
  if (rawApp.value) {
    resolvedAppBaseUrl = resolveMaybeSameOriginUrl(rawApp.value, deploymentOrigin);
  } else if (deploymentOrigin) {
    const configuredBasePath =
      rawBasePath.value ||
      (context.deploymentBasePath && context.deploymentBasePath !== './' ? context.deploymentBasePath : '') ||
      inferDeploymentBasePath(deploymentUrl);
    resolvedAppBaseUrl = normalizeBaseUrl(joinUrl(deploymentOrigin, configuredBasePath));
  } else {
    resolvedAppBaseUrl = null;
  }

  // Cross-origin services MUST be configured explicitly (or given an explicit same-origin path); never infer their hosts.
  const resolvedApiBaseUrl = resolveMaybeSameOriginUrl(rawApi.value, deploymentOrigin);
  const resolvedAssetBaseUrl = resolveMaybeSameOriginUrl(rawAsset.value, deploymentOrigin);
  const resolvedAuthBaseUrl = resolveMaybeSameOriginUrl(rawAuth.value, deploymentOrigin);
  const resolvedHelpBaseUrl = resolveMaybeSameOriginUrl(rawHelp.value, deploymentOrigin);

  const errors: PublicProductConfigValidationError[] = [];
  const checks: Array<[keyof RawPublicProductConfig, string, string | null]> = [
    ['APP_BASE_URL', rawApp.value || (resolvedAppBaseUrl ?? ''), resolvedAppBaseUrl],
    ['PUBLIC_API_BASE_URL', rawApi.value, resolvedApiBaseUrl],
    ['ASSET_BASE_URL', rawAsset.value, resolvedAssetBaseUrl],
    ['AUTH_BASE_URL', rawAuth.value, resolvedAuthBaseUrl],
    ['HELP_BASE_URL', rawHelp.value, resolvedHelpBaseUrl],
  ];

  for (const [key, rawValue, resolvedValue] of checks) {
    const err = validateResolvedUrl(key, rawValue, resolvedValue, isProduction);
    if (err) errors.push(err);
  }

  const rawAllowedOrigins =
    runtime.ALLOWED_EMBED_ORIGINS ??
    readString(buildEnv.VITE_ALLOWED_EMBED_ORIGINS);
  const allowedEmbedOrigins: string[] = (
    Array.isArray(rawAllowedOrigins)
      ? rawAllowedOrigins
      : typeof rawAllowedOrigins === 'string'
        ? rawAllowedOrigins.split(',')
        : []
  )
    .map((entry) => entry.trim())
    .filter((entry) => {
      if (!entry || entry === '*') return false;
      try {
        const parsed = new URL(entry);
        return SAFE_HTTP_PROTOCOLS.has(parsed.protocol);
      } catch {
        return false;
      }
    });

  const runtimeTheme =
    runtime.THEME && typeof runtime.THEME === 'object' ? runtime.THEME : undefined;

  if (errors.length > 0) {
    return { config: null, errors, configSource, allowedEmbedOrigins, theme: runtimeTheme };
  }

  return {
    config: {
      appBaseUrl: resolvedAppBaseUrl!,
      publicApiBaseUrl: resolvedApiBaseUrl!,
      assetBaseUrl: resolvedAssetBaseUrl!,
      authBaseUrl: resolvedAuthBaseUrl!,
      helpBaseUrl: resolvedHelpBaseUrl!,
    },
    errors: [],
    configSource,
    allowedEmbedOrigins,
    theme: runtimeTheme,
  };
}
