import type { PublicPricingPackageDto } from './publicProductTypes';

export type BillingCycle = 'MONTHLY' | 'YEARLY';

export type PackageCtaKind = 'REQUEST_SUBSCRIPTION' | 'START_FREE' | 'CONTACT_SALES';

export interface ComputedPackagePricing {
  ctaKind: PackageCtaKind;
  ctaLabel: 'Request subscription' | 'Start free' | 'Contact sales';
  currency: string;
  /** Numeric price for the active billing cycle (null for Contact sales). */
  effectivePrice: number | null;
  /** Primary formatted price (e.g. "USD 49.00" or "USD 490.00" or "Free" or "Custom"). */
  primaryPriceLabel: string;
  /** Billing unit cadence text (e.g. "per user / month", "per year", "per month, billed annually"). */
  cadenceLabel: string;
  /** Explicit yearly total label shown on yearly plans (e.g. "USD 490.00 billed yearly"). */
  yearlyTotalLabel: string | null;
  /** Crossed-out reference price ONLY for valid comparable promotions/savings. */
  crossedOutPriceLabel: string | null;
  /** Computed real savings percentage (> 0) from comparable monthly*12 vs yearly prices; never invented. */
  computedSavingsPercent: number | null;
  /** Optional dark top banner label (e.g. "Recommended", valid promo, or usage highlight). */
  bannerText: string | null;
  /** Whether this package supports the currently selected billing cycle. */
  supportsSelectedCycle: boolean;
  /** Whether the package supports yearly billing. */
  supportsYearly: boolean;
  /** Whether the package supports monthly billing. */
  supportsMonthly: boolean;
}

export function formatMoney(amount: number, currency: string): string {
  const cleanCurrency = (currency || 'USD').trim().toUpperCase();
  return `${cleanCurrency} ${amount.toLocaleString('en-US', {
    minimumFractionDigits: amount % 1 === 0 ? 0 : 2,
    maximumFractionDigits: 2,
  })}`;
}

export function isCustomSalesPackage(pkg: PublicPricingPackageDto): boolean {
  const model = pkg.pricingModel?.trim().toUpperCase();
  if (model === 'CUSTOM' || model === 'CUSTOM_QUOTE') return true;
  const monthly = pkg.monthlyPrice ?? pkg.price;
  const annual = pkg.annualPrice;
  return (monthly === null || monthly === undefined) && (annual === null || annual === undefined);
}

export function isFreePackage(pkg: PublicPricingPackageDto): boolean {
  const model = pkg.pricingModel?.trim().toUpperCase();
  if (model === 'FREE') return true;
  if (isCustomSalesPackage(pkg)) return false;
  const monthly = pkg.monthlyPrice ?? pkg.price;
  const annual = pkg.annualPrice;
  return (monthly === 0 && (annual === null || annual === undefined || annual === 0)) ||
    (annual === 0 && (monthly === null || monthly === undefined));
}

export function getSupportedBillingCycles(packages: PublicPricingPackageDto[]): BillingCycle[] {
  const hasMonthly = packages.some((pkg) => {
    if (isCustomSalesPackage(pkg) || isFreePackage(pkg)) return false;
    const m = pkg.monthlyPrice ?? pkg.price;
    return m !== null && m !== undefined && m > 0;
  });
  const hasYearly = packages.some((pkg) => {
    if (isCustomSalesPackage(pkg) || isFreePackage(pkg)) return false;
    return pkg.annualPrice !== null && pkg.annualPrice !== undefined && pkg.annualPrice > 0;
  });

  const cycles: BillingCycle[] = [];
  if (hasMonthly) cycles.push('MONTHLY');
  if (hasYearly) cycles.push('YEARLY');
  return cycles;
}

export function computePackagePricing(
  pkg: PublicPricingPackageDto,
  selectedCycle: BillingCycle,
): ComputedPackagePricing {
  const currency = (pkg.currency || 'USD').trim().toUpperCase();
  const model = pkg.pricingModel?.trim().toUpperCase() || 'FLAT_RATE';
  const isPerUser = model === 'PER_USER' || model === 'PER_SEAT';
  const unitPrefix = isPerUser ? 'per user, ' : '';

  const monthly = pkg.monthlyPrice ?? pkg.price ?? null;
  const annual = pkg.annualPrice ?? null;

  const custom = isCustomSalesPackage(pkg);
  const free = isFreePackage(pkg);

  // Real savings computed strictly from comparable monthly*12 vs annual prices (never fabricated)
  let computedSavingsPercent: number | null = null;
  if (!custom && !free && monthly !== null && monthly > 0 && annual !== null && annual > 0) {
    const comparableYearly = monthly * 12;
    if (annual < comparableYearly) {
      const pct = Math.round(((comparableYearly - annual) / comparableYearly) * 100);
      if (pct > 0) {
        computedSavingsPercent = pct;
      }
    }
  }

  const bannerText =
    pkg.recommendationBadge?.trim() ||
    (pkg.isHighlighted ? 'Recommended' : null) ||
    (pkg.promotionLabel?.trim() || null) ||
    (pkg.usageHighlight?.trim() || null);

  if (custom) {
    return {
      ctaKind: 'CONTACT_SALES',
      ctaLabel: 'Contact sales',
      currency,
      effectivePrice: null,
      primaryPriceLabel: 'Contact sales',
      cadenceLabel: 'Tailored pricing & deployment',
      yearlyTotalLabel: null,
      crossedOutPriceLabel: null,
      computedSavingsPercent: null,
      bannerText,
      supportsSelectedCycle: true,
      supportsYearly: true,
      supportsMonthly: true,
    };
  }

  if (free) {
    return {
      ctaKind: 'START_FREE',
      ctaLabel: 'Start free',
      currency,
      effectivePrice: 0,
      primaryPriceLabel: 'Free',
      cadenceLabel: isPerUser ? 'per user · no charge' : 'forever free tier',
      yearlyTotalLabel: null,
      crossedOutPriceLabel: null,
      computedSavingsPercent: null,
      bannerText,
      supportsSelectedCycle: true,
      supportsYearly: true,
      supportsMonthly: true,
    };
  }

  const supportsMonthly = monthly !== null && monthly >= 0;
  const supportsYearly = annual !== null && annual >= 0;

  if (selectedCycle === 'YEARLY' && supportsYearly && annual !== null) {
    const monthlyEquivalent = Math.round((annual / 12) * 100) / 100;
    // Show crossed-out price strictly for valid configured promotions (apples-to-apples monthly equivalent)
    const crossedOutPriceLabel =
      pkg.originalAnnualPrice !== undefined && pkg.originalAnnualPrice !== null && pkg.originalAnnualPrice > annual
        ? formatMoney(Math.round((pkg.originalAnnualPrice / 12) * 100) / 100, currency)
        : null;

    return {
      ctaKind: 'REQUEST_SUBSCRIPTION',
      ctaLabel: 'Request subscription',
      currency,
      effectivePrice: annual,
      primaryPriceLabel: formatMoney(monthlyEquivalent, currency),
      cadenceLabel: `${unitPrefix}per month, billed annually`,
      yearlyTotalLabel: `${formatMoney(annual, currency)} billed yearly${isPerUser ? ' per user' : ''}`,
      crossedOutPriceLabel,
      computedSavingsPercent,
      bannerText,
      supportsSelectedCycle: true,
      supportsYearly,
      supportsMonthly,
    };
  }

  if (supportsMonthly && monthly !== null) {
    const crossedOutPriceLabel =
      pkg.originalMonthlyPrice !== undefined && pkg.originalMonthlyPrice !== null && pkg.originalMonthlyPrice > monthly
        ? formatMoney(pkg.originalMonthlyPrice, currency)
        : null;

    return {
      ctaKind: 'REQUEST_SUBSCRIPTION',
      ctaLabel: 'Request subscription',
      currency,
      effectivePrice: monthly,
      primaryPriceLabel: formatMoney(monthly, currency),
      cadenceLabel: isPerUser ? 'per user / month' : 'per month',
      yearlyTotalLabel:
        supportsYearly && annual !== null
          ? `${formatMoney(annual, currency)} billed yearly`
          : null,
      crossedOutPriceLabel,
      computedSavingsPercent,
      bannerText,
      supportsSelectedCycle: selectedCycle === 'MONTHLY',
      supportsYearly,
      supportsMonthly,
    };
  }

  // Fallback when package only supports yearly even if monthly was selected
  if (supportsYearly && annual !== null) {
    const monthlyEquivalent = Math.round((annual / 12) * 100) / 100;
    return {
      ctaKind: 'REQUEST_SUBSCRIPTION',
      ctaLabel: 'Request subscription',
      currency,
      effectivePrice: annual,
      primaryPriceLabel: formatMoney(monthlyEquivalent, currency),
      cadenceLabel: `${unitPrefix}per month, billed annually`,
      yearlyTotalLabel: `${formatMoney(annual, currency)} billed yearly${isPerUser ? ' per user' : ''}`,
      crossedOutPriceLabel: null,
      computedSavingsPercent: null,
      bannerText,
      supportsSelectedCycle: false,
      supportsYearly,
      supportsMonthly,
    };
  }

  return {
    ctaKind: 'CONTACT_SALES',
    ctaLabel: 'Contact sales',
    currency,
    effectivePrice: null,
    primaryPriceLabel: 'Contact sales',
    cadenceLabel: 'Contact our team for pricing',
    yearlyTotalLabel: null,
    crossedOutPriceLabel: null,
    computedSavingsPercent: null,
    bannerText,
    supportsSelectedCycle: true,
    supportsYearly: false,
    supportsMonthly: false,
  };
}
