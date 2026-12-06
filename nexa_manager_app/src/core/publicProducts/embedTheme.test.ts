import { afterEach, describe, expect, it } from 'vitest';
import {
  applyEmbedThemeToDocument,
  bootstrapEmbedTheme,
  buildResolvedEmbedCssVariables,
  clearPersistedEmbedThemeState,
  isAllowedEmbedOrigin,
  parseNexawareInjectStyleMessage,
  resetEmbedThemeDocumentArtifacts,
  sanitizeEmbedCssText,
  validateStylesheetUrl,
  WEBSITE_DYNAMIC_STYLE_ID,
  WEBSITE_FONTS_LINK_ID,
  WEBSITE_THEME_LINK_ID,
} from './embedTheme';

afterEach(() => {
  clearPersistedEmbedThemeState();
  resetEmbedThemeDocumentArtifacts();
  window.history.replaceState({}, '', '/');
});

describe('embedTheme core bootstrap, validation & DOM injection', () => {
  it('validates allowed origins and stylesheet URLs including fonts.googleapis.com while blocking untrusted hosts', () => {
    expect(isAllowedEmbedOrigin('http://localhost:3000')).toBe(true);
    expect(isAllowedEmbedOrigin('http://127.0.0.1:4321')).toBe(true);
    expect(isAllowedEmbedOrigin('https://www.nexawaretech.com')).toBe(true);
    expect(isAllowedEmbedOrigin('https://nexawaretech.com')).toBe(true);
    expect(isAllowedEmbedOrigin('https://evil-nexawaretech.com')).toBe(false);
    expect(isAllowedEmbedOrigin('https://nexawaretech.com.evil.test')).toBe(false);
    expect(isAllowedEmbedOrigin('javascript:alert(1)')).toBe(false);

    expect(isAllowedEmbedOrigin('https://partner.example.com', ['https://partner.example.com'])).toBe(true);
    expect(isAllowedEmbedOrigin('https://partner.example.com', ['*'])).toBe(false);

    expect(validateStylesheetUrl('https://www.nexawaretech.com/assets/theme.css')).toBe(
      'https://www.nexawaretech.com/assets/theme.css',
    );
    expect(
      validateStylesheetUrl('https://fonts.googleapis.com/css2?family=Inter:wght@400;700&display=swap'),
    ).toBe('https://fonts.googleapis.com/css2?family=Inter:wght@400;700&display=swap');
    expect(validateStylesheetUrl('http://localhost:4321/styles.css')).toBe('http://localhost:4321/styles.css');
    expect(validateStylesheetUrl('https://evil.example.com/inject.css')).toBeUndefined();
    expect(validateStylesheetUrl('javascript:alert(1)')).toBeUndefined();
  });

  it('parses query params, persists across routes in sessionStorage, injects head tags & CSS vars, and clears on embed=false', () => {
    const query =
      '?embed=true&theme=dark&style=https%3A%2F%2Fwww.nexawaretech.com%2Ftheme.css' +
      '&bg=%230a0f1c&surface=%23131c31&color=%23f1f5f9&muted=%2394a3b8&primary=%2338bdf8&accent=%23818cf8' +
      '&font=Inter%2C+sans-serif&headingFont=Space+Grotesk%2C+sans-serif&fontSize=15px' +
      '&marginX=32px&marginY=20px&maxWidth=1200px';

    const state = bootstrapEmbedTheme([], query);
    expect(state.embed).toBe(true);
    expect(state.theme).toBe('dark');

    const vars = buildResolvedEmbedCssVariables(state);
    expect(vars['--color-background']).toBe('#0a0f1c');
    expect(vars['--color-surface-container']).toBe('#131c31');
    expect(vars['--color-on-surface']).toBe('#f1f5f9');
    expect(vars['--color-on-surface-variant']).toBe('#94a3b8');
    expect(vars['--color-primary']).toBe('#38bdf8');
    expect(vars['--color-tertiary']).toBe('#818cf8');
    expect(vars['--nw-font-body']).toBe('Inter, sans-serif');
    expect(vars['--nw-font-headline']).toBe('Space Grotesk, sans-serif');
    expect(vars['--nw-font-size']).toBe('15px');
    expect(vars['--nw-margin-x']).toBe('32px');
    expect(vars['--nw-margin-y']).toBe('20px');
    expect(vars['--nw-content-max-width']).toBe('1200px');

    expect(document.documentElement.classList.contains('dark')).toBe(true);
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(document.documentElement.getAttribute('data-nw-embed')).toBe('true');
    expect(document.documentElement.style.getPropertyValue('--color-surface-container')).toBe('#131c31');

    const themeLink = document.getElementById(WEBSITE_THEME_LINK_ID) as HTMLLinkElement | null;
    expect(themeLink?.href).toBe('https://www.nexawaretech.com/theme.css');
    const dynamicStyle = document.getElementById(WEBSITE_DYNAMIC_STYLE_ID);
    expect(dynamicStyle?.textContent).toContain('--color-background: #0a0f1c');
    expect(dynamicStyle?.textContent).toContain('background: transparent !important;');

    // Simulate navigating to /products/listview without query params: sessionStorage restores all values
    const restored = bootstrapEmbedTheme([], '');
    expect(restored.embed).toBe(true);
    expect(restored.theme).toBe('dark');
    expect(restored.styleUrl).toBe('https://www.nexawaretech.com/theme.css');
    expect(buildResolvedEmbedCssVariables(restored)['--nw-content-max-width']).toBe('1200px');

    // Explicit embed=false clears sessionStorage & DOM artifacts
    const cleared = bootstrapEmbedTheme([], '?embed=false');
    expect(cleared.embed).toBe(false);
    expect(document.documentElement.getAttribute('data-nw-embed')).toBeNull();
    expect(document.getElementById(WEBSITE_THEME_LINK_ID)).toBeNull();
    expect(document.getElementById(WEBSITE_DYNAMIC_STYLE_ID)).toBeNull();
  });

  it('parses NEXAWARE_INJECT_STYLE postMessage, sanitizes cssText, and attaches font & theme stylesheets', () => {
    // Reject untrusted origin
    expect(
      parseNexawareInjectStyleMessage({
        origin: 'https://untrusted.example.org',
        data: { type: 'NEXAWARE_INJECT_STYLE', theme: 'dark' },
      }),
    ).toBeNull();

    const patch = parseNexawareInjectStyleMessage({
      origin: 'https://www.nexawaretech.com',
      data: {
        type: 'NEXAWARE_INJECT_STYLE',
        embed: true,
        theme: 'dark',
        backgroundColor: '#050816',
        backgroundImage: 'radial-gradient(circle at top, rgba(56,189,248,0.18), transparent 60%)',
        styleUrl: 'https://www.nexawaretech.com/assets/site.css',
        fontStylesheetUrl: 'https://fonts.googleapis.com/css2?family=Space+Grotesk:wght@600;700&display=swap',
        colors: { surfaceContainer: '#0f172a', outlineVariant: '#1e293b' },
        fonts: { body: '"Inter", sans-serif', headline: '"Space Grotesk", sans-serif', fontSize: '16px' },
        layout: { marginX: '24px', marginY: '16px', contentMaxWidth: '1280px' },
        cssVariables: {
          '--color-primary': '#00e5ff',
          '--color-tertiary': '#a855f7',
          'not-a-var': 'ignored',
        },
        cssText:
          'body { background-size: 40px 40px; } @import url("https://evil.test/x.css"); </style><script>alert(1)</script>',
      },
    });

    expect(patch).not.toBeNull();
    expect(patch?.cssVariables?.['--color-primary']).toBe('#00e5ff');
    expect(patch?.cssVariables?.['not-a-var']).toBeUndefined();
    expect(patch?.cssText).toContain('background-size: 40px 40px;');
    expect(patch?.cssText).not.toContain('@import');
    expect(patch?.cssText).not.toContain('</style>');
    expect(patch?.cssText).not.toContain('<script>');

    applyEmbedThemeToDocument({
      embed: true,
      hasInjectedTheme: true,
      colors: patch?.colors ?? {},
      fonts: patch?.fonts ?? {},
      layout: patch?.layout ?? {},
      cssVariables: patch?.cssVariables ?? {},
      theme: patch?.theme,
      backgroundColor: patch?.backgroundColor,
      backgroundImage: patch?.backgroundImage,
      styleUrl: patch?.styleUrl,
      fontStylesheetUrl: patch?.fontStylesheetUrl,
      cssText: patch?.cssText,
    });

    expect((document.getElementById(WEBSITE_THEME_LINK_ID) as HTMLLinkElement | null)?.href).toBe(
      'https://www.nexawaretech.com/assets/site.css',
    );
    expect((document.getElementById(WEBSITE_FONTS_LINK_ID) as HTMLLinkElement | null)?.href).toBe(
      'https://fonts.googleapis.com/css2?family=Space+Grotesk:wght@600;700&display=swap',
    );
    expect(document.getElementById(WEBSITE_DYNAMIC_STYLE_ID)?.textContent).toContain(
      'radial-gradient(circle at top, rgba(56,189,248,0.18), transparent 60%)',
    );
    expect(sanitizeEmbedCssText('body { color: white; } javascript:alert(1)')).not.toContain('javascript:');
  });
});
