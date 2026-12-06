import {
  Avatar,
  Box,
  Button,
  Chip,
  IconButton,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  ToggleButton,
  ToggleButtonGroup,
  Tooltip,
  Typography,
} from '@mui/material';
import CheckCircleOutlined from '@mui/icons-material/CheckCircleOutlined';
import InfoOutlined from '@mui/icons-material/InfoOutlined';
import Remove from '@mui/icons-material/Remove';
import type { PublicProductUrlResolver, PublicProductViewMode } from '../../core/publicProducts/urlResolver';
import {
  computePackagePricing,
  formatMoney,
  getSupportedBillingCycles,
  type BillingCycle,
  type ComputedPackagePricing,
} from './pricingCalculations';
import type {
  PublicApplicationFeatureDto,
  PublicBundledApplicationDto,
  PublicCatalogProductDto,
  PublicPricingPackageDto,
} from './publicProductTypes';

function formatCatalogPrice(amount?: number | null, currency?: string | null): string {
  if (amount === undefined || amount === null) return 'Contact sales';
  if (amount === 0) return 'Free';
  return formatMoney(amount, currency || 'USD');
}

function formatSeatSummary(minUsers?: number | null, maxUsers?: number | null): string | null {
  if (maxUsers && maxUsers > 0) {
    if (minUsers && minUsers > 1 && minUsers < maxUsers) {
      return `${minUsers}–${maxUsers} seats`;
    }
    return maxUsers === 1 ? '1 user' : `Up to ${maxUsers} users`;
  }
  if (minUsers && minUsers > 1) {
    return `Min ${minUsers} users`;
  }
  return null;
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

interface MatrixFeatureRow {
  key: string;
  id?: string;
  code?: string;
  name: string;
  description?: string | null;
}

function buildMatrixFeatureRows(
  catalogFeatures: PublicApplicationFeatureDto[],
  packages: PublicPricingPackageDto[],
): MatrixFeatureRow[] {
  const rows: MatrixFeatureRow[] = [];
  const seenCodes = new Set<string>();
  const seenNames = new Set<string>();

  const register = (row: MatrixFeatureRow) => {
    const normCode = row.code?.trim().toLowerCase() ?? '';
    const normName = row.name.trim().toLowerCase();
    if (!normName && !normCode) return;
    if ((normCode && seenCodes.has(normCode)) || (normName && seenNames.has(normName))) return;
    if (normCode) seenCodes.add(normCode);
    if (normName) seenNames.add(normName);
    rows.push(row);
  };

  for (const feat of catalogFeatures) {
    const featName = (feat.featureName || feat.name || feat.featureCode || feat.code || feat.id || '').trim();
    const featCode = (feat.featureCode || feat.code || '').trim();
    if (!featName) continue;
    register({
      key: feat.id || featCode || featName,
      id: feat.id,
      code: featCode || undefined,
      name: featName,
      description: feat.description ?? null,
    });
  }

  for (const pkg of packages) {
    for (const ent of pkg.entitlements ?? []) {
      const name = (ent.featureName || ent.featureCode || '').trim();
      if (!name) continue;
      register({
        key: ent.featureId || ent.featureCode || name,
        id: ent.featureId,
        code: ent.featureCode?.trim() || undefined,
        name,
        description: ent.description || ent.notes || null,
      });
    }
    for (const label of extractPackageFeatureLabels(pkg)) {
      register({
        key: `csv-${label.toLowerCase()}`,
        name: label,
      });
    }
  }

  return rows;
}

export interface CatalogMatrixListViewProps {
  products: PublicCatalogProductDto[];
  resolver: PublicProductUrlResolver;
  viewMode: PublicProductViewMode;
  onOpenProduct: (productId: string) => void;
}

export function CatalogMatrixListView({
  products,
  resolver,
  viewMode,
  onOpenProduct,
}: CatalogMatrixListViewProps) {
  return (
    <TableContainer
      component={Paper}
      variant="outlined"
      data-testid="nexa-catalog-matrix-list"
      sx={{
        borderRadius: 'var(--nexa-pricing-radius)',
        borderColor: 'var(--nexa-pricing-border)',
        bgcolor: 'var(--nexa-pricing-surface)',
        boxShadow: 'var(--nexa-pricing-shadow)',
        overflowX: 'auto',
      }}
    >
      <Table size="medium" aria-label="Published applications matrix">
        <TableHead>
          <TableRow sx={{ bgcolor: 'var(--nexa-pricing-row-tint)' }}>
            <TableCell sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 220 }}>
              Application
            </TableCell>
            <TableCell sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 130 }}>
              Category
            </TableCell>
            <TableCell sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 96 }}>
              Version
            </TableCell>
            <TableCell sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 260 }}>
              Overview
            </TableCell>
            <TableCell sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 150 }}>
              Starting Price
            </TableCell>
            <TableCell
              align="right"
              sx={{ fontWeight: 800, color: 'var(--nexa-pricing-heading)', fontFamily: 'var(--nexa-pricing-heading-font)', minWidth: 260 }}
            >
              Actions
            </TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {products.map((product) => {
            const logoUrl = resolver.assetUrl(product.logo);
            const productUrl = resolver.productDetailUrl(product.id, { view: viewMode });

            return (
              <TableRow
                key={product.id}
                hover
                data-testid={`catalog-matrix-row-${product.code || product.id}`}
                sx={{
                  '&:last-child td, &:last-child th': { border: 0 },
                  '&:hover': { bgcolor: 'var(--nexa-pricing-row-tint)' },
                }}
              >
                <TableCell>
                  <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
                    {logoUrl && (
                      <Box
                        component="img"
                        src={logoUrl}
                        alt={`${product.name} logo`}
                        sx={{
                          width: 36,
                          height: 36,
                          borderRadius: 1.5,
                          objectFit: 'contain',
                          flexShrink: 0,
                        }}
                      />
                    )}
                    <Box>
                      <Typography
                        variant="subtitle2"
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
                      </Typography>
                    </Box>
                  </Stack>
                </TableCell>
                <TableCell>
                  {product.category ? (
                    <Chip
                      size="small"
                      label={product.category}
                      sx={{
                        bgcolor: 'var(--nexa-pricing-row-tint)',
                        color: 'var(--nexa-pricing-text)',
                        border: '1px solid var(--nexa-pricing-border)',
                      }}
                    />
                  ) : (
                    <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                      —
                    </Typography>
                  )}
                </TableCell>
                <TableCell>
                  <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', fontWeight: 600 }}>
                    {product.publicVersion ? `v${product.publicVersion}` : '—'}
                  </Typography>
                </TableCell>
                <TableCell>
                  <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', lineHeight: 1.5 }}>
                    {product.description || 'Published Nexa application.'}
                  </Typography>
                </TableCell>
                <TableCell>
                  {product.pricingPublished ? (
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
                  ) : (
                    <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                      Contact sales
                    </Typography>
                  )}
                </TableCell>
                <TableCell align="right">
                  <Stack direction="row" spacing={1} sx={{ justifyContent: 'flex-end', flexWrap: 'wrap' }}>
                    <Button
                      component="a"
                      href={productUrl}
                      size="small"
                      sx={{ color: 'var(--nexa-pricing-accent)', fontWeight: 700 }}
                      onClick={(event) => {
                        event.preventDefault();
                        onOpenProduct(product.id);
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
                        onOpenProduct(product.id);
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
                  </Stack>
                </TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
    </TableContainer>
  );
}

export interface PricingMatrixListSectionProps {
  packages: PublicPricingPackageDto[];
  catalogFeatures: PublicApplicationFeatureDto[];
  bundledApplications: PublicBundledApplicationDto[];
  billingCycle: BillingCycle;
  onBillingCycleChange: (cycle: BillingCycle) => void;
  highlightedPackageCode?: string | null;
  resolver: PublicProductUrlResolver;
  onSelectPackage: (pkg: PublicPricingPackageDto, computed: ComputedPackagePricing) => void;
}

export function PricingMatrixListSection({
  packages,
  catalogFeatures,
  bundledApplications,
  billingCycle,
  onBillingCycleChange,
  highlightedPackageCode,
  resolver,
  onSelectPackage,
}: PricingMatrixListSectionProps) {
  const supportedCycles = getSupportedBillingCycles(packages);
  const showCycleToggle = supportedCycles.includes('MONTHLY') && supportedCycles.includes('YEARLY');
  const effectiveCycle: BillingCycle = showCycleToggle
    ? billingCycle
    : supportedCycles[0] ?? 'MONTHLY';

  const maxSavingsPercent = packages.reduce<number>((max, pkg) => {
    const calc = computePackagePricing(pkg, 'YEARLY');
    return calc.computedSavingsPercent && calc.computedSavingsPercent > max
      ? calc.computedSavingsPercent
      : max;
  }, 0);

  const packageEntries = packages.map((pkg) => {
    const code = pkg.code || pkg.packageCode || pkg.id;
    const name = pkg.name || pkg.packageName || code;
    const computed = computePackagePricing(pkg, effectiveCycle);
    const seatSummary = formatSeatSummary(pkg.minimumUsers, pkg.maximumUsers);
    const isHighlighted = Boolean(
      pkg.isHighlighted ||
      (highlightedPackageCode && highlightedPackageCode.toLowerCase() === code.toLowerCase()),
    );
    const cardApps =
      pkg.includedApplications && pkg.includedApplications.length > 0
        ? pkg.includedApplications
        : bundledApplications;

    return { pkg, code, name, computed, seatSummary, isHighlighted, cardApps };
  });

  const featureRows = buildMatrixFeatureRows(catalogFeatures, packages);
  const hasSeatRow = packageEntries.some((entry) => Boolean(entry.seatSummary));
  const hasTrialRow = packageEntries.some(
    (entry) => entry.pkg.trialDays !== undefined && entry.pkg.trialDays !== null && entry.pkg.trialDays > 0,
  );
  const hasSetupFeeRow = packageEntries.some(
    (entry) => entry.pkg.setupFee !== undefined && entry.pkg.setupFee !== null && entry.pkg.setupFee > 0,
  );
  const hasAppsRow = packageEntries.some((entry) => entry.cardApps.length > 0);
  const hasTermsRow = packageEntries.some((entry) =>
    Boolean(entry.pkg.taxConfigReference || entry.pkg.renewalTerms || entry.pkg.cancellationTerms),
  );

  return (
    <Box id="pricing" sx={{ mt: 1 }}>
      {showCycleToggle && (
        <Box sx={{ display: 'flex', justifyContent: 'flex-start', mb: 3 }}>
          <ToggleButtonGroup
            exclusive
            value={effectiveCycle}
            onChange={(_event, next: BillingCycle | null) => {
              if (next) onBillingCycleChange(next);
            }}
            aria-label="Billing period"
            sx={{
              bgcolor: 'var(--nexa-pricing-surface)',
              p: 0.5,
              borderRadius: '999px',
              border: '1px solid var(--nexa-pricing-border)',
              boxShadow: '0 2px 10px rgba(13, 33, 68, 0.05)',
              '& .MuiToggleButton-root': {
                border: 'none',
                borderRadius: '999px !important',
                px: 2.5,
                py: 0.8,
                textTransform: 'none',
                fontWeight: 700,
                fontFamily: 'var(--nexa-pricing-font)',
                color: 'var(--nexa-pricing-muted)',
                '&.Mui-selected': {
                  bgcolor: 'var(--nexa-pricing-button-bg)',
                  color: 'var(--nexa-pricing-button-text, #ffffff)',
                  '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover)' },
                },
              },
            }}
          >
            <ToggleButton value="MONTHLY">Monthly</ToggleButton>
            <ToggleButton value="YEARLY">
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                <span>Yearly</span>
                {maxSavingsPercent > 0 && (
                  <Chip
                    size="small"
                    label={`SAVE UP TO ${maxSavingsPercent}%`}
                    sx={{
                      height: 20,
                      fontSize: '0.68rem',
                      fontWeight: 800,
                      letterSpacing: '0.03em',
                      bgcolor: effectiveCycle === 'YEARLY' ? 'rgba(255,255,255,0.2)' : 'var(--nexa-pricing-row-tint)',
                      color: effectiveCycle === 'YEARLY' ? 'var(--nexa-pricing-button-text, #ffffff)' : 'var(--nexa-pricing-accent)',
                    }}
                  />
                )}
              </Stack>
            </ToggleButton>
          </ToggleButtonGroup>
        </Box>
      )}

      <TableContainer
        component={Paper}
        variant="outlined"
        data-testid="nexa-pricing-matrix"
        sx={{
          borderRadius: 'var(--nexa-pricing-radius)',
          borderColor: 'var(--nexa-pricing-border)',
          bgcolor: 'var(--nexa-pricing-surface)',
          boxShadow: 'var(--nexa-pricing-shadow)',
          overflowX: 'auto',
        }}
      >
        <Table size="medium" aria-label="Package pricing and feature comparison matrix">
          <TableHead>
            <TableRow sx={{ bgcolor: 'var(--nexa-pricing-row-tint)' }}>
              <TableCell
                sx={{
                  fontWeight: 800,
                  color: 'var(--nexa-pricing-heading)',
                  fontFamily: 'var(--nexa-pricing-heading-font)',
                  minWidth: 230,
                  verticalAlign: 'bottom',
                }}
              >
                <Typography
                  variant="subtitle1"
                  sx={{
                    fontWeight: 800,
                    color: 'var(--nexa-pricing-heading)',
                    fontFamily: 'var(--nexa-pricing-heading-font)',
                  }}
                >
                  Plans &amp; Capabilities
                </Typography>
                <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                  Compare pricing, limits, and included features side by side
                </Typography>
              </TableCell>
              {packageEntries.map(({ pkg, code, name, computed, isHighlighted }) => (
                <TableCell
                  key={pkg.id}
                  align="center"
                  data-testid={`pricing-matrix-col-${code}`}
                  sx={{
                    minWidth: 210,
                    verticalAlign: 'top',
                    bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent',
                    borderTop: isHighlighted ? '3px solid var(--nexa-pricing-navy)' : '3px solid transparent',
                  }}
                >
                  <Stack spacing={0.75} sx={{ alignItems: 'center' }}>
                    {computed.bannerText ? (
                      <Chip
                        size="small"
                        label={computed.bannerText}
                        sx={{
                          height: 22,
                          fontSize: '0.68rem',
                          fontWeight: 800,
                          letterSpacing: '0.03em',
                          textTransform: 'uppercase',
                          bgcolor: 'var(--nexa-pricing-button-bg)',
                          color: 'var(--nexa-pricing-button-text, #ffffff)',
                        }}
                      />
                    ) : (
                      <Box sx={{ height: 22 }} />
                    )}
                    <Typography
                      variant="subtitle1"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                      }}
                    >
                      {name}
                    </Typography>
                    <Stack direction="row" spacing={0.75} sx={{ alignItems: 'center', justifyContent: 'center' }}>
                      <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                        {code}
                      </Typography>
                      {pkg.tier && (
                        <Chip
                          size="small"
                          label={pkg.tier}
                          variant="outlined"
                          sx={{
                            height: 20,
                            fontSize: '0.68rem',
                            fontWeight: 700,
                            borderColor: 'var(--nexa-pricing-border)',
                            color: 'var(--nexa-pricing-muted)',
                          }}
                        />
                      )}
                    </Stack>
                    {(pkg.shortDescription || pkg.description) && (
                      <Typography
                        variant="caption"
                        sx={{ color: 'var(--nexa-pricing-muted)', lineHeight: 1.4, maxWidth: 220 }}
                      >
                        {pkg.shortDescription || pkg.description}
                      </Typography>
                    )}
                  </Stack>
                </TableCell>
              ))}
            </TableRow>
          </TableHead>

          <TableBody>
            {/* Pricing & Action Row */}
            <TableRow sx={{ bgcolor: 'var(--nexa-pricing-row-tint)' }}>
              <TableCell
                sx={{
                  fontWeight: 700,
                  color: 'var(--nexa-pricing-heading)',
                  fontFamily: 'var(--nexa-pricing-heading-font)',
                  verticalAlign: 'middle',
                }}
              >
                Pricing &amp; Action
              </TableCell>
              {packageEntries.map(({ pkg, computed, isHighlighted }) => (
                <TableCell
                  key={pkg.id}
                  align="center"
                  sx={{
                    verticalAlign: 'middle',
                    bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent',
                    py: 2.25,
                  }}
                >
                  <Stack spacing={0.75} sx={{ alignItems: 'center' }}>
                    <Stack direction="row" spacing={0.75} sx={{ alignItems: 'baseline', justifyContent: 'center', flexWrap: 'wrap' }}>
                      {computed.crossedOutPriceLabel && (
                        <Typography
                          variant="caption"
                          sx={{
                            textDecoration: 'line-through',
                            color: 'var(--nexa-pricing-muted)',
                            fontWeight: 600,
                          }}
                        >
                          {computed.crossedOutPriceLabel}
                        </Typography>
                      )}
                      <Typography
                        variant="h5"
                        sx={{
                          fontWeight: 800,
                          color: 'var(--nexa-pricing-heading)',
                          fontFamily: 'var(--nexa-pricing-heading-font)',
                        }}
                      >
                        {computed.primaryPriceLabel}
                      </Typography>
                    </Stack>
                    <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)', fontWeight: 500 }}>
                      {computed.cadenceLabel}
                    </Typography>
                    {computed.yearlyTotalLabel && (
                      <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-text)', fontWeight: 600 }}>
                        {computed.yearlyTotalLabel}
                      </Typography>
                    )}
                    {effectiveCycle === 'YEARLY' && computed.computedSavingsPercent && (
                      <Chip
                        size="small"
                        label={`Save ${computed.computedSavingsPercent}%`}
                        sx={{
                          height: 20,
                          fontWeight: 700,
                          bgcolor: 'rgba(15, 122, 83, 0.12)',
                          color: 'var(--nexa-pricing-success)',
                        }}
                      />
                    )}
                    <Button
                      variant="contained"
                      size="small"
                      onClick={() => onSelectPackage(pkg, computed)}
                      sx={{
                        mt: 1,
                        minWidth: 165,
                        borderRadius: 'var(--nexa-pricing-button-radius, 10px)',
                        py: 0.9,
                        fontWeight: 700,
                        textTransform: 'none',
                        boxShadow: 'none',
                        bgcolor: 'var(--nexa-pricing-button-bg, var(--nexa-pricing-navy))',
                        color: 'var(--nexa-pricing-button-text, #ffffff)',
                        '&:hover': {
                          bgcolor: 'var(--nexa-pricing-button-hover, var(--nexa-pricing-navy-hover))',
                        },
                      }}
                    >
                      {computed.ctaLabel}
                    </Button>
                  </Stack>
                </TableCell>
              ))}
            </TableRow>

            {hasSeatRow && (
              <TableRow>
                <TableCell sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>Seat Allocation</TableCell>
                {packageEntries.map(({ pkg, seatSummary, isHighlighted }) => (
                  <TableCell
                    key={pkg.id}
                    align="center"
                    sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                  >
                    {seatSummary ? (
                      <Chip
                        size="small"
                        label={seatSummary}
                        variant="outlined"
                        sx={{
                          borderColor: 'var(--nexa-pricing-border)',
                          color: 'var(--nexa-pricing-text)',
                        }}
                      />
                    ) : (
                      <Remove sx={{ fontSize: 18, color: 'var(--nexa-pricing-muted)', opacity: 0.45 }} />
                    )}
                  </TableCell>
                ))}
              </TableRow>
            )}

            {hasTrialRow && (
              <TableRow>
                <TableCell sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>Free Trial</TableCell>
                {packageEntries.map(({ pkg, isHighlighted }) => (
                  <TableCell
                    key={pkg.id}
                    align="center"
                    sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                  >
                    {pkg.trialDays !== undefined && pkg.trialDays !== null && pkg.trialDays > 0 ? (
                      <Chip
                        size="small"
                        label={`${pkg.trialDays}-day free trial`}
                        sx={{
                          fontWeight: 700,
                          bgcolor: 'rgba(15, 122, 83, 0.1)',
                          color: 'var(--nexa-pricing-success)',
                        }}
                      />
                    ) : (
                      <Remove sx={{ fontSize: 18, color: 'var(--nexa-pricing-muted)', opacity: 0.45 }} />
                    )}
                  </TableCell>
                ))}
              </TableRow>
            )}

            {hasSetupFeeRow && (
              <TableRow>
                <TableCell sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>Setup Fee</TableCell>
                {packageEntries.map(({ pkg, computed, isHighlighted }) => (
                  <TableCell
                    key={pkg.id}
                    align="center"
                    sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                  >
                    {pkg.setupFee !== undefined && pkg.setupFee !== null && pkg.setupFee > 0 ? (
                      <Typography variant="body2" sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>
                        {formatMoney(pkg.setupFee, computed.currency)}
                      </Typography>
                    ) : (
                      <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                        None
                      </Typography>
                    )}
                  </TableCell>
                ))}
              </TableRow>
            )}

            {hasAppsRow && (
              <TableRow>
                <TableCell sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>
                  Included Applications
                </TableCell>
                {packageEntries.map(({ pkg, cardApps, isHighlighted }) => (
                  <TableCell
                    key={pkg.id}
                    align="center"
                    sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                  >
                    {cardApps.length > 0 ? (
                      <Stack direction="row" spacing={0.75} sx={{ justifyContent: 'center', flexWrap: 'wrap' }}>
                        {cardApps.map((appItem, index) => {
                          const iconSrc = resolver.assetUrl(appItem.logo || appItem.iconUrl);
                          const label = appItem.name || appItem.code || `App ${index + 1}`;
                          return (
                            <Tooltip key={appItem.id || appItem.code || String(index)} title={label} arrow>
                              <Avatar
                                src={iconSrc || undefined}
                                alt={label}
                                sx={{
                                  width: 28,
                                  height: 28,
                                  fontSize: '0.72rem',
                                  fontWeight: 700,
                                  bgcolor: 'var(--nexa-pricing-bg)',
                                  color: 'var(--nexa-pricing-navy)',
                                  border: '1px solid var(--nexa-pricing-border)',
                                }}
                              >
                                {label.slice(0, 2).toUpperCase()}
                              </Avatar>
                            </Tooltip>
                          );
                        })}
                      </Stack>
                    ) : (
                      <Remove sx={{ fontSize: 18, color: 'var(--nexa-pricing-muted)', opacity: 0.45 }} />
                    )}
                  </TableCell>
                ))}
              </TableRow>
            )}

            {/* Feature Rows */}
            {featureRows.map((feat) => (
              <TableRow
                key={feat.key}
                hover
                sx={{ '&:hover': { bgcolor: 'var(--nexa-pricing-row-tint)' } }}
              >
                <TableCell>
                  <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}>
                    <Typography variant="body2" sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>
                      {feat.name}
                    </Typography>
                    {feat.description && (
                      <Tooltip title={feat.description} arrow placement="top">
                        <IconButton
                          size="small"
                          aria-label={`Details for ${feat.name}`}
                          sx={{ p: 0.25, color: 'var(--nexa-pricing-muted)' }}
                        >
                          <InfoOutlined sx={{ fontSize: 15 }} />
                        </IconButton>
                      </Tooltip>
                    )}
                  </Stack>
                </TableCell>
                {packageEntries.map(({ pkg, isHighlighted }) => {
                  const entitlement = pkg.entitlements?.find(
                    (ent) =>
                      (feat.id && ent.featureId === feat.id) ||
                      (feat.code && ent.featureCode?.toLowerCase() === feat.code.toLowerCase()) ||
                      ent.featureName?.toLowerCase() === feat.name.toLowerCase(),
                  );
                  const csvIncludes = Boolean(
                    pkg.featuresCsv &&
                    extractPackageFeatureLabels(pkg).some(
                      (entry) =>
                        entry.toLowerCase() === feat.name.toLowerCase() ||
                        (feat.code && entry.toLowerCase() === feat.code.toLowerCase()),
                    ),
                  );
                  const isIncluded = entitlement
                    ? entitlement.included !== false && entitlement.isIncluded !== false
                    : csvIncludes;
                  const limit =
                    entitlement?.displayValue ??
                    (entitlement?.limitValue !== undefined && entitlement?.limitValue !== null
                      ? `${entitlement.limitValue}${entitlement.limitUnit ? ` ${entitlement.limitUnit}` : ''}`
                      : entitlement?.quota);

                  return (
                    <TableCell
                      key={pkg.id}
                      align="center"
                      sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                    >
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
            ))}

            {hasTermsRow && (
              <TableRow>
                <TableCell sx={{ fontWeight: 600, color: 'var(--nexa-pricing-text)' }}>Terms</TableCell>
                {packageEntries.map(({ pkg, isHighlighted }) => (
                  <TableCell
                    key={pkg.id}
                    align="center"
                    sx={{ bgcolor: isHighlighted ? 'var(--nexa-pricing-highlight-bg)' : 'transparent' }}
                  >
                    <Stack spacing={0.25}>
                      {pkg.taxConfigReference && (
                        <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                          Tax: {pkg.taxConfigReference}
                        </Typography>
                      )}
                      {pkg.renewalTerms && (
                        <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                          Renewal: {pkg.renewalTerms}
                        </Typography>
                      )}
                      {pkg.cancellationTerms && (
                        <Typography variant="caption" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                          Cancellation: {pkg.cancellationTerms}
                        </Typography>
                      )}
                      {!pkg.taxConfigReference && !pkg.renewalTerms && !pkg.cancellationTerms && (
                        <Remove sx={{ fontSize: 18, color: 'var(--nexa-pricing-muted)', opacity: 0.45, mx: 'auto' }} />
                      )}
                    </Stack>
                  </TableCell>
                ))}
              </TableRow>
            )}
          </TableBody>
        </Table>
      </TableContainer>
    </Box>
  );
}
