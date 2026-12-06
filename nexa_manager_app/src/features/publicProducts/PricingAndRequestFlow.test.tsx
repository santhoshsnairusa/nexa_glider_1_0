import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { HttpFetchError } from '../../core/http/createFetchHttpClient';
import type {
  IPublicProductApiService,
  PackageRevalidationResponseDto,
  PublicSalesRequestSubmissionInputDto,
} from './publicProductApiService';
import { PublicProductMicroUiApp } from './PublicProductMicroUiApp';

afterEach(() => {
  cleanup();
  window.history.replaceState({}, '', '/');
});

const PROD_CONFIG_CONTEXT = {
  deploymentUrl: 'https://nexa.example.com/products/index.html',
  runtimeConfig: {
    APP_BASE_URL: 'https://nexa.example.com/',
    PUBLIC_API_BASE_URL: 'https://api.nexa.example.com/',
    ASSET_BASE_URL: 'https://cdn.nexa.example.com/',
    AUTH_BASE_URL: 'https://auth.nexa.example.com/',
    HELP_BASE_URL: 'https://help.nexa.example.com/',
    ALLOWED_EMBED_ORIGINS: 'https://partner.example.com',
  },
  buildEnv: {},
  isProduction: true,
};

function buildApiService(options: {
  authenticated: boolean;
  revalidation?: Partial<PackageRevalidationResponseDto>;
  onSubmit?: (input: PublicSalesRequestSubmissionInputDto) => void;
  notFound?: boolean;
}): IPublicProductApiService {
  let signedIn = options.authenticated;

  return {
    isAuthenticated: () => signedIn,
    async listProducts() {
      return { products: [], categories: [], productTypes: [], pagination: { page: 1, pageSize: 9, total: 0, totalPages: 0 } };
    },
    async getProductDetail() {
      if (options.notFound) {
        throw new HttpFetchError('Not found', 404, 'https://api.nexa.example.com/api/v1/public/applications/unapproved');
      }
      return {
        application: {
          id: 'app-suite-1',
          code: 'NEXA-SUITE',
          name: 'Nexa Workspace Suite',
          description: 'Unified multi-tenant workspace for operations, finance, and analytics.',
          category: 'Suite',
          allowSelfSubscribe: true,
          hasPublishedPricing: true,
        },
        features: [
          { id: 'f-1', featureCode: 'SSO', featureName: 'Single Sign-On', description: 'Centralized NexaAuth enterprise identity.' },
        ],
        services: [],
        bundledApplications: [
          { id: 'b-1', code: 'CRM', name: 'Nexa CRM', logo: 'icons/crm.png' },
        ],
      };
    },
    async getProductPricing() {
      return {
        application: { id: 'app-suite-1', name: 'Nexa Workspace Suite' },
        tiers: ['FREE', 'BUSINESS'],
        packages: [
          {
            id: 'pkg-free',
            code: 'FREE',
            name: 'Free Starter',
            displayOrder: 1,
            pricingModel: 'FREE',
            monthlyPrice: 0,
            currency: 'USD',
            entitlements: [{ featureId: 'f-1', featureCode: 'SSO', featureName: 'Single Sign-On', included: true }],
          },
          {
            id: 'pkg-biz',
            code: 'BUSINESS',
            name: 'Business',
            displayOrder: 2,
            pricingModel: 'PER_USER',
            monthlyPrice: 25,
            annualPrice: 240,
            currency: 'USD',
            minimumUsers: 5,
            maximumUsers: 250,
            isHighlighted: true,
            entitlements: [{ featureId: 'f-1', featureCode: 'SSO', featureName: 'Single Sign-On', included: true }],
          },
        ],
        features: [],
      };
    },
    async revalidatePublicPackage(req) {
      return {
        eligible: true,
        priceChanged: false,
        applicationName: 'Nexa Workspace Suite',
        packageCode: 'BUSINESS',
        packageName: 'Business',
        pricingModel: 'PER_USER',
        billingCycle: req.billingCycle,
        currentPrice: req.expectedPrice ?? 240,
        currentMonthlyPrice: 25,
        currentAnnualPrice: 240,
        currency: 'USD',
        minimumSeats: 5,
        maximumUsers: 250,
        trialDays: 0,
        ...options.revalidation,
      };
    },
    async lookupCustomerEmail(email) {
      if (email.toLowerCase() === 'missing@example.test') {
        return {
          found: false,
          hasPassword: false,
          providers: [],
          message: 'Email not found. Check your email or continue as a new customer.',
        };
      }
      return { found: true, hasPassword: true, providers: ['google'], message: null };
    },
    async signInWithPassword() {
      signedIn = true;
    },
    async getVerifiedCustomerContext() {
      return {
        userId: 'user-1',
        displayName: 'Alex Subscriber',
        email: 'alex@acme.test',
        isExistingCustomer: true,
        subscriberId: 'sub-1',
        subscriberType: 'ORGANIZATION',
        organizationName: 'Acme Operations',
        organizations: [
          { tenantId: 'tenant-1', tenantCode: 'ACME', tenantName: 'Acme Operations', status: 'ACTIVE', subscriberId: 'sub-1' },
        ],
      };
    },
    async submitPublicSalesRequest(input) {
      options.onSubmit?.(input);
      return {
        id: 'sr-9001',
        requestNumber: 'SRQ-2026-0001',
        status: 'NEW',
        applicationName: 'Nexa Workspace Suite',
        packageName: 'Business',
        billingCycle: input.billingCycle,
        requestedSeats: input.requestedSeats,
        quotedPrice: input.expectedPrice ?? 240,
        currency: 'USD',
        createdAt: '2026-12-04T00:00:00Z',
      };
    },
    async revalidateSubscriptionPackage(req) {
      return this.revalidatePublicPackage(req);
    },
    async getAuthenticatedTenantContext() {
      throw new Error('Unused');
    },
    async submitSubscriptionRequest() {
      throw new Error('Unused');
    },
  };
}

describe('Host-themed public product requests', () => {
  it('applies iframe postMessage host theme from exact allowlisted origin and ignores untrusted origins', async () => {
    const { container } = render(
      <PublicProductMicroUiApp
        configContext={PROD_CONFIG_CONTEXT}
        initialProductId="app-suite-1"
        apiServiceFactory={() => buildApiService({ authenticated: false })}
      />,
    );

    expect(await screen.findByText('Nexa Workspace Suite')).toBeInTheDocument();
    const root = container.querySelector('.nexa-pricing-root') as HTMLElement;

    // Untrusted origin is ignored
    fireEvent(
      window,
      new MessageEvent('message', {
        origin: 'https://untrusted.example.com',
        data: { type: 'NEXA_HOST_THEME', theme: { navy: '#990000' } },
      }),
    );
    expect(root.style.getPropertyValue('--nexa-pricing-navy')).toBe('#0d2144');

    // Exact allowlisted origin applies host theme
    fireEvent(
      window,
      new MessageEvent('message', {
        origin: 'https://partner.example.com',
        data: { type: 'NEXA_HOST_THEME', theme: { navy: '#065f46', backgroundType: 'transparent' } },
      }),
    );
    await waitFor(() => {
      expect(root.style.getPropertyValue('--nexa-pricing-navy')).toBe('#065f46');
      expect(root.style.getPropertyValue('--nexa-pricing-bg-css')).toBe('transparent');
    });
  });

  it('supports anonymous New Customer Individual & Business submission returning server Request Number', async () => {
    const onSubmit = vi.fn();
    render(
      <PublicProductMicroUiApp
        configContext={PROD_CONFIG_CONTEXT}
        initialProductId="app-suite-1"
        apiServiceFactory={() => buildApiService({ authenticated: false, onSubmit })}
      />,
    );

    expect(await screen.findByText('Nexa Workspace Suite')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Request subscription' }));
    expect(await screen.findByRole('dialog')).toBeInTheDocument();

    // Switch to Individual and submit anonymously
    fireEvent.click(screen.getByRole('button', { name: 'Individual' }));
    fireEvent.change(screen.getByLabelText(/Full Name/i), { target: { value: 'Sam Individual' } });
    fireEvent.change(screen.getByLabelText(/Email Address/i), { target: { value: 'sam@individual.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Submit Request' }));

    expect(await screen.findByText('SRQ-2026-0001')).toBeInTheDocument();
    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({
        customerMode: 'NEW_CUSTOMER',
        accountType: 'INDIVIDUAL',
        contactName: 'Sam Individual',
        contactEmail: 'sam@individual.test',
      }),
    );
  });

  it('verifies Existing Customer email (missing -> exact message; found -> sign-in -> loads verified org -> submits)', async () => {
    const onSubmit = vi.fn();
    render(
      <PublicProductMicroUiApp
        configContext={PROD_CONFIG_CONTEXT}
        initialProductId="app-suite-1"
        apiServiceFactory={() => buildApiService({ authenticated: false, onSubmit })}
      />,
    );

    expect(await screen.findByText('Nexa Workspace Suite')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Request subscription' }));
    expect(await screen.findByRole('dialog')).toBeInTheDocument();

    // Switch to Existing Customer
    fireEvent.click(screen.getByRole('button', { name: 'Existing Customer' }));
    const emailInput = screen.getByLabelText(/Account Email/i);

    // 1. Missing email displays exact message
    fireEvent.change(emailInput, { target: { value: 'missing@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Verify Email' }));
    expect(
      await screen.findByText('Email not found. Check your email or continue as a new customer.'),
    ).toBeInTheDocument();

    // 2. Found email displays password & provider sign-in, then loads verified organization and submits
    fireEvent.change(emailInput, { target: { value: 'alex@acme.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Verify Email' }));
    expect(await screen.findByRole('button', { name: 'Continue with Google' })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText(/Password/i), { target: { value: 'Secret123!' } });
    fireEvent.click(screen.getByRole('button', { name: 'Sign In & Continue' }));

    expect(await screen.findByDisplayValue('Acme Operations')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Submit Request' }));
    expect(await screen.findByText('SRQ-2026-0001')).toBeInTheDocument();
    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({
        customerMode: 'EXISTING_CUSTOMER',
        selectedTenantId: 'tenant-1',
      }),
    );
  });

  it('requires explicit confirmation when server revalidation reports a price change', async () => {
    window.history.replaceState(
      {},
      '',
      '/products/index.html?productId=app-suite-1&package=BUSINESS&billingCycle=YEARLY&action=request',
    );

    render(
      <PublicProductMicroUiApp
        configContext={PROD_CONFIG_CONTEXT}
        apiServiceFactory={() =>
          buildApiService({
            authenticated: false,
            revalidation: {
              priceChanged: true,
              currentPrice: 280,
              message: 'Package price updated to USD 280.00.',
            },
          })
        }
      />,
    );

    expect(await screen.findByText('Pricing Updated on Server')).toBeInTheDocument();
    const submitBtn = screen.getByRole('button', { name: 'Submit Request' });
    expect(submitBtn).toBeDisabled();

    fireEvent.click(screen.getByRole('checkbox'));
    await waitFor(() => expect(submitBtn).toBeEnabled());
  });

  it('shows unavailable message for unapproved 404 product', async () => {
    render(
      <PublicProductMicroUiApp
        configContext={PROD_CONFIG_CONTEXT}
        initialProductId="unapproved-id"
        apiServiceFactory={() => buildApiService({ authenticated: false, notFound: true })}
      />,
    );

    expect(
      await screen.findByText(/not published or has not been approved for public display/i),
    ).toBeInTheDocument();
  });
});
