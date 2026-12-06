import { describe, expect, it } from 'vitest';
import {
  buildScopedPricingThemeVars,
  DEFAULT_NEXA_PRICING_THEME,
  validateHostThemeMessage,
} from './pricingTheme';

describe('pricingTheme & iframe validation', () => {
  it('supports two distinct host themes (transparent host-inherited & emerald gradient) plus image backgrounds', () => {
    // Host Theme A: Same-document transparent ocean partner
    const oceanVars = buildScopedPricingThemeVars(
      {
        backgroundType: 'transparent',
        navy: '#0b4f6c',
        buttonBg: '#0b4f6c',
        buttonRadius: '999px',
        brandName: 'Ocean Partner',
      },
      { inheritHostStyles: true },
    ) as Record<string, string>;

    expect(oceanVars['--nexa-pricing-bg-css']).toBe('transparent');
    expect(oceanVars['--nexa-pricing-font']).toBe('inherit');
    expect(oceanVars['--nexa-pricing-button-bg']).toBe('#0b4f6c');
    expect(oceanVars['--nexa-pricing-button-radius']).toBe('999px');

    // Host Theme B: Emerald gradient enterprise
    const emeraldVars = buildScopedPricingThemeVars({
      backgroundType: 'gradient',
      backgroundGradient: 'linear-gradient(135deg, #ecfdf5 0%, #d1fae5 100%)',
      fontFamily: '"Inter", sans-serif',
      navy: '#065f46',
      cardRadius: '20px',
    }) as Record<string, string>;

    expect(emeraldVars['--nexa-pricing-bg-css']).toBe('linear-gradient(135deg, #ecfdf5 0%, #d1fae5 100%)');
    expect(emeraldVars['--nexa-pricing-font']).toBe('"Inter", sans-serif');
    expect(emeraldVars['--nexa-pricing-navy']).toBe('#065f46');

    // Image background via configured assetBaseUrl
    const imageVars = buildScopedPricingThemeVars(
      { backgroundType: 'image', backgroundImageUrl: 'hero/bg.png' },
      { assetBaseUrl: 'https://cdn.example.com/static/' },
    ) as Record<string, string>;
    expect(imageVars['--nexa-pricing-bg-css']).toContain('https://cdn.example.com/static/hero/bg.png');
  });

  it('validates iframe postMessage against exact origin allowlist and blocks injection or config overrides', () => {
    const allowed = ['https://partner.example.com'];

    // Unlisted origin rejected
    expect(
      validateHostThemeMessage(
        { origin: 'https://evil.example.com', data: { type: 'NEXA_HOST_THEME', theme: { navy: '#111111' } } },
        allowed,
      ),
    ).toBeNull();

    // Wildcard allowlist entry rejected
    expect(
      validateHostThemeMessage(
        { origin: 'https://partner.example.com', data: { type: 'NEXA_HOST_THEME', theme: { navy: '#111111' } } },
        ['*'],
      ),
    ).toBeNull();

    // Exact origin accepted, non-allowlisted config keys stripped, CSS injection dropped
    const validated = validateHostThemeMessage(
      {
        origin: 'https://partner.example.com',
        data: {
          type: 'NEXA_HOST_THEME',
          theme: {
            navy: '#065f46',
            cardBg: 'white; background: url(javascript:alert(1))',
            backgroundImageUrl: 'javascript:alert(1)',
            PUBLIC_API_BASE_URL: 'https://evil.example.com',
            APP_BASE_URL: 'https://evil.example.com',
          },
        },
      },
      allowed,
      'https://cdn.example.com/',
    );

    expect(validated).not.toBeNull();
    expect(validated?.navy).toBe('#065f46');
    expect(validated?.cardBg).toBeUndefined();
    expect(validated?.backgroundImageUrl).toBeUndefined();
    expect((validated as Record<string, unknown>).PUBLIC_API_BASE_URL).toBeUndefined();

    const vars = buildScopedPricingThemeVars(validated!) as Record<string, string>;
    expect(vars['--nexa-pricing-surface']).toBe(DEFAULT_NEXA_PRICING_THEME.cardBg);
  });
});
