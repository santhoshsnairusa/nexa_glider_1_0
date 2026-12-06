import { describe, expect, it } from 'vitest';
import {
  computePackagePricing,
  getSupportedBillingCycles,
  isCustomSalesPackage,
  isFreePackage,
} from './pricingCalculations';
import { buildScopedPricingThemeVars, DEFAULT_NEXA_PRICING_THEME } from './pricingTheme';
import type { PublicPricingPackageDto } from './publicProductTypes';

describe('pricingCalculations', () => {
  it('calculates monthly and yearly pricing accurately with real comparable savings and explicit monthly equivalent label', () => {
    const pkg: PublicPricingPackageDto = {
      id: 'pkg-pro',
      code: 'PRO',
      name: 'Pro Plan',
      pricingModel: 'PER_USER',
      monthlyPrice: 20,
      annualPrice: 192, // 20 * 12 = 240 -> real 20% savings, $16/mo billed annually
      currency: 'USD',
      isHighlighted: true,
    };

    const monthly = computePackagePricing(pkg, 'MONTHLY');
    expect(monthly.ctaLabel).toBe('Request subscription');
    expect(monthly.primaryPriceLabel).toBe('USD 20');
    expect(monthly.cadenceLabel).toBe('per user / month');
    expect(monthly.crossedOutPriceLabel).toBeNull();
    expect(monthly.computedSavingsPercent).toBe(20);
    expect(monthly.bannerText).toBe('Recommended');

    const yearly = computePackagePricing(pkg, 'YEARLY');
    expect(yearly.ctaLabel).toBe('Request subscription');
    expect(yearly.effectivePrice).toBe(192);
    expect(yearly.primaryPriceLabel).toBe('USD 16');
    expect(yearly.cadenceLabel).toBe('per user, per month, billed annually');
    expect(yearly.yearlyTotalLabel).toBe('USD 192 billed yearly per user');
    expect(yearly.computedSavingsPercent).toBe(20);
    // No promotion configured -> must NOT invent a crossed-out price
    expect(yearly.crossedOutPriceLabel).toBeNull();
  });

  it('shows crossed-out prices strictly for valid promotions and never invents discounts', () => {
    const promoPkg: PublicPricingPackageDto = {
      id: 'pkg-promo',
      code: 'PROMO',
      name: 'Personal',
      pricingModel: 'FLAT_RATE',
      monthlyPrice: 6.99,
      originalMonthlyPrice: 9.99,
      annualPrice: 69.96,
      originalAnnualPrice: 99.96,
      currency: 'USD',
      promotionLabel: 'Limited-time offer',
    };

    const monthly = computePackagePricing(promoPkg, 'MONTHLY');
    expect(monthly.primaryPriceLabel).toBe('USD 6.99');
    expect(monthly.crossedOutPriceLabel).toBe('USD 9.99');
    expect(monthly.bannerText).toBe('Limited-time offer');

    const yearly = computePackagePricing(promoPkg, 'YEARLY');
    expect(yearly.primaryPriceLabel).toBe('USD 5.83');
    expect(yearly.crossedOutPriceLabel).toBe('USD 8.33');
    expect(yearly.yearlyTotalLabel).toBe('USD 69.96 billed yearly');

    // No discount when annual >= monthly * 12
    const noDiscountPkg: PublicPricingPackageDto = {
      id: 'pkg-flat',
      code: 'FLAT',
      name: 'Standard',
      pricingModel: 'FLAT_RATE',
      monthlyPrice: 50,
      annualPrice: 600,
      originalMonthlyPrice: 40, // lower than current -> invalid promo, must be ignored
      currency: 'USD',
    };
    const flatYearly = computePackagePricing(noDiscountPkg, 'YEARLY');
    expect(flatYearly.computedSavingsPercent).toBeNull();
    expect(flatYearly.crossedOutPriceLabel).toBeNull();
    const flatMonthly = computePackagePricing(noDiscountPkg, 'MONTHLY');
    expect(flatMonthly.crossedOutPriceLabel).toBeNull();
  });

  it('supports Free, Fixed-price, Per-user, and Contact sales packages with appropriate CTAs', () => {
    const freePkg: PublicPricingPackageDto = {
      id: 'pkg-free',
      code: 'FREE',
      name: 'Starter Free',
      pricingModel: 'FREE',
      monthlyPrice: 0,
      currency: 'USD',
    };
    const salesPkg: PublicPricingPackageDto = {
      id: 'pkg-ent',
      code: 'ENT',
      name: 'Enterprise',
      pricingModel: 'CUSTOM_QUOTE',
      currency: 'USD',
      usageHighlight: 'Highest usage limits',
    };

    expect(isFreePackage(freePkg)).toBe(true);
    expect(computePackagePricing(freePkg, 'MONTHLY').ctaLabel).toBe('Start free');
    expect(computePackagePricing(freePkg, 'MONTHLY').primaryPriceLabel).toBe('Free');

    expect(isCustomSalesPackage(salesPkg)).toBe(true);
    const salesResult = computePackagePricing(salesPkg, 'MONTHLY');
    expect(salesResult.ctaLabel).toBe('Contact sales');
    expect(salesResult.effectivePrice).toBeNull();
    expect(salesResult.bannerText).toBe('Highest usage limits');
  });

  it('omits unsupported billing options from getSupportedBillingCycles', () => {
    const monthlyOnly: PublicPricingPackageDto[] = [
      { id: '1', monthlyPrice: 29, annualPrice: null, pricingModel: 'FLAT_RATE' },
      { id: '2', monthlyPrice: 0, pricingModel: 'FREE' },
    ];
    expect(getSupportedBillingCycles(monthlyOnly)).toEqual(['MONTHLY']);

    const yearlyOnly: PublicPricingPackageDto[] = [
      { id: '1', monthlyPrice: null, annualPrice: 999, pricingModel: 'FLAT_RATE' },
    ];
    expect(getSupportedBillingCycles(yearlyOnly)).toEqual(['YEARLY']);

    const both: PublicPricingPackageDto[] = [
      { id: '1', monthlyPrice: 29, annualPrice: 290, pricingModel: 'FLAT_RATE' },
    ];
    expect(getSupportedBillingCycles(both)).toEqual(['MONTHLY', 'YEARLY']);
  });

  it('builds scoped CSS theme variables and blocks unsafe CSS injection values', () => {
    const vars = buildScopedPricingThemeVars({
      canvasBg: '#e8f1ff',
      navy: '#102a43',
      accent: 'javascript:alert(1)',
      cardBg: 'red; background-image: url(evil.png)',
    }) as Record<string, string>;

    expect(vars['--nexa-pricing-bg']).toBe('#e8f1ff');
    expect(vars['--nexa-pricing-navy']).toBe('#102a43');
    expect(vars['--nexa-pricing-accent']).toBe(DEFAULT_NEXA_PRICING_THEME.accent);
    expect(vars['--nexa-pricing-surface']).toBe(DEFAULT_NEXA_PRICING_THEME.cardBg);
  });
});
