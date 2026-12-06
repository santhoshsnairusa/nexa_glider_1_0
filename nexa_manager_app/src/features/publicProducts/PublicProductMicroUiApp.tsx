import { useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardActions,
  CardContent,
  Chip,
  CircularProgress,
  Container,
  CssBaseline,
  Divider,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  ThemeProvider,
  ToggleButton,
  ToggleButtonGroup,
  Typography,
  createTheme,
} from '@mui/material';
import CheckCircleOutlined from '@mui/icons-material/CheckCircleOutlined';
import Remove from '@mui/icons-material/Remove';
import TableRows from '@mui/icons-material/TableRows';
import ViewModule from '@mui/icons-material/ViewModule';
import { HttpFetchError } from '../../core/http/createFetchHttpClient';
import {
  resolvePublicProductConfig,
  type ConfigResolutionContext,
  type PublicProductConfigValidationError,
} from '../../core/publicProducts/publicProductConfig';
import {
  buildViewModeLocationUrl,
  detectExplicitViewModeFromPathname,
  parseInitialViewMode,
  PublicProductUrlResolver,
  type PublicProductViewMode,
} from '../../core/publicProducts/urlResolver';
import {
  computePackagePricing,
  formatMoney,
  getSupportedBillingCycles,
  type BillingCycle,
  type ComputedPackagePricing,
} from './pricingCalculations';
import { PricingCardsSection } from './PricingCardsSection';
import { CatalogMatrixListView, PricingMatrixListSection } from './PricingMatrixListSection';
import {
  buildScopedPricingThemeVars,
  resolveSupportedAuthBrandKey,
  sanitizeThemeOverrides,
  validateHostThemeMessage,
  type NexaPricingThemeOverrides,
} from './pricingTheme';
import {
  HttpPublicProductApiService,
  type IPublicProductApiService,
} from './publicProductApiService';
import type {
  PublicApplicationDetailResponseDto,
  PublicApplicationFeatureDto,
  PublicCatalogProductDto,
  PublicPricingPackageDto,
  PublicPricingResponseDto,
} from './publicProductTypes';
import { PublicProductRequestDialog } from './PublicProductRequestDialog';
import { useEmbedTheme } from './useEmbedTheme';

export interface PublicProductMicroUiProps {
  configContext?: ConfigResolutionContext;
  apiServiceFactory?: (resolver: PublicProductUrlResolver) => IPublicProductApiService;
  initialProductId?: string | null;
  /** Optional explicit initial layout view ('cardview' or 'listview'); defaults to URL path detection. */
  initialViewMode?: PublicProductViewMode;
  theme?: NexaPricingThemeOverrides;
  /** True when mounted directly into a host page document so fonts/backgrounds inherit naturally. */
  inheritHostStyles?: boolean;
  /** Enables MUI CssBaseline inside the dynamic ThemeProvider for standalone /products/ pages. */
  enableCssBaseline?: boolean;
  /** Explicit request source override (defaults to EMBEDDED_IFRAME in iframes, HOST_EMBED when mounted, else PUBLIC_CATALOG). */
  source?: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED';
  /** Optional navigation hook (defaults to window.location.assign) for deterministic testing. */
  onNavigate?: (url: string) => void;
}

function readQueryParam(name: string): string | null {
  if (typeof window === 'undefined') return null;
  const params = new URLSearchParams(window.location.search);
  return params.get(name) || null;
}

function parseInitialBillingCycle(): BillingCycle {
  const raw = readQueryParam('billingCycle')?.trim().toUpperCase();
  return raw === 'YEARLY' || raw === 'ANNUAL' ? 'YEARLY' : 'MONTHLY';
}

function formatCatalogPrice(amount?: number | null, currency?: string | null): string {
  if (amount === undefined || amount === null) return 'Contact sales';
  if (amount === 0) return 'Free';
  return formatMoney(amount, currency || 'USD');
}

function extractPackageFeatureLabels(pkg: PublicPricingPackageDto): string[] {
  const fromEntitlements = (pkg.entitlements ?? [])
    .filter((ent) => ent.included !== false && ent.isIncluded !== false)
    .map((ent) => ent.featureName || ent.featureCode || '')
    .filter(Boolean);

  if (fromEntitlements.length > 0) return fromEntitlements;
  if (pkg.featuresCsv?.trim()) {
    return pkg.featuresCsv
      .split(/[,;\n]/)
      .map((item) => item.trim())
      .filter(Boolean);
  }
  return [];
}

function extractScreenshotPaths(screenshots: unknown): string[] {
  if (!Array.isArray(screenshots)) return [];
  return screenshots
    .map((item) => {
      if (typeof item === 'string') return item;
      if (item && typeof item === 'object' && 'url' in item && typeof (item as { url?: unknown }).url === 'string') {
        return (item as { url: string }).url;
      }
      return '';
    })
    .filter(Boolean);
}

function ConfigurationErrorView({ errors }: { errors: PublicProductConfigValidationError[] }) {
  return (
    <Container maxWidth="md" sx={{ py: 6 }}>
      <Alert severity="error" variant="outlined" sx={{ p: 3 }}>
        <Typography variant="h6" gutterBottom sx={{ fontWeight: 700 }}>
          Public Product Micro UI Configuration Error
        </Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
          One or more required environment base URLs are missing or invalid. Configure them in{' '}
          <code>runtime-config.js</code> (recommended for single-artifact multi-environment deployments) or
          build-time <code>VITE_*</code> variables.
        </Typography>
        <Box component="ul" sx={{ pl: 2.5, m: 0 }}>
          {errors.map((err) => (
            <Box component="li" key={err.key} sx={{ mb: 0.75 }}>
              <Typography variant="body2">
                <strong>{err.key}</strong>: {err.message}
              </Typography>
            </Box>
          ))}
        </Box>
      </Alert>
    </Container>
  );
}

export function PublicProductMicroUiApp({
  configContext,
  apiServiceFactory,
  initialProductId,
  initialViewMode,
  theme,
  inheritHostStyles,
  enableCssBaseline,
  source,
  onNavigate,
}: PublicProductMicroUiProps) {
  const resolved = useMemo(() => resolvePublicProductConfig(configContext), [configContext]);

  if (!resolved.config || resolved.errors.length > 0) {
    return <ConfigurationErrorView errors={resolved.errors} />;
  }

  const mergedTheme: NexaPricingThemeOverrides | undefined =
    resolved.theme || theme ? { ...(resolved.theme ?? {}), ...(theme ?? {}) } : undefined;

  return (
    <ConfiguredPublicProductMicroUi
      resolver={new PublicProductUrlResolver(resolved.config)}
      allowedEmbedOrigins={resolved.allowedEmbedOrigins}
      assetBaseUrl={resolved.config.assetBaseUrl}
      apiServiceFactory={apiServiceFactory}
      initialProductId={initialProductId}
      initialViewMode={initialViewMode}
      theme={mergedTheme}
      inheritHostStyles={inheritHostStyles}
      enableCssBaseline={enableCssBaseline}
      source={source}
      onNavigate={onNavigate}
    />
  );
}

interface ConfiguredProps {
  resolver: PublicProductUrlResolver;
  allowedEmbedOrigins: string[];
  assetBaseUrl: string;
  apiServiceFactory?: (resolver: PublicProductUrlResolver) => IPublicProductApiService;
  initialProductId?: string | null;
  initialViewMode?: PublicProductViewMode;
  theme?: NexaPricingThemeOverrides;
  inheritHostStyles?: boolean;
  enableCssBaseline?: boolean;
  source?: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED';
  onNavigate?: (url: string) => void;
}

interface ActiveRequestSelection {
  pkg: PublicPricingPackageDto;
  computed: ComputedPackagePricing;
  billingCycle: BillingCycle;
}

function detectEmbedSource(
  explicit?: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED',
  inheritHostStyles?: boolean,
): 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED' {
  if (explicit) return explicit;
  if (inheritHostStyles) return 'HOST_EMBED';
  if (typeof window !== 'undefined' && window.self !== window.top) return 'EMBEDDED_IFRAME';
  return 'PUBLIC_CATALOG';
}

function ConfiguredPublicProductMicroUi({
  resolver,
  allowedEmbedOrigins,
  assetBaseUrl,
  apiServiceFactory,
  initialProductId,
  initialViewMode,
  theme,
  inheritHostStyles,
  enableCssBaseline,
  source,
  onNavigate,
}: ConfiguredProps) {
  const apiService = useMemo(
    () => (apiServiceFactory ? apiServiceFactory(resolver) : new HttpPublicProductApiService(resolver)),
    [apiServiceFactory, resolver],
  );
  const [iframeHostTheme, setIframeHostTheme] = useState<NexaPricingThemeOverrides | null>(null);

  useEffect(() => {
    if (typeof window === 'undefined' || allowedEmbedOrigins.length === 0) return;
    const handleMessage = (event: MessageEvent) => {
      const validated = validateHostThemeMessage(event, allowedEmbedOrigins, assetBaseUrl);
      if (validated) {
        setIframeHostTheme(validated);
      }
    };
    window.addEventListener('message', handleMessage);
    return () => window.removeEventListener('message', handleMessage);
  }, [allowedEmbedOrigins, assetBaseUrl]);

  const [selectedProductId, setSelectedProductId] = useState<string | null>(
    initialProductId !== undefined ? initialProductId : readQueryParam('productId'),
  );
  const [viewMode, setViewMode] = useState<PublicProductViewMode>(() =>
    parseInitialViewMode(initialViewMode),
  );
  const [hasExplicitViewRoute, setHasExplicitViewRoute] = useState<boolean>(() =>
    Boolean(
      initialViewMode ||
      (typeof window !== 'undefined' && detectExplicitViewModeFromPathname(window.location.pathname)),
    ),
  );
  const [highlightedPackageCode, setHighlightedPackageCode] = useState<string | null>(
    readQueryParam('package'),
  );
  const [pendingAction, setPendingAction] = useState<string | null>(readQueryParam('action'));
  const [billingCycle, setBillingCycle] = useState<BillingCycle>(parseInitialBillingCycle);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const [products, setProducts] = useState<PublicCatalogProductDto[]>([]);
  const [categories, setCategories] = useState<string[]>([]);
  const [detail, setDetail] = useState<PublicApplicationDetailResponseDto | null>(null);
  const [pricing, setPricing] = useState<PublicPricingResponseDto | null>(null);
  const [activeRequest, setActiveRequest] = useState<ActiveRequestSelection | null>(null);
  const [unavailablePackageNotice, setUnavailablePackageNotice] = useState<string | null>(null);
  const [loadState, setLoadState] = useState<{
    status: 'loading' | 'ready' | 'error';
    key: string;
    error: string | null;
  }>({ status: 'loading', key: '', error: null });

  const resumedKeyRef = useRef<string | null>(null);

  const requestKey = selectedProductId
    ? `detail:${selectedProductId}`
    : `list:${search}:${category}`;
  const loading = loadState.status === 'loading' || loadState.key !== requestKey;
  const error = loadState.key === requestKey ? loadState.error : null;

  const embedTheme = useEmbedTheme({
    allowedEmbedOrigins,
    resizeTriggerKey: `${viewMode}:${selectedProductId ?? 'catalog'}:${loading ? 'loading' : 'ready'}:${products.length}:${pricing?.packages?.length ?? 0}`,
  });

  const effectiveTheme = useMemo(
    () => sanitizeThemeOverrides({ ...(theme ?? {}), ...(iframeHostTheme ?? {}) }, assetBaseUrl),
    [assetBaseUrl, iframeHostTheme, theme],
  );
  const themeVars = useMemo(
    () =>
      buildScopedPricingThemeVars(effectiveTheme, {
        inheritHostStyles,
        assetBaseUrl,
        embedThemeActive: embedTheme.isInjectedThemeActive,
        colorScheme: embedTheme.colorScheme,
      }),
    [assetBaseUrl, effectiveTheme, embedTheme.colorScheme, embedTheme.isInjectedThemeActive, inheritHostStyles],
  );
  const authBrandKey = useMemo(() => resolveSupportedAuthBrandKey(effectiveTheme), [effectiveTheme]);
  const resolvedSource = useMemo(
    () => detectEmbedSource(source ?? (embedTheme.isEmbedded ? 'EMBEDDED_IFRAME' : undefined), inheritHostStyles),
    [embedTheme.isEmbedded, inheritHostStyles, source],
  );

  const muiTheme = useMemo(
    () =>
      createTheme({
        palette: {
          mode: embedTheme.colorScheme,
          ...(embedTheme.isInjectedThemeActive
            ? {
                background: {
                  default: 'transparent',
                },
              }
            : {}),
        },
        typography: {
          fontFamily: 'var(--nw-font-body, var(--nexa-pricing-font, inherit))',
          h1: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
          h2: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
          h3: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
          h4: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
          h5: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
          h6: { fontFamily: 'var(--nw-font-headline, var(--nexa-pricing-heading-font, inherit))' },
        },
        components: {
          MuiCssBaseline: {
            styleOverrides: embedTheme.isInjectedThemeActive
              ? {
                  html: {
                    backgroundColor: 'var(--color-background, transparent)',
                    minHeight: 0,
                    height: 'auto',
                  },
                  body: {
                    backgroundColor: 'var(--color-background, transparent)',
                    color: 'var(--color-on-surface, inherit)',
                    fontFamily: 'var(--nw-font-body, inherit)',
                    fontSize: 'var(--nw-font-size, inherit)',
                    minHeight: 0,
                    height: 'auto',
                  },
                }
              : undefined,
          },
          MuiPaper: {
            styleOverrides: {
              root: {
                backgroundImage: 'none',
              },
            },
          },
          MuiTableCell: {
            styleOverrides: {
              root: {
                borderColor: 'var(--nexa-pricing-border)',
                color: 'var(--nexa-pricing-text)',
                fontFamily: 'var(--nexa-pricing-font)',
              },
            },
          },
          MuiDivider: {
            styleOverrides: {
              root: {
                borderColor: 'var(--nexa-pricing-border)',
              },
            },
          },
          MuiDialog: {
            styleOverrides: {
              paper: embedTheme.isInjectedThemeActive
                ? {
                    backgroundColor: 'var(--color-surface-container, var(--nexa-pricing-surface))',
                    color: 'var(--color-on-surface, var(--nexa-pricing-text))',
                    border: '1px solid var(--color-outline-variant, var(--nexa-pricing-border))',
                  }
                : undefined,
            },
          },
        },
      }),
    [embedTheme.colorScheme, embedTheme.isInjectedThemeActive],
  );

  useEffect(() => {
    if (typeof window === 'undefined') return;
    const handlePopState = () => {
      if (initialProductId === undefined) {
        setSelectedProductId(readQueryParam('productId'));
        setHighlightedPackageCode(readQueryParam('package'));
        setPendingAction(readQueryParam('action'));
        setBillingCycle(parseInitialBillingCycle());
        setUnavailablePackageNotice(null);
      }
      if (initialViewMode === undefined) {
        setViewMode(parseInitialViewMode());
        setHasExplicitViewRoute(Boolean(detectExplicitViewModeFromPathname(window.location.pathname)));
      }
    };
    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, [initialProductId, initialViewMode]);

  const handleViewModeChange = (nextView: PublicProductViewMode) => {
    if (nextView === viewMode && hasExplicitViewRoute) return;
    setViewMode(nextView);
    setHasExplicitViewRoute(true);

    if (typeof window !== 'undefined' && typeof window.history?.pushState === 'function') {
      try {
        const nextHref = buildViewModeLocationUrl(window.location.href, nextView);
        window.history.pushState(
          { productId: selectedProductId, packageCode: highlightedPackageCode, viewMode: nextView },
          '',
          nextHref,
        );
      } catch {
        // Ignore history restrictions in sandboxed iframes
      }
    }
  };

  const openProductDetails = (productId: string | null, packageCode?: string | null) => {
    setSelectedProductId(productId);
    setHighlightedPackageCode(packageCode ?? null);
    setPendingAction(null);
    setActiveRequest(null);
    setUnavailablePackageNotice(null);
    setBillingCycle('MONTHLY');

    if (typeof window !== 'undefined' && typeof window.history?.pushState === 'function') {
      try {
        const nextUrl = new URL(window.location.href);
        if (productId) {
          nextUrl.searchParams.set('productId', productId);
        } else {
          nextUrl.searchParams.delete('productId');
        }
        if (packageCode) {
          nextUrl.searchParams.set('package', packageCode);
        } else {
          nextUrl.searchParams.delete('package');
        }
        nextUrl.searchParams.delete('action');
        nextUrl.searchParams.delete('billingCycle');
        window.history.pushState({ productId, packageCode: packageCode ?? null }, '', nextUrl.toString());
      } catch {
        // Ignore history restrictions in sandboxed iframes
      }
    }
  };

  useEffect(() => {
    const controller = new AbortController();

    const run = async () => {
      try {
        if (selectedProductId) {
          const [detailData, pricingData] = await Promise.all([
            apiService.getProductDetail(selectedProductId, controller.signal),
            apiService.getProductPricing(selectedProductId, controller.signal),
          ]);
          if (controller.signal.aborted) return;
          setDetail(detailData);
          setPricing(pricingData);
        } else {
          const catalog = await apiService.listProducts(
            {
              search: search || undefined,
              category: category || undefined,
            },
            controller.signal,
          );
          if (controller.signal.aborted) return;
          setProducts(Array.isArray(catalog.products) ? catalog.products : []);
          setCategories(Array.isArray(catalog.categories) ? catalog.categories : []);
          setDetail(null);
          setPricing(null);
        }
        setLoadState({ status: 'ready', key: requestKey, error: null });
      } catch (err: unknown) {
        if (controller.signal.aborted) return;
        const message =
          err instanceof HttpFetchError && err.status === 404
            ? 'This product is not published or has not been approved for public display.'
            : err instanceof Error
              ? err.message
              : 'Failed to load public catalog.';
        setLoadState({
          status: 'error',
          key: requestKey,
          error: message,
        });
      }
    };

    void run();
    return () => {
      controller.abort();
    };
  }, [apiService, category, requestKey, search, selectedProductId]);

  const sortedPackages = useMemo(() => {
    const list = pricing?.packages ?? [];
    return [...list].sort((a, b) => (a.displayOrder ?? 0) - (b.displayOrder ?? 0));
  }, [pricing]);

  const supportedCycles = useMemo(
    () => getSupportedBillingCycles(sortedPackages),
    [sortedPackages],
  );
  const effectiveCycle: BillingCycle =
    supportedCycles.includes(billingCycle) ? billingCycle : supportedCycles[0] ?? 'MONTHLY';

  // Auto-open request dialog when deep-linked with ?productId=...&package=...&action=request
  useEffect(() => {
    if (
      loading ||
      !detail ||
      pendingAction !== 'request' ||
      !highlightedPackageCode
    ) {
      return;
    }

    const resumeKey = `${detail.application.id}:${highlightedPackageCode}:${effectiveCycle}`;
    if (resumedKeyRef.current === resumeKey) return;
    resumedKeyRef.current = resumeKey;

    const targetCode = highlightedPackageCode.trim().toLowerCase();
    const matched = sortedPackages.find(
      (pkg) =>
        pkg.id.toLowerCase() === targetCode ||
        (pkg.code && pkg.code.toLowerCase() === targetCode) ||
        (pkg.packageCode && pkg.packageCode.toLowerCase() === targetCode),
    );

    queueMicrotask(() => {
      if (!matched) {
        setUnavailablePackageNotice(
          `The requested package "${highlightedPackageCode}" is no longer available for public requests. Please select an available plan below.`,
        );
        return;
      }

      const computed = computePackagePricing(matched, effectiveCycle);
      setActiveRequest({ pkg: matched, computed, billingCycle: effectiveCycle });
    });
  }, [detail, effectiveCycle, highlightedPackageCode, loading, pendingAction, sortedPackages]);

  const handleSelectPackage = (pkg: PublicPricingPackageDto, computed: ComputedPackagePricing) => {
    if (!detail) return;
    setUnavailablePackageNotice(null);
    setActiveRequest({ pkg, computed, billingCycle: effectiveCycle });
  };

  const combinedFeatures: PublicApplicationFeatureDto[] = useMemo(() => {
    if (detail?.features && detail.features.length > 0) return detail.features;
    if (pricing?.features && pricing.features.length > 0) return pricing.features;
    return [];
  }, [detail, pricing]);

  const hasComparisonMatrix = useMemo(
    () =>
      sortedPackages.length > 1 &&
      combinedFeatures.length > 0 &&
      sortedPackages.some((pkg) => (pkg.entitlements && pkg.entitlements.length > 0) || Boolean(pkg.featuresCsv?.trim())),
    [combinedFeatures.length, sortedPackages],
  );

  const screenshots = useMemo(
    () =>
      extractScreenshotPaths(detail?.application.screenshots)
        .map((path) => resolver.assetUrl(path))
        .filter((url): url is string => Boolean(url)),
    [detail?.application.screenshots, resolver],
  );

  const viewToggleControl = (
    <ToggleButtonGroup
      exclusive
      size="small"
      value={viewMode}
      onChange={(_event, next: PublicProductViewMode | null) => {
        if (next) handleViewModeChange(next);
      }}
      aria-label="Product layout view"
      data-testid="public-products-view-toggle"
      sx={{
        bgcolor: 'var(--nexa-pricing-surface)',
        p: 0.4,
        borderRadius: '10px',
        border: '1px solid var(--nexa-pricing-border)',
        flexShrink: 0,
        '& .MuiToggleButton-root': {
          border: 'none',
          borderRadius: '8px !important',
          px: 1.75,
          py: 0.6,
          textTransform: 'none',
          fontWeight: 700,
          fontFamily: 'var(--nexa-pricing-font)',
          gap: 0.75,
          color: 'var(--nexa-pricing-muted)',
          '&.Mui-selected': {
            bgcolor: 'var(--nexa-pricing-button-bg)',
            color: 'var(--nexa-pricing-button-text, #ffffff)',
            '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover)' },
          },
        },
      }}
    >
      <ToggleButton value="cardview" aria-label="Card View">
        <ViewModule fontSize="small" />
        <span>Card View</span>
      </ToggleButton>
      <ToggleButton value="listview" aria-label="List View">
        <TableRows fontSize="small" />
        <span>List View</span>
      </ToggleButton>
    </ToggleButtonGroup>
  );

  const filterFieldSx = {
    '& .MuiOutlinedInput-root': {
      bgcolor: 'var(--nexa-pricing-input-bg)',
      color: 'var(--nexa-pricing-input-text)',
      fontFamily: 'var(--nexa-pricing-font)',
      borderRadius: 'var(--nexa-pricing-input-radius, 8px)',
      '& fieldset': {
        borderColor: 'var(--nexa-pricing-input-border)',
      },
      '&:hover fieldset': {
        borderColor: 'var(--nexa-pricing-accent)',
      },
      '&.Mui-focused fieldset': {
        borderColor: 'var(--nexa-pricing-navy)',
      },
    },
    '& .MuiInputLabel-root': {
      color: 'var(--nexa-pricing-muted)',
      fontFamily: 'var(--nexa-pricing-font)',
      '&.Mui-focused': {
        color: 'var(--nexa-pricing-navy)',
      },
    },
    '& .MuiSelect-icon': {
      color: 'var(--nexa-pricing-muted)',
    },
  };

  return (
    <ThemeProvider theme={muiTheme}>
      {enableCssBaseline && <CssBaseline />}
      <Box
        className="nexa-pricing-root"
        data-embed={embedTheme.isEmbedded ? 'true' : undefined}
        data-theme={embedTheme.state.theme}
        style={themeVars}
        sx={{
          minHeight: inheritHostStyles || embedTheme.isInjectedThemeActive ? 'auto' : '100vh',
          background: embedTheme.isInjectedThemeActive ? 'transparent' : 'var(--nexa-pricing-bg-css)',
          color: 'var(--nexa-pricing-text)',
          fontFamily: 'var(--nexa-pricing-font)',
          fontSize: 'var(--nexa-pricing-font-size)',
        }}
      >
        <Box
          data-testid="public-products-container"
          sx={{
            width: '100%',
            maxWidth: 'var(--nw-content-max-width, 1280px)',
            mx: 'auto',
            px: 'var(--nw-margin-x, 24px)',
            py: 'var(--nw-margin-y, 32px)',
            boxSizing: 'border-box',
          }}
        >
          {/* Top Brand Header (hidden when embed=true since parent website renders header & footer) */}
          {!selectedProductId && !embedTheme.isEmbedded && (
            <Stack
              data-testid="public-products-header"
              direction={{ xs: 'column', sm: 'row' }}
              spacing={2}
              sx={{ mb: 3.5, justifyContent: 'space-between', alignItems: { xs: 'flex-start', sm: 'flex-end' } }}
            >
              <Box>
                <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', mb: 0.5 }}>
                  {effectiveTheme.brandLogoUrl && (
                    <Box
                      component="img"
                      src={effectiveTheme.brandLogoUrl}
                      alt={effectiveTheme.brandName || 'Brand logo'}
                      sx={{ height: 28, width: 'auto', objectFit: 'contain' }}
                    />
                  )}
                  <Typography
                    variant="overline"
                    sx={{ fontWeight: 800, color: 'var(--nexa-pricing-accent)', letterSpacing: '0.08em' }}
                  >
                    {effectiveTheme.brandName || 'Nexa Product Catalog'}
                  </Typography>
                </Stack>
                <Typography
                  variant="h4"
                  sx={{
                    fontWeight: 800,
                    color: 'var(--nexa-pricing-heading)',
                    fontFamily: 'var(--nexa-pricing-heading-font)',
                    letterSpacing: '-0.02em',
                  }}
                >
                  Explore Applications &amp; Packages
                </Typography>
              </Box>

              {viewToggleControl}
            </Stack>
          )}

          {error && (
            <Alert severity="error" sx={{ mb: 3 }}>
              {error}
            </Alert>
          )}

          {selectedProductId ? (
            <Box>
              <Stack
                direction={{ xs: 'column', sm: 'row' }}
                spacing={1.5}
                sx={{ mb: 2, justifyContent: 'space-between', alignItems: { xs: 'flex-start', sm: 'center' } }}
              >
                <Button
                  variant="text"
                  sx={{ color: 'var(--nexa-pricing-accent)', fontWeight: 700, px: 0 }}
                  onClick={() => openProductDetails(null)}
                >
                  ← Back to All Products
                </Button>

                {viewToggleControl}
              </Stack>

            {loading ? (
              <Box sx={{ display: 'flex', justifyContent: 'center', py: 8 }}>
                <CircularProgress />
              </Box>
            ) : !detail ? (
              <Alert severity="warning">
                Unable to display this product. It may be unpublished or unavailable.
              </Alert>
            ) : (
              <Stack spacing={4.5}>
                {/* Large Product Heading & Concise Introduction */}
                <Box>
                  <Stack
                    direction={{ xs: 'column', md: 'row' }}
                    spacing={2.5}
                    sx={{ justifyContent: 'space-between', alignItems: { xs: 'flex-start', md: 'flex-end' } }}
                  >
                    <Stack direction="row" spacing={2} sx={{ alignItems: 'center', flex: 1 }}>
                      {(() => {
                        const logoUrl = resolver.assetUrl(detail.application.logo);
                        return logoUrl ? (
                          <Box
                            component="img"
                            src={logoUrl}
                            alt={`${detail.application.name} logo`}
                            sx={{
                              width: 56,
                              height: 56,
                              borderRadius: 2,
                              objectFit: 'contain',
                              bgcolor: 'var(--nexa-pricing-surface)',
                              p: 0.75,
                              border: '1px solid var(--nexa-pricing-border)',
                            }}
                          />
                        ) : null;
                      })()}
                      <Box>
                        <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap', alignItems: 'center', mb: 0.75 }}>
                          <Typography
                            variant="h3"
                            sx={{
                              fontWeight: 800,
                              color: 'var(--nexa-pricing-heading)',
                              fontFamily: 'var(--nexa-pricing-heading-font)',
                              letterSpacing: '-0.025em',
                              fontSize: { xs: '1.85rem', md: '2.5rem' },
                            }}
                          >
                            {detail.application.name}
                          </Typography>
                          {detail.application.category && (
                            <Chip
                              size="small"
                              label={detail.application.category}
                              sx={{
                                bgcolor: 'var(--nexa-pricing-row-tint)',
                                color: 'var(--nexa-pricing-text)',
                                border: '1px solid var(--nexa-pricing-border)',
                                fontWeight: 700,
                              }}
                            />
                          )}
                          {detail.application.currentVersion && (
                            <Chip
                              size="small"
                              label={`v${detail.application.currentVersion}`}
                              variant="outlined"
                              sx={{ borderColor: 'var(--nexa-pricing-border)', color: 'var(--nexa-pricing-muted)' }}
                            />
                          )}
                        </Stack>
                        <Typography
                          variant="body1"
                          sx={{ color: 'var(--nexa-pricing-muted)', maxWidth: 780, fontSize: '1.05rem', lineHeight: 1.6 }}
                        >
                          {detail.application.description || detail.application.overview || 'Select a Nexa plan tailored for your team.'}
                        </Typography>
                      </Box>
                    </Stack>
                  </Stack>
                </Box>

                {unavailablePackageNotice && (
                  <Alert severity="warning" onClose={() => setUnavailablePackageNotice(null)}>
                    {unavailablePackageNotice}
                  </Alert>
                )}

                {/* Published Packages — Card View or List (Matrix) View */}
                {sortedPackages.length > 0 ? (
                  viewMode === 'listview' ? (
                    <PricingMatrixListSection
                      packages={sortedPackages}
                      catalogFeatures={combinedFeatures}
                      bundledApplications={detail.bundledApplications ?? []}
                      billingCycle={effectiveCycle}
                      onBillingCycleChange={setBillingCycle}
                      highlightedPackageCode={highlightedPackageCode}
                      resolver={resolver}
                      onSelectPackage={handleSelectPackage}
                    />
                  ) : (
                    <PricingCardsSection
                      applicationId={detail.application.id}
                      packages={sortedPackages}
                      catalogFeatures={combinedFeatures}
                      bundledApplications={detail.bundledApplications ?? []}
                      billingCycle={effectiveCycle}
                      onBillingCycleChange={setBillingCycle}
                      highlightedPackageCode={highlightedPackageCode}
                      resolver={resolver}
                      onSelectPackage={handleSelectPackage}
                    />
                  )
                ) : (
                  <Alert severity="info">Published package pricing is not yet available for this product.</Alert>
                )}

                {/* Extended Overview / Release Highlights */}
                {(detail.application.overview && detail.application.overview !== detail.application.description) ||
                detail.application.releaseNotes ? (
                  <Paper
                    variant="outlined"
                    sx={{
                      p: { xs: 2.5, sm: 3.5 },
                      borderRadius: 'var(--nexa-pricing-radius)',
                      bgcolor: 'var(--nexa-pricing-surface)',
                      borderColor: 'var(--nexa-pricing-border)',
                    }}
                  >
                    {detail.application.overview && detail.application.overview !== detail.application.description && (
                      <Box>
                        <Typography
                          variant="subtitle1"
                          sx={{
                            fontWeight: 800,
                            color: 'var(--nexa-pricing-heading)',
                            fontFamily: 'var(--nexa-pricing-heading-font)',
                            mb: 0.75,
                          }}
                        >
                          Product Overview
                        </Typography>
                        <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', whiteSpace: 'pre-line' }}>
                          {detail.application.overview}
                        </Typography>
                      </Box>
                    )}
                    {detail.application.releaseNotes && (
                      <Box sx={{ mt: detail.application.overview ? 2.5 : 0 }}>
                        {detail.application.overview && <Divider sx={{ mb: 2.5 }} />}
                        <Typography
                          variant="subtitle1"
                          sx={{
                            fontWeight: 800,
                            color: 'var(--nexa-pricing-heading)',
                            fontFamily: 'var(--nexa-pricing-heading-font)',
                            mb: 0.75,
                          }}
                        >
                          Release Highlights
                        </Typography>
                        <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', whiteSpace: 'pre-line' }}>
                          {detail.application.releaseNotes}
                        </Typography>
                      </Box>
                    )}
                  </Paper>
                ) : null}

                {/* Package Feature Comparison Matrix (shown below cards in cardview; unified in listview) */}
                {viewMode === 'cardview' && hasComparisonMatrix && (
                  <Box>
                    <Typography
                      variant="h5"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                        mb: 2,
                      }}
                    >
                      Compare Plan Features
                    </Typography>
                    <TableContainer
                      component={Paper}
                      variant="outlined"
                      sx={{
                        borderRadius: 'var(--nexa-pricing-radius)',
                        borderColor: 'var(--nexa-pricing-border)',
                        bgcolor: 'var(--nexa-pricing-surface)',
                      }}
                    >
                      <Table size="small">
                        <TableHead>
                          <TableRow sx={{ bgcolor: 'var(--nexa-pricing-row-tint)' }}>
                            <TableCell
                              sx={{
                                fontWeight: 800,
                                color: 'var(--nexa-pricing-heading)',
                                fontFamily: 'var(--nexa-pricing-heading-font)',
                              }}
                            >
                              Feature
                            </TableCell>
                            {sortedPackages.map((pkg) => (
                              <TableCell
                                key={pkg.id}
                                align="center"
                                sx={{
                                  fontWeight: 800,
                                  color: 'var(--nexa-pricing-heading)',
                                  fontFamily: 'var(--nexa-pricing-heading-font)',
                                }}
                              >
                                {pkg.name || pkg.packageName || pkg.code || pkg.packageCode}
                              </TableCell>
                            ))}
                          </TableRow>
                        </TableHead>
                        <TableBody>
                          {combinedFeatures.map((feat) => {
                            const featId = feat.id || feat.featureCode || feat.code || feat.featureName || feat.name || '';
                            const featName = feat.featureName || feat.name || feat.featureCode || feat.code || featId;
                            const featCode = feat.featureCode || feat.code || '';

                            return (
                              <TableRow key={featId}>
                                <TableCell>
                                  <Typography variant="body2" sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>
                                    {featName}
                                  </Typography>
                                </TableCell>
                                {sortedPackages.map((pkg) => {
                                  const entitlement = pkg.entitlements?.find(
                                    (ent) =>
                                      (feat.id && ent.featureId === feat.id) ||
                                      (featCode && ent.featureCode?.toLowerCase() === featCode.toLowerCase()) ||
                                      (featName && ent.featureName?.toLowerCase() === featName.toLowerCase()),
                                  );
                                  const csvIncludes = Boolean(
                                    pkg.featuresCsv &&
                                    extractPackageFeatureLabels(pkg).some(
                                      (entry) =>
                                        entry.toLowerCase() === featName.toLowerCase() ||
                                        (featCode && entry.toLowerCase() === featCode.toLowerCase()),
                                    ),
                                  );
                                  const isIncluded = entitlement
                                    ? entitlement.included !== false && entitlement.isIncluded !== false
                                    : csvIncludes;
                                  const limit = entitlement?.displayValue ?? entitlement?.limitValue ?? entitlement?.quota;

                                  return (
                                    <TableCell key={pkg.id} align="center">
                                      {isIncluded ? (
                                        limit !== undefined && limit !== null && String(limit).trim() !== '' ? (
                                          <Chip
                                            size="small"
                                            label={String(limit)}
                                            variant="outlined"
                                            sx={{
                                              borderColor: 'var(--nexa-pricing-accent)',
                                              color: 'var(--nexa-pricing-accent)',
                                            }}
                                          />
                                        ) : (
                                          <CheckCircleOutlined sx={{ fontSize: 18, color: 'var(--nexa-pricing-navy)' }} />
                                        )
                                      ) : (
                                        <Remove sx={{ fontSize: 18, color: 'var(--nexa-pricing-muted)', opacity: 0.45 }} />
                                      )}
                                    </TableCell>
                                  );
                                })}
                              </TableRow>
                            );
                          })}
                        </TableBody>
                      </Table>
                    </TableContainer>
                  </Box>
                )}

                {/* Add-on Services */}
                {detail.services && detail.services.length > 0 && (
                  <Box>
                    <Typography
                      variant="h5"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                        mb: 2,
                      }}
                    >
                      Available Services &amp; Add-ons
                    </Typography>
                    <Box
                      sx={{
                        display: 'grid',
                        gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)' },
                        gap: 2,
                      }}
                    >
                      {detail.services.map((svc) => (
                        <Paper
                          key={svc.id || svc.serviceCode || svc.serviceName || svc.name}
                          variant="outlined"
                          sx={{
                            p: 2.5,
                            borderRadius: '14px',
                            borderColor: 'var(--nexa-pricing-border)',
                            bgcolor: 'var(--nexa-pricing-surface)',
                          }}
                        >
                          <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between', alignItems: 'center', mb: 0.5 }}>
                            <Typography variant="subtitle2" sx={{ fontWeight: 700, color: 'var(--nexa-pricing-text)' }}>
                              {svc.serviceName || svc.name}
                            </Typography>
                            <Typography variant="subtitle2" sx={{ fontWeight: 800, color: 'var(--nexa-pricing-accent)' }}>
                              {formatCatalogPrice(svc.basePrice, svc.currency)}
                              {svc.billingUnit ? ` / ${svc.billingUnit}` : ''}
                            </Typography>
                          </Stack>
                          {svc.description && (
                            <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                              {svc.description}
                            </Typography>
                          )}
                        </Paper>
                      ))}
                    </Box>
                  </Box>
                )}

                {/* Screenshots */}
                {screenshots.length > 0 && (
                  <Box>
                    <Typography
                      variant="h5"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                        mb: 2,
                      }}
                    >
                      Screenshots
                    </Typography>
                    <Box
                      sx={{
                        display: 'grid',
                        gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)' },
                        gap: 2,
                      }}
                    >
                      {screenshots.map((src, index) => (
                        <Box
                          key={src}
                          component="img"
                          src={src}
                          alt={`${detail.application.name} screenshot ${index + 1}`}
                          sx={{ width: '100%', borderRadius: 2, border: '1px solid var(--nexa-pricing-border)' }}
                        />
                      ))}
                    </Box>
                  </Box>
                )}

                {/* Public Product Request Dialog (anonymous New Customer + NexaAuth Existing Customer) */}
                {activeRequest && (
                  <PublicProductRequestDialog
                    open={Boolean(activeRequest)}
                    onClose={() => setActiveRequest(null)}
                    applicationId={detail.application.id}
                    applicationName={detail.application.name}
                    selectedPackage={activeRequest.pkg}
                    computedPricing={activeRequest.computed}
                    billingCycle={activeRequest.billingCycle}
                    source={resolvedSource}
                    authBrandKey={authBrandKey}
                    apiService={apiService}
                    resolver={resolver}
                    onNavigate={onNavigate}
                  />
                )}
              </Stack>
            )}
          </Box>
        ) : (
          <Stack spacing={3}>
            <Stack
              direction={{ xs: 'column', sm: 'row' }}
              spacing={2}
              sx={{ alignItems: { xs: 'stretch', sm: 'center' } }}
            >
              <TextField
                size="small"
                label="Search products"
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                sx={{ flex: 1, ...filterFieldSx }}
              />
              <TextField
                select
                size="small"
                label="Category"
                value={category}
                onChange={(event) => setCategory(event.target.value)}
                slotProps={{
                  select: {
                    MenuProps: {
                      slotProps: {
                        paper: {
                          sx: {
                            bgcolor: 'var(--nexa-pricing-surface)',
                            color: 'var(--nexa-pricing-text)',
                            border: '1px solid var(--nexa-pricing-border)',
                          },
                        },
                      },
                    },
                  },
                }}
                sx={{ minWidth: 200, ...filterFieldSx }}
              >
                <MenuItem value="">All categories</MenuItem>
                {categories.map((cat) => (
                  <MenuItem key={cat} value={cat}>
                    {cat}
                  </MenuItem>
                ))}
              </TextField>
              {embedTheme.isEmbedded && viewToggleControl}
            </Stack>

            {loading ? (
              <Box sx={{ display: 'flex', justifyContent: 'center', py: 8 }}>
                <CircularProgress />
              </Box>
            ) : products.length === 0 ? (
              <Alert severity="info">No published products matched your search criteria.</Alert>
            ) : viewMode === 'listview' ? (
              <CatalogMatrixListView
                products={products}
                resolver={resolver}
                viewMode={viewMode}
                onOpenProduct={(productId) => openProductDetails(productId)}
              />
            ) : (
              <Box
                data-testid="nexa-catalog-card-grid"
                sx={{
                  display: 'grid',
                  gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)', md: 'repeat(3, 1fr)' },
                  gap: 2.5,
                }}
              >
                {products.map((product) => {
                  const logoUrl = resolver.assetUrl(product.logo);
                  const productUrl = resolver.productDetailUrl(
                    product.id,
                    hasExplicitViewRoute ? { view: viewMode } : undefined,
                  );

                  return (
                    <Card
                      key={product.id}
                      variant="outlined"
                      sx={{
                        display: 'flex',
                        flexDirection: 'column',
                        bgcolor: 'var(--nexa-pricing-surface)',
                        color: 'var(--nexa-pricing-text)',
                        borderColor: 'var(--nexa-pricing-border)',
                        borderRadius: 'var(--nexa-pricing-radius)',
                        boxShadow: 'var(--nexa-pricing-shadow)',
                      }}
                    >
                      <CardContent sx={{ flex: 1, p: 3 }}>
                        <Stack direction="row" spacing={1.5} sx={{ mb: 1.5, alignItems: 'center' }}>
                          {logoUrl && (
                            <Box
                              component="img"
                              src={logoUrl}
                              alt={`${product.name} logo`}
                              sx={{ width: 42, height: 42, borderRadius: 1.5, objectFit: 'contain' }}
                            />
                          )}
                          <Box>
                            <Typography
                              variant="subtitle1"
                              sx={{
                                fontWeight: 800,
                                color: 'var(--nexa-pricing-heading)',
                                fontFamily: 'var(--nexa-pricing-heading-font)',
                              }}
                            >
                              {product.name}
                            </Typography>
                            <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                              {product.code}
                              {product.publicVersion ? ` · v${product.publicVersion}` : ''}
                            </Typography>
                          </Box>
                        </Stack>
                        <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', mb: 2, lineHeight: 1.5 }}>
                          {product.description || 'Published Nexa application.'}
                        </Typography>
                        <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap' }}>
                          {product.category && (
                            <Chip
                              size="small"
                              label={product.category}
                              sx={{
                                bgcolor: 'var(--nexa-pricing-row-tint)',
                                color: 'var(--nexa-pricing-text)',
                                border: '1px solid var(--nexa-pricing-border)',
                              }}
                            />
                          )}
                          {product.pricingPublished && (
                            <Chip
                              size="small"
                              variant="outlined"
                              label={`From ${formatCatalogPrice(product.startingPrice, product.currency)}`}
                              sx={{
                                borderColor: 'var(--nexa-pricing-accent)',
                                color: 'var(--nexa-pricing-accent)',
                                fontWeight: 700,
                              }}
                            />
                          )}
                        </Stack>
                      </CardContent>
                      <Divider sx={{ borderColor: 'var(--nexa-pricing-border)' }} />
                      <CardActions sx={{ justifyContent: 'space-between', px: 2.5, py: 1.75 }}>
                        <Button
                          component="a"
                          href={productUrl}
                          size="small"
                          sx={{ color: 'var(--nexa-pricing-accent)', fontWeight: 700 }}
                          onClick={(event) => {
                            event.preventDefault();
                            openProductDetails(product.id);
                          }}
                        >
                          View Plans &amp; Details
                        </Button>
                        <Button
                          component="a"
                          href={productUrl}
                          variant="contained"
                          size="small"
                          onClick={(event) => {
                            event.preventDefault();
                            openProductDetails(product.id);
                          }}
                          sx={{
                            bgcolor: 'var(--nexa-pricing-button-bg)',
                            color: 'var(--nexa-pricing-button-text, #ffffff)',
                            '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover)' },
                            fontWeight: 700,
                            borderRadius: 'var(--nexa-pricing-button-radius, 8px)',
                          }}
                        >
                          Explore Pricing
                        </Button>
                      </CardActions>
                    </Card>
                  );
                })}
              </Box>
            )}
          </Stack>
        )}
        </Box>
      </Box>
    </ThemeProvider>
  );
}
