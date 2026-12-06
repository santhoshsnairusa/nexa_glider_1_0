import {
  Avatar,
  Box,
  Button,
  Chip,
  Divider,
  IconButton,
  Stack,
  ToggleButton,
  ToggleButtonGroup,
  Tooltip,
  Typography,
} from '@mui/material';
import CheckCircleOutlined from '@mui/icons-material/CheckCircleOutlined';
import InfoOutlined from '@mui/icons-material/InfoOutlined';
import type { PublicProductUrlResolver } from '../../core/publicProducts/urlResolver';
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
  PublicPricingPackageDto,
} from './publicProductTypes';

export interface PricingCardsSectionProps {
  applicationId: string;
  packages: PublicPricingPackageDto[];
  catalogFeatures: PublicApplicationFeatureDto[];
  bundledApplications: PublicBundledApplicationDto[];
  billingCycle: BillingCycle;
  onBillingCycleChange: (cycle: BillingCycle) => void;
  highlightedPackageCode?: string | null;
  resolver: PublicProductUrlResolver;
  onSelectPackage: (pkg: PublicPricingPackageDto, computed: ComputedPackagePricing) => void;
}

interface ResolvedFeatureItem {
  key: string;
  label: string;
  description?: string | null;
}

function resolvePackageFeatureItems(
  pkg: PublicPricingPackageDto,
  catalogFeatures: PublicApplicationFeatureDto[],
): ResolvedFeatureItem[] {
  const byCode = new Map<string, PublicApplicationFeatureDto>();
  const byName = new Map<string, PublicApplicationFeatureDto>();
  for (const f of catalogFeatures) {
    const code = (f.featureCode || f.code || '').trim().toLowerCase();
    const name = (f.featureName || f.name || '').trim().toLowerCase();
    if (code) byCode.set(code, f);
    if (name) byName.set(name, f);
  }

  const fromEntitlements = (pkg.entitlements ?? [])
    .filter((ent) => ent.included !== false && ent.isIncluded !== false)
    .map((ent, idx) => {
      const baseName = ent.featureName || ent.featureCode || `Feature ${idx + 1}`;
      const limit = ent.displayValue || (ent.limitValue !== undefined && ent.limitValue !== null
        ? `${ent.limitValue}${ent.limitUnit ? ` ${ent.limitUnit}` : ''}`
        : ent.quota !== undefined && ent.quota !== null
          ? String(ent.quota)
          : '');
      const catalogMatch =
        (ent.featureCode && byCode.get(ent.featureCode.trim().toLowerCase())) ||
        byName.get(baseName.trim().toLowerCase());

      return {
        key: ent.featureId || ent.featureCode || `${pkg.id}-ent-${idx}`,
        label: limit ? `${baseName} (${limit})` : baseName,
        description: ent.description || ent.notes || catalogMatch?.description || null,
      };
    });

  if (fromEntitlements.length > 0) {
    return fromEntitlements;
  }

  if (pkg.featuresCsv?.trim()) {
    return pkg.featuresCsv
      .split(/[,;\n]/)
      .map((entry) => entry.trim())
      .filter(Boolean)
      .map((entry, idx) => {
        const lower = entry.toLowerCase();
        const catalogMatch = byName.get(lower) || byCode.get(lower);
        return {
          key: `${pkg.id}-csv-${idx}`,
          label: entry,
          description: catalogMatch?.description || null,
        };
      });
  }

  return [];
}

function formatSeatSummary(minUsers?: number | null, maxUsers?: number | null): string | null {
  if (maxUsers && maxUsers > 0) {
    if (minUsers && minUsers > 1 && minUsers < maxUsers) {
      return `${minUsers}–${maxUsers} seats included`;
    }
    return maxUsers === 1 ? '1 user included' : `Up to ${maxUsers} users`;
  }
  if (minUsers && minUsers > 1) {
    return `Minimum ${minUsers} users`;
  }
  return null;
}

export function PricingCardsSection({
  packages,
  catalogFeatures,
  bundledApplications,
  billingCycle,
  onBillingCycleChange,
  highlightedPackageCode,
  resolver,
  onSelectPackage,
}: PricingCardsSectionProps) {
  const supportedCycles = getSupportedBillingCycles(packages);
  const showCycleToggle = supportedCycles.includes('MONTHLY') && supportedCycles.includes('YEARLY');
  const effectiveCycle: BillingCycle = showCycleToggle
    ? billingCycle
    : supportedCycles[0] ?? 'MONTHLY';

  // Compute maximum real savings across packages for optional toggle badge (never fabricated)
  const maxSavingsPercent = packages.reduce<number>((max, pkg) => {
    const calc = computePackagePricing(pkg, 'YEARLY');
    return calc.computedSavingsPercent && calc.computedSavingsPercent > max
      ? calc.computedSavingsPercent
      : max;
  }, 0);

  const desktopColumns = Math.max(1, Math.min(4, packages.length));

  return (
    <Box id="pricing" sx={{ mt: 1 }}>
      {showCycleToggle && (
        <Box sx={{ display: 'flex', justifyContent: 'flex-start', mb: 3.5 }}>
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

      <Box
        data-testid="nexa-pricing-grid"
        sx={{
          display: 'grid',
          gridTemplateColumns: {
            xs: '1fr',
            sm: packages.length === 1 ? '1fr' : 'repeat(2, minmax(0, 1fr))',
            lg: `repeat(${desktopColumns}, minmax(0, 1fr))`,
          },
          gap: 3,
          alignItems: 'stretch',
        }}
      >
        {packages.map((pkg) => {
          const pkgCode = pkg.code || pkg.packageCode || pkg.id;
          const pkgName = pkg.name || pkg.packageName || pkgCode;
          const computed = computePackagePricing(pkg, effectiveCycle);
          const featureItems = resolvePackageFeatureItems(pkg, catalogFeatures);
          const seatSummary = formatSeatSummary(pkg.minimumUsers, pkg.maximumUsers);
          const isSelectedCard = Boolean(
            highlightedPackageCode &&
            highlightedPackageCode.toLowerCase() === pkgCode.toLowerCase(),
          );
          const cardApps = pkg.includedApplications && pkg.includedApplications.length > 0
            ? pkg.includedApplications
            : bundledApplications;

          return (
            <Box
              key={pkg.id}
              data-testid={`pricing-card-${pkgCode}`}
              sx={{
                display: 'flex',
                flexDirection: 'column',
                height: '100%',
                borderRadius: 'var(--nexa-pricing-radius)',
                bgcolor: 'var(--nexa-pricing-surface)',
                border: isSelectedCard || pkg.isHighlighted
                  ? '2px solid var(--nexa-pricing-navy)'
                  : '1px solid var(--nexa-pricing-border)',
                boxShadow: 'var(--nexa-pricing-shadow)',
                overflow: 'hidden',
                transition: 'transform 160ms ease, box-shadow 160ms ease',
                '&:hover': {
                  transform: 'translateY(-2px)',
                },
              }}
            >
              {/* Consistent reserved banner slot across all cards so headings/prices/buttons align */}
              <Box
                data-testid={`pricing-banner-slot-${pkgCode}`}
                sx={{
                  minHeight: 36,
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  px: 2,
                  bgcolor: computed.bannerText ? 'var(--nexa-pricing-button-bg)' : 'transparent',
                  color: 'var(--nexa-pricing-button-text, #ffffff)',
                }}
              >
                {computed.bannerText && (
                  <Typography
                    variant="caption"
                    sx={{ fontWeight: 700, letterSpacing: '0.04em', textTransform: 'uppercase' }}
                  >
                    {computed.bannerText}
                  </Typography>
                )}
              </Box>

              <Box sx={{ p: 3, pt: 2.5, display: 'flex', flexDirection: 'column', flex: 1 }}>
                {/* Aligned Title & Description Block */}
                <Box sx={{ minHeight: 112 }}>
                  <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between', alignItems: 'center', mb: 0.75 }}>
                    <Typography
                      variant="h6"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                      }}
                    >
                      {pkgName}
                    </Typography>
                    {pkg.tier && (
                      <Chip
                        size="small"
                        label={pkg.tier}
                        variant="outlined"
                        sx={{
                          fontSize: '0.7rem',
                          fontWeight: 700,
                          borderColor: 'var(--nexa-pricing-border)',
                          color: 'var(--nexa-pricing-muted)',
                        }}
                      />
                    )}
                  </Stack>
                  <Typography variant="caption" sx={{ display: 'block', color: 'var(--nexa-pricing-muted)', mb: 1 }}>
                    {pkgCode}
                  </Typography>
                  <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', lineHeight: 1.5 }}>
                    {pkg.shortDescription || pkg.description || 'Enterprise-ready Nexa package.'}
                  </Typography>
                </Box>

                {/* Aligned Pricing Area */}
                <Box sx={{ minHeight: 116, mt: 2 }}>
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'baseline', flexWrap: 'wrap' }}>
                    {computed.crossedOutPriceLabel && (
                      <Typography
                        variant="body2"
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
                      variant="h4"
                      sx={{
                        fontWeight: 800,
                        color: 'var(--nexa-pricing-heading)',
                        fontFamily: 'var(--nexa-pricing-heading-font)',
                        letterSpacing: '-0.02em',
                      }}
                    >
                      {computed.primaryPriceLabel}
                    </Typography>
                    {effectiveCycle === 'YEARLY' && computed.computedSavingsPercent && (
                      <Chip
                        size="small"
                        label={`Save ${computed.computedSavingsPercent}%`}
                        sx={{
                          height: 22,
                          fontWeight: 700,
                          bgcolor: 'rgba(15, 122, 83, 0.12)',
                          color: 'var(--nexa-pricing-success)',
                        }}
                      />
                    )}
                  </Stack>

                  <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)', mt: 0.5, fontWeight: 500 }}>
                    {computed.cadenceLabel}
                  </Typography>

                  {computed.yearlyTotalLabel && (
                    <Typography variant="caption" sx={{ display: 'block', color: 'var(--nexa-pricing-text)', fontWeight: 600, mt: 0.5 }}>
                      {computed.yearlyTotalLabel}
                    </Typography>
                  )}

                  {/* Configured-only trial / setup / tax / renewal disclosures */}
                  <Stack direction="row" spacing={0.75} sx={{ flexWrap: 'wrap', mt: 1 }}>
                    {seatSummary && (
                      <Chip
                        size="small"
                        label={seatSummary}
                        variant="outlined"
                        sx={{
                          fontSize: '0.72rem',
                          borderColor: 'var(--nexa-pricing-border)',
                          color: 'var(--nexa-pricing-text)',
                        }}
                      />
                    )}
                    {pkg.trialDays !== undefined && pkg.trialDays !== null && pkg.trialDays > 0 && (
                      <Chip
                        size="small"
                        label={`${pkg.trialDays}-day free trial`}
                        sx={{
                          fontSize: '0.72rem',
                          fontWeight: 700,
                          bgcolor: 'rgba(15, 122, 83, 0.1)',
                          color: 'var(--nexa-pricing-success)',
                        }}
                      />
                    )}
                    {pkg.setupFee !== undefined && pkg.setupFee !== null && pkg.setupFee > 0 && (
                      <Chip
                        size="small"
                        label={`Setup ${formatMoney(pkg.setupFee, computed.currency)}`}
                        variant="outlined"
                        sx={{
                          fontSize: '0.72rem',
                          borderColor: 'var(--nexa-pricing-border)',
                          color: 'var(--nexa-pricing-text)',
                        }}
                      />
                    )}
                  </Stack>
                </Box>

                {/* Aligned Primary Action Button */}
                <Box sx={{ mt: 2, mb: 2.5 }}>
                  <Button
                    fullWidth
                    variant="contained"
                    size="large"
                    onClick={() => onSelectPackage(pkg, computed)}
                    sx={{
                      borderRadius: 'var(--nexa-pricing-button-radius, 10px)',
                      py: 1.2,
                      fontWeight: 700,
                      textTransform: 'none',
                      boxShadow: 'none',
                      bgcolor: 'var(--nexa-pricing-button-bg, var(--nexa-pricing-navy))',
                      color: 'var(--nexa-pricing-button-text, #ffffff)',
                      '&:hover': {
                        bgcolor: 'var(--nexa-pricing-button-hover, var(--nexa-pricing-navy-hover))',
                        boxShadow: '0 4px 12px rgba(13, 33, 68, 0.18)',
                      },
                    }}
                  >
                    {computed.ctaLabel}
                  </Button>
                </Box>

                {/* Aligned Feature Divider */}
                <Divider sx={{ borderColor: 'var(--nexa-pricing-border)', mb: 2 }} />

                <Typography
                  variant="subtitle2"
                  sx={{ fontWeight: 700, color: 'var(--nexa-pricing-text)', mb: 1.5 }}
                >
                  {pkgName} includes:
                </Typography>

                {/* Included Features with Checkmarks & Accessible Info Tooltips */}
                <Stack spacing={1.25} sx={{ flex: 1 }}>
                  {featureItems.length > 0 ? (
                    featureItems.map((item) => (
                      <Stack
                        key={item.key}
                        direction="row"
                        spacing={1}
                        sx={{ alignItems: 'flex-start', justifyContent: 'space-between' }}
                      >
                        <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start', flex: 1 }}>
                          <CheckCircleOutlined
                            sx={{ fontSize: 18, mt: '2px', color: 'var(--nexa-pricing-navy)', flexShrink: 0 }}
                          />
                          <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-text)', lineHeight: 1.45 }}>
                            {item.label}
                          </Typography>
                        </Stack>
                        {item.description && (
                          <Tooltip title={item.description} arrow placement="top">
                            <IconButton
                              size="small"
                              aria-label={`Details for ${item.label}`}
                              sx={{ p: 0.25, color: 'var(--nexa-pricing-muted)' }}
                            >
                              <InfoOutlined sx={{ fontSize: 16 }} />
                            </IconButton>
                          </Tooltip>
                        )}
                      </Stack>
                    ))
                  ) : (
                    <Typography variant="body2" sx={{ color: 'var(--nexa-pricing-muted)' }}>
                      Core application capabilities included.
                    </Typography>
                  )}
                </Stack>

                {/* Optional configured tax / renewal / cancellation disclosures */}
                {(pkg.taxConfigReference || pkg.renewalTerms || pkg.cancellationTerms) && (
                  <Box sx={{ mt: 2, pt: 1.5, borderTop: '1px dashed var(--nexa-pricing-border)' }}>
                    {pkg.taxConfigReference && (
                      <Typography variant="caption" sx={{ display: 'block', color: 'var(--nexa-pricing-muted)' }}>
                        Tax: {pkg.taxConfigReference}
                      </Typography>
                    )}
                    {pkg.renewalTerms && (
                      <Typography variant="caption" sx={{ display: 'block', color: 'var(--nexa-pricing-muted)' }}>
                        Renewal: {pkg.renewalTerms}
                      </Typography>
                    )}
                    {pkg.cancellationTerms && (
                      <Typography variant="caption" sx={{ display: 'block', color: 'var(--nexa-pricing-muted)' }}>
                        Cancellation: {pkg.cancellationTerms}
                      </Typography>
                    )}
                  </Box>
                )}

                {/* Included Application Icons anchored near card bottom when applicable */}
                {cardApps.length > 0 && (
                  <Box sx={{ mt: 2.5, pt: 2, borderTop: '1px solid var(--nexa-pricing-border)' }}>
                    <Typography
                      variant="caption"
                      sx={{
                        display: 'block',
                        fontWeight: 700,
                        color: 'var(--nexa-pricing-muted)',
                        mb: 1,
                        textTransform: 'uppercase',
                        letterSpacing: '0.04em',
                      }}
                    >
                      Included applications
                    </Typography>
                    <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap' }}>
                      {cardApps.map((appItem, index) => {
                        const iconSrc = resolver.assetUrl(appItem.logo || appItem.iconUrl);
                        const label = appItem.name || appItem.code || `App ${index + 1}`;
                        return (
                          <Tooltip key={appItem.id || appItem.code || String(index)} title={label} arrow>
                            <Avatar
                              src={iconSrc || undefined}
                              alt={label}
                              sx={{
                                width: 30,
                                height: 30,
                                fontSize: '0.75rem',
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
                  </Box>
                )}
              </Box>
            </Box>
          );
        })}
      </Box>
    </Box>
  );
}
