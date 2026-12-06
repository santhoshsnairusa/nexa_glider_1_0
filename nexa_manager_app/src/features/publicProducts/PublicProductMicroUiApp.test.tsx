import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  clearPersistedEmbedThemeState,
  resetEmbedThemeDocumentArtifacts,
  WEBSITE_DYNAMIC_STYLE_ID,
  WEBSITE_FONTS_LINK_ID,
  WEBSITE_THEME_LINK_ID,
} from '../../core/publicProducts/embedTheme';
import {
  buildViewModeLocationUrl,
  parseInitialViewMode,
} from '../../core/publicProducts/urlResolver';
import type { IPublicProductApiService } from './publicProductApiService';
import { PublicProductMicroUiApp } from './PublicProductMicroUiApp';

afterEach(() => {
  cleanup();
  clearPersistedEmbedThemeState();
  resetEmbedThemeDocumentArtifacts();
  window.history.replaceState({}, '', '/');
  vi.restoreAllMocks();
});

function createMockApiService(requestedUrls: string[]): IPublicProductApiService {
  return {
    isAuthenticated: () => false,
    async listProducts() {
      requestedUrls.push('list');
      return {
        products: [
          {
            id: 'app-crm-1',
            code: 'APP-CRM',
            name: 'Nexa CRM',
            logo: 'logos/crm.png',
            description: 'Customer relationship management suite.',
            category: 'CRM',
            productType: 'SAAS',
            publicVersion: '2.1.0',
            pricingPublished: true,
            startingPrice: 49,
            currency: 'USD',
          },
        ],
        categories: ['CRM'],
        productTypes: ['SAAS'],
        pagination: { page: 1, pageSize: 9, total: 1, totalPages: 1 },
      };
    },
    async getProductDetail() {
      requestedUrls.push('detail');
      return {
        application: {
          id: 'app-crm-1',
          code: 'APP-CRM',
          name: 'Nexa CRM',
          logo: '/logos/crm.png',
          description: 'Customer relationship management suite.',
          overview: 'Complete multi-tenant pipeline, contact management, and analytics.',
          category: 'CRM',
          productType: 'SAAS',
          currentVersion: '2.1.0',
          releaseNotes: 'Added automated lead scoring and webhook triggers.',
          allowSelfSubscribe: true,
          hasPublishedPricing: true,
        },
        features: [
          {
            id: 'feat-1',
            featureCode: 'FEAT-0001',
            featureName: 'Pipeline Automation',
            description: 'Automate deal stages and follow-ups.',
            category: 'Automation',
          },
          {
            id: 'feat-2',
            featureCode: 'FEAT-0002',
            featureName: 'Custom Analytics',
            description: 'Executive KPI dashboards.',
            category: 'Reporting',
          },
        ],
        services: [
          {
            id: 'svc-1',
            serviceCode: 'ONBOARD-PRO',
            serviceName: 'Guided Onboarding',
            description: 'Dedicated migration specialist.',
            basePrice: 499,
            currency: 'USD',
            billingUnit: 'one-time',
          },
        ],
        bundledApplications: [],
      };
    },
    async getProductPricing() {
      requestedUrls.push('pricing');
      return {
        application: { id: 'app-crm-1', name: 'Nexa CRM' },
        tiers: ['BASIC', 'PREMIUM'],
        packages: [
          {
            id: 'pkg-1',
            code: 'PKG_CRM_BSC_0001',
            name: 'Basic Plan',
            tier: 'BASIC',
            displayOrder: 1,
            pricingModel: 'PER_USER',
            monthlyPrice: 49,
            annualPrice: 490,
            currency: 'USD',
            minimumUsers: 1,
            maximumUsers: 10,
            trialDays: 14,
            featuresCsv: 'Pipeline Automation',
            description: 'Up to 10 seats.',
          },
          {
            id: 'pkg-2',
            code: 'PKG_CRM_PRM_0001',
            name: 'Premium Plan',
            tier: 'PREMIUM',
            displayOrder: 2,
            pricingModel: 'PER_USER',
            monthlyPrice: 99,
            annualPrice: 990,
            currency: 'USD',
            maximumUsers: 100,
            isHighlighted: true,
            featuresCsv: 'Pipeline Automation, Custom Analytics',
            description: 'Full suite for growing teams.',
          },
        ],
        features: [],
      };
    },
    async revalidatePublicPackage(req) {
      return {
        eligible: true,
        priceChanged: false,
        applicationName: 'Nexa CRM',
        packageCode: 'PKG_CRM_BSC_0001',
        packageName: 'Basic Plan',
        pricingModel: 'PER_USER',
        billingCycle: req.billingCycle,
        currentPrice: req.expectedPrice ?? 490,
        currentMonthlyPrice: 49,
        currentAnnualPrice: 490,
        currency: 'USD',
        minimumSeats: 1,
        maximumUsers: 10,
        trialDays: 14,
      };
    },
    async lookupCustomerEmail() {
      return { found: false, hasPassword: false, providers: [], message: 'Email not found. Check your email or continue as a new customer.' };
    },
    async signInWithPassword() {
      throw new Error('Not expected in anonymous test');
    },
    async getVerifiedCustomerContext() {
      throw new Error('Not expected in anonymous test');
    },
    async submitPublicSalesRequest() {
      return {
        id: 'sr-1',
        requestNumber: 'SRQ-2026-0001',
        status: 'NEW',
        applicationName: 'Nexa CRM',
        packageName: 'Basic Plan',
        billingCycle: 'YEARLY',
        requestedSeats: 1,
        quotedPrice: 490,
        currency: 'USD',
        createdAt: '2026-12-04T00:00:00Z',
      };
    },
    async revalidateSubscriptionPackage(req) {
      return this.revalidatePublicPackage(req);
    },
    async getAuthenticatedTenantContext() {
      throw new Error('Not expected');
    },
    async submitSubscriptionRequest() {
      throw new Error('Not expected');
    },
  };
}

describe('PublicProductMicroUiApp', () => {
  it('displays a clear startup configuration error when required production URLs are missing or localhost', () => {
    render(
      <PublicProductMicroUiApp
        configContext={{
          deploymentUrl: 'https://example.com/application_manager/products/index.html',
          runtimeConfig: {
            APP_BASE_URL: 'https://example.com/application_manager/',
            PUBLIC_API_BASE_URL: 'http://localhost:5080',
          },
          buildEnv: {},
          isProduction: true,
        }}
      />,
    );

    expect(screen.getByText('Public Product Micro UI Configuration Error')).toBeInTheDocument();
    expect(screen.getByText(/cannot point to localhost/i)).toBeInTheDocument();
    expect(screen.getAllByText(/ASSET_BASE_URL/i).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/AUTH_BASE_URL/i).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/HELP_BASE_URL/i).length).toBeGreaterThan(0);
  });

  it('resolves catalog APIs, product links, package details, and opens anonymous public request dialog without header login/help links', async () => {
    const requestedUrls: string[] = [];

    render(
      <PublicProductMicroUiApp
        configContext={{
          deploymentUrl: 'https://example.com/application_manager/products/index.html',
          runtimeConfig: {
            APP_BASE_URL: 'https://example.com/application_manager/',
            PUBLIC_API_BASE_URL: 'https://api.example.com/nexa/',
            ASSET_BASE_URL: 'https://cdn.example.com/static/',
            AUTH_BASE_URL: 'https://auth.example.com/sso/',
            HELP_BASE_URL: 'https://help.example.com/docs/',
          },
          buildEnv: {},
          isProduction: true,
        }}
        apiServiceFactory={() => createMockApiService(requestedUrls)}
      />,
    );

    expect(await screen.findByText('Nexa CRM')).toBeInTheDocument();

    const logoImg = screen.getByAltText('Nexa CRM logo') as HTMLImageElement;
    expect(logoImg.src).toBe('https://cdn.example.com/static/logos/crm.png');

    // Embeddable public catalog has no login, dashboard, or help navigation links
    expect(screen.queryByRole('link', { name: 'Sign In' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'My Dashboard' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Help' })).not.toBeInTheDocument();

    const viewDetailsLink = screen.getByRole('link', { name: 'View Plans & Details' });
    expect(viewDetailsLink).toHaveAttribute(
      'href',
      'https://example.com/application_manager/products/index.html?productId=app-crm-1',
    );

    fireEvent.click(viewDetailsLink);
    expect(await screen.findByTestId('nexa-pricing-grid')).toBeInTheDocument();
    expect(screen.getByText('USD 49')).toBeInTheDocument();
    expect(screen.getByText('14-day free trial')).toBeInTheDocument();
    expect(screen.getByText('Guided Onboarding')).toBeInTheDocument();

    // Switch billing cycle to Yearly
    fireEvent.click(screen.getByRole('button', { name: /Yearly/i }));
    expect(screen.getByText('USD 490 billed yearly per user')).toBeInTheDocument();

    // Clicking Request subscription opens the Public Product Request dialog directly (anonymous allowed)
    fireEvent.click(screen.getAllByRole('button', { name: 'Request subscription' })[0]);
    expect(await screen.findByRole('dialog')).toBeInTheDocument();
    expect(await screen.findByLabelText(/Business Name/i)).toBeInTheDocument();

    expect(screen.queryByRole('link', { name: 'Product Help' })).not.toBeInTheDocument();
    expect(requestedUrls).toEqual(['list', 'detail', 'pricing']);
  });

  it('supports /products/listview (matrix) and /products/cardview URLs and switches cleanly between both modes', async () => {
    expect(parseInitialViewMode(undefined, '/products/listview', '')).toBe('listview');
    expect(parseInitialViewMode(undefined, '/products/listview/', '')).toBe('listview');
    expect(parseInitialViewMode(undefined, '/products/cardview', '')).toBe('cardview');
    expect(parseInitialViewMode(undefined, '/products/index.html', '')).toBe('cardview');
    expect(parseInitialViewMode(undefined, '/products/index.html', '?view=list')).toBe('listview');

    expect(
      buildViewModeLocationUrl('https://example.com/application_manager/products/index.html?productId=app-1', 'listview'),
    ).toBe('https://example.com/application_manager/products/listview?productId=app-1');
    expect(
      buildViewModeLocationUrl('http://localhost:5184/products/listview/?productId=app-1', 'cardview'),
    ).toBe('http://localhost:5184/products/cardview?productId=app-1');

    window.history.replaceState({}, '', '/products/listview');
    const requestedUrls: string[] = [];

    render(
      <PublicProductMicroUiApp
        configContext={{
          deploymentUrl: 'http://localhost:5184/products/listview',
          runtimeConfig: {
            APP_BASE_URL: 'http://localhost:5184/',
            PUBLIC_API_BASE_URL: 'http://localhost:5081/',
            ASSET_BASE_URL: 'http://localhost:5183/',
            AUTH_BASE_URL: 'http://localhost:5184/',
            HELP_BASE_URL: 'http://localhost:5185/',
          },
          buildEnv: {},
          isProduction: false,
        }}
        apiServiceFactory={() => createMockApiService(requestedUrls)}
      />,
    );

    // Renders catalog in matrix list view on /products/listview
    expect(await screen.findByTestId('nexa-catalog-matrix-list')).toBeInTheDocument();
    expect(screen.queryByTestId('nexa-catalog-card-grid')).not.toBeInTheDocument();

    const viewDetailsLink = screen.getByRole('link', { name: 'View Plans & Details' });
    expect(viewDetailsLink).toHaveAttribute(
      'href',
      'http://localhost:5184/products/listview?productId=app-crm-1',
    );

    // Opening product detail in listview shows unified pricing & feature comparison matrix
    fireEvent.click(viewDetailsLink);
    expect(await screen.findByTestId('nexa-pricing-matrix')).toBeInTheDocument();
    expect(screen.queryByTestId('nexa-pricing-grid')).not.toBeInTheDocument();
    expect(screen.getByText('Pipeline Automation')).toBeInTheDocument();
    expect(screen.getByText('Custom Analytics')).toBeInTheDocument();

    // Switching to Card View updates URL to /products/cardview and renders cards
    fireEvent.click(screen.getByRole('button', { name: 'Card View' }));
    expect(await screen.findByTestId('nexa-pricing-grid')).toBeInTheDocument();
    expect(window.location.pathname).toBe('/products/cardview');

    // Switching back to List View updates URL to /products/listview and renders matrix
    fireEvent.click(screen.getByRole('button', { name: 'List View' }));
    expect(await screen.findByTestId('nexa-pricing-matrix')).toBeInTheDocument();
    expect(window.location.pathname).toBe('/products/listview');

    // Request CTA inside matrix opens the Public Product Request dialog
    fireEvent.click(screen.getAllByRole('button', { name: 'Request subscription' })[0]);
    expect(await screen.findByRole('dialog')).toBeInTheDocument();
  });

  it('applies embed query params, hides top brand header, preserves theme across cardview/listview, and responds to NEXAWARE_INJECT_STYLE', async () => {
    window.history.replaceState(
      {},
      '',
      '/products/cardview?embed=true&theme=dark&bg=%230a0f1c&surface=%23131c31&color=%23f1f5f9&muted=%2394a3b8&primary=%2338bdf8&accent=%23818cf8&font=Inter&headingFont=Space+Grotesk&fontSize=15px&marginX=28px&marginY=18px&maxWidth=1180px&style=https%3A%2F%2Fwww.nexawaretech.com%2Ftheme.css',
    );
    const requestedUrls: string[] = [];

    const { unmount } = render(
      <PublicProductMicroUiApp
        configContext={{
          deploymentUrl: 'http://localhost:5183/products/cardview',
          runtimeConfig: {
            APP_BASE_URL: 'http://localhost:5183/',
            PUBLIC_API_BASE_URL: 'http://localhost:5081/',
            ASSET_BASE_URL: 'http://localhost:5183/',
            AUTH_BASE_URL: 'http://localhost:5184/',
            HELP_BASE_URL: 'http://localhost:5185/',
          },
          buildEnv: {},
          isProduction: false,
        }}
        apiServiceFactory={() => createMockApiService(requestedUrls)}
      />,
    );

    expect(await screen.findByText('Nexa CRM')).toBeInTheDocument();

    // App brand header is hidden when embed=true
    expect(screen.queryByTestId('public-products-header')).not.toBeInTheDocument();
    expect(screen.queryByText('Explore Applications & Packages')).not.toBeInTheDocument();

    // Document & wrapper reflect dark embedded transparent theme
    expect(document.documentElement.classList.contains('dark')).toBe(true);
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(document.documentElement.getAttribute('data-nw-embed')).toBe('true');
    expect(document.documentElement.style.getPropertyValue('--color-background')).toBe('#0a0f1c');
    expect(document.documentElement.style.getPropertyValue('--nw-content-max-width')).toBe('1180px');
    expect((document.getElementById(WEBSITE_THEME_LINK_ID) as HTMLLinkElement | null)?.href).toBe(
      'https://www.nexawaretech.com/theme.css',
    );

    const rootWrapper = document.querySelector('.nexa-pricing-root') as HTMLElement | null;
    expect(rootWrapper?.getAttribute('data-embed')).toBe('true');
    expect(rootWrapper?.style.getPropertyValue('--nexa-pricing-bg-css')).toBe('transparent');

    // Switch to List View and verify sessionStorage preserves theme even if navigating without query params
    fireEvent.click(screen.getByRole('button', { name: 'List View' }));
    expect(await screen.findByTestId('nexa-catalog-matrix-list')).toBeInTheDocument();
    expect(window.location.pathname).toBe('/products/listview');

    // Dispatch live NEXAWARE_INJECT_STYLE from allowed NexawareTech origin
    window.dispatchEvent(
      new MessageEvent('message', {
        origin: 'https://www.nexawaretech.com',
        data: {
          type: 'NEXAWARE_INJECT_STYLE',
          embed: true,
          theme: 'light',
          backgroundColor: '#f8fafc',
          fontStylesheetUrl: 'https://fonts.googleapis.com/css2?family=Plus+Jakarta+Sans:wght@500;700&display=swap',
          cssVariables: {
            '--color-surface-container': '#ffffff',
            '--color-primary': '#0f172a',
          },
          cssText: 'body { background-image: radial-gradient(circle, rgba(15,23,42,0.08), transparent); }',
        },
      }),
    );

    await waitFor(() => {
      expect(document.documentElement.getAttribute('data-theme')).toBe('light');
      expect(document.documentElement.classList.contains('light')).toBe(true);
      expect((document.getElementById(WEBSITE_FONTS_LINK_ID) as HTMLLinkElement | null)?.href).toBe(
        'https://fonts.googleapis.com/css2?family=Plus+Jakarta+Sans:wght@500;700&display=swap',
      );
      expect(document.getElementById(WEBSITE_DYNAMIC_STYLE_ID)?.textContent).toContain('radial-gradient');
    });

    // Re-mount at /products/listview WITHOUT query params to confirm sessionStorage persistence
    unmount();
    window.history.replaceState({}, '', '/products/listview');

    render(
      <PublicProductMicroUiApp
        configContext={{
          deploymentUrl: 'http://localhost:5183/products/listview',
          runtimeConfig: {
            APP_BASE_URL: 'http://localhost:5183/',
            PUBLIC_API_BASE_URL: 'http://localhost:5081/',
            ASSET_BASE_URL: 'http://localhost:5183/',
            AUTH_BASE_URL: 'http://localhost:5184/',
            HELP_BASE_URL: 'http://localhost:5185/',
          },
          buildEnv: {},
          isProduction: false,
        }}
        apiServiceFactory={() => createMockApiService(requestedUrls)}
      />,
    );

    expect(await screen.findByTestId('nexa-catalog-matrix-list')).toBeInTheDocument();
    expect(screen.queryByTestId('public-products-header')).not.toBeInTheDocument();
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(document.documentElement.style.getPropertyValue('--color-primary')).toBe('#0f172a');
  });

  it('posts NEXAWARE_REQUEST_STYLE and NEXAWARE_RESIZE to window.parent when running inside an iframe', async () => {
    const postMessageSpy = vi.fn();
    const originalTop = Object.getOwnPropertyDescriptor(window, 'top');
    const originalParent = Object.getOwnPropertyDescriptor(window, 'parent');

    Object.defineProperty(window, 'top', { value: {}, configurable: true });
    Object.defineProperty(window, 'parent', {
      value: { postMessage: postMessageSpy },
      configurable: true,
    });
    Object.defineProperty(document.documentElement, 'scrollHeight', {
      value: 840,
      configurable: true,
    });

    try {
      window.history.replaceState({}, '', '/products/?embed=true');
      const requestedUrls: string[] = [];

      render(
        <PublicProductMicroUiApp
          configContext={{
            deploymentUrl: 'http://localhost:5183/products/index.html',
            runtimeConfig: {
              APP_BASE_URL: 'http://localhost:5183/',
              PUBLIC_API_BASE_URL: 'http://localhost:5081/',
              ASSET_BASE_URL: 'http://localhost:5183/',
              AUTH_BASE_URL: 'http://localhost:5184/',
              HELP_BASE_URL: 'http://localhost:5185/',
            },
            buildEnv: {},
            isProduction: false,
          }}
          apiServiceFactory={() => createMockApiService(requestedUrls)}
        />,
      );

      expect(await screen.findByText('Nexa CRM')).toBeInTheDocument();
      expect(postMessageSpy).toHaveBeenCalledWith({ type: 'NEXAWARE_REQUEST_STYLE' }, '*');
      expect(postMessageSpy).toHaveBeenCalledWith({ type: 'NEXAWARE_RESIZE', height: 840 }, '*');
    } finally {
      if (originalTop) Object.defineProperty(window, 'top', originalTop);
      if (originalParent) Object.defineProperty(window, 'parent', originalParent);
    }
  });
});
