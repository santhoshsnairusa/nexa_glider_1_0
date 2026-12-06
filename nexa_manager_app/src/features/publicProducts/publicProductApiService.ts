import { TokenManager } from '../../core/auth/tokenManager';
import {
  createFetchHttpClient,
  HttpFetchError,
  type IFetchHttpClient,
} from '../../core/http/createFetchHttpClient';
import { PUBLIC_PRODUCT_ENDPOINTS } from '../../core/publicProducts/publicProductEndpoints';
import type { PublicProductUrlResolver } from '../../core/publicProducts/urlResolver';
import type { UserDashboardContext } from '../dashboard/dashboardContextTypes';
import type { BillingCycle } from './pricingCalculations';
import type {
  PublicApplicationDetailResponseDto,
  PublicCatalogFilter,
  PublicCatalogResponseDto,
  PublicPricingResponseDto,
} from './publicProductTypes';

export interface PackageRevalidationRequestDto {
  applicationId: string;
  packageId: string;
  billingCycle: BillingCycle;
  requestedSeats?: number;
  expectedPrice?: number | null;
  expectedCurrency?: string | null;
}

export interface PackageRevalidationResponseDto {
  eligible: boolean;
  priceChanged: boolean;
  applicationName?: string | null;
  packageCode?: string | null;
  packageName?: string | null;
  pricingModel?: string | null;
  billingCycle: string;
  currentPrice?: number | null;
  currentMonthlyPrice?: number | null;
  currentAnnualPrice?: number | null;
  currency: string;
  minimumSeats: number;
  maximumUsers: number;
  trialDays: number;
  reasonCode?: string | null;
  message?: string | null;
}

export interface EmailLookupResponseDto {
  found: boolean;
  hasPassword: boolean;
  providers: string[];
  message?: string | null;
}

export interface VerifiedCustomerOrganizationDto {
  tenantId: string;
  tenantCode: string;
  tenantName: string;
  status: string;
  subscriberId?: string | null;
}

export interface VerifiedCustomerContextDto {
  userId: string;
  displayName: string;
  email: string;
  isExistingCustomer: boolean;
  subscriberId?: string | null;
  subscriberType?: string | null;
  organizationName?: string | null;
  organizations: VerifiedCustomerOrganizationDto[];
}

export interface PublicSalesRequestSubmissionInputDto {
  applicationId: string;
  packageId: string;
  billingCycle: BillingCycle;
  requestedSeats: number;
  expectedPrice?: number | null;
  expectedCurrency?: string | null;
  customerMode: 'NEW_CUSTOMER' | 'EXISTING_CUSTOMER';
  accountType: 'BUSINESS' | 'INDIVIDUAL';
  businessName?: string;
  contactName?: string;
  contactEmail: string;
  contactPhone?: string;
  contactDetails?: string;
  notes?: string;
  source?: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED';
  selectedTenantId?: string;
  idempotencyKey?: string;
}

export interface PublicSalesRequestConfirmationDto {
  id: string;
  requestNumber: string;
  status: string;
  applicationName: string;
  packageName: string;
  billingCycle: string;
  requestedSeats: number;
  quotedPrice?: number | null;
  currency: string;
  createdAt: string;
}

export interface UserTenantOptionDto {
  tenantId: string;
  tenantCode: string;
  tenantName: string;
  status: string;
  canRequestApplications: boolean;
}

export interface AuthenticatedTenantContextDto {
  userDisplayName?: string | null;
  userEmail?: string | null;
  subscriberId?: string | null;
  tenants: UserTenantOptionDto[];
}

export interface SubscriptionRequestSubmissionInputDto {
  applicationId: string;
  packageId: string;
  billingCycle: BillingCycle;
  requestedSeats: number;
  expectedPrice?: number | null;
  expectedCurrency?: string | null;
  tenantMode: 'existing' | 'create';
  tenantId?: string;
  subscriberId?: string;
  subscriberType?: 'ORGANIZATION' | 'INDIVIDUAL';
  newTenantName?: string;
  newTenantCode?: string;
  contactName: string;
  contactEmail: string;
  notes?: string;
}

export interface SubscriptionRequestSubmissionResultDto {
  requestId: string;
  status: string;
  tenantId?: string;
}

interface ApiEnvelope<T> {
  success: boolean;
  data: T;
  error?: { code?: string; message?: string } | null;
}

interface SubscriberSummaryDto {
  id: string;
  status: string;
}

interface ApplicationRequestSummaryDto {
  id: string;
  status: string;
  tenantId?: string;
}

interface RegistrationSubmissionResponseDto {
  subscriber?: { id: string } | null;
  tenant?: { id: string } | null;
  applicationRequests?: ApplicationRequestSummaryDto[];
}

export interface IPublicProductApiService {
  listProducts(filter?: PublicCatalogFilter, signal?: AbortSignal): Promise<PublicCatalogResponseDto>;
  getProductDetail(applicationId: string, signal?: AbortSignal): Promise<PublicApplicationDetailResponseDto>;
  getProductPricing(applicationId: string, signal?: AbortSignal): Promise<PublicPricingResponseDto | null>;
  isAuthenticated(): boolean;
  revalidatePublicPackage(
    request: PackageRevalidationRequestDto,
    signal?: AbortSignal,
  ): Promise<PackageRevalidationResponseDto>;
  lookupCustomerEmail(email: string, signal?: AbortSignal): Promise<EmailLookupResponseDto>;
  signInWithPassword(email: string, password: string): Promise<void>;
  getVerifiedCustomerContext(signal?: AbortSignal): Promise<VerifiedCustomerContextDto>;
  submitPublicSalesRequest(
    input: PublicSalesRequestSubmissionInputDto,
  ): Promise<PublicSalesRequestConfirmationDto>;
  revalidateSubscriptionPackage(
    request: PackageRevalidationRequestDto,
    signal?: AbortSignal,
  ): Promise<PackageRevalidationResponseDto>;
  getAuthenticatedTenantContext(signal?: AbortSignal): Promise<AuthenticatedTenantContextDto>;
  submitSubscriptionRequest(
    input: SubscriptionRequestSubmissionInputDto,
  ): Promise<SubscriptionRequestSubmissionResultDto>;
}

export class HttpPublicProductApiService implements IPublicProductApiService {
  private readonly resolver: PublicProductUrlResolver;
  private readonly httpClient: IFetchHttpClient;
  private readonly tokenManager: TokenManager;
  /** Short-lived in-memory bearer token for embedded sign-in (never stored in browser storage). */
  private inMemoryAccessToken: string | null = null;

  constructor(
    resolver: PublicProductUrlResolver,
    httpClient?: IFetchHttpClient,
    tokenManager: TokenManager = new TokenManager(),
  ) {
    this.resolver = resolver;
    this.tokenManager = tokenManager;
    this.httpClient =
      httpClient ??
      createFetchHttpClient({
        getAccessToken: () => this.getEffectiveAccessToken(),
      });
  }

  private getEffectiveAccessToken(): string | null {
    if (this.inMemoryAccessToken) return this.inMemoryAccessToken;
    try {
      return this.tokenManager.getAccessToken();
    } catch {
      return null;
    }
  }

  isAuthenticated(): boolean {
    return Boolean(this.getEffectiveAccessToken());
  }

  async listProducts(filter: PublicCatalogFilter = {}, signal?: AbortSignal): Promise<PublicCatalogResponseDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.catalog, {
      search: filter.search,
      category: filter.category,
      type: filter.type,
      sort: filter.sort,
      page: filter.page ?? 1,
      pageSize: filter.pageSize ?? 9,
    });

    return this.httpClient.getJson<PublicCatalogResponseDto>(url, { signal });
  }

  async getProductDetail(applicationId: string, signal?: AbortSignal): Promise<PublicApplicationDetailResponseDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.applicationDetail(applicationId));
    return this.httpClient.getJson<PublicApplicationDetailResponseDto>(url, { signal });
  }

  async getProductPricing(applicationId: string, signal?: AbortSignal): Promise<PublicPricingResponseDto | null> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.applicationPricing(applicationId));
    try {
      return await this.httpClient.getJson<PublicPricingResponseDto>(url, { signal });
    } catch (error) {
      if (error instanceof HttpFetchError && error.status === 404) {
        return null;
      }
      throw error;
    }
  }

  async revalidatePublicPackage(
    request: PackageRevalidationRequestDto,
    signal?: AbortSignal,
  ): Promise<PackageRevalidationResponseDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.publicRevalidatePackage);
    const envelope = await this.httpClient.postJson<ApiEnvelope<PackageRevalidationResponseDto>>(
      url,
      request,
      { signal },
    );
    return envelope.data;
  }

  async lookupCustomerEmail(email: string, signal?: AbortSignal): Promise<EmailLookupResponseDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.lookupEmail);
    const envelope = await this.httpClient.postJson<ApiEnvelope<EmailLookupResponseDto>>(
      url,
      { email: email.trim() },
      { signal },
    );
    return envelope.data;
  }

  async signInWithPassword(email: string, password: string): Promise<void> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.authLogin);
    const envelope = await this.httpClient.postJson<ApiEnvelope<{ accessToken?: string }>>(
      url,
      { email: email.trim(), password, applicationCode: 'NEX-APPS-MANAGER' },
    );
    const token = envelope.data?.accessToken;
    if (!token) {
      throw new Error('Authentication did not return a valid session token.');
    }
    // Keep token strictly in memory; never persist refresh tokens in browser storage.
    this.inMemoryAccessToken = token;
  }

  async getVerifiedCustomerContext(signal?: AbortSignal): Promise<VerifiedCustomerContextDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.verifiedCustomerContext);
    const envelope = await this.httpClient.getJson<ApiEnvelope<VerifiedCustomerContextDto>>(
      url,
      { signal },
    );
    return envelope.data;
  }

  async submitPublicSalesRequest(
    input: PublicSalesRequestSubmissionInputDto,
  ): Promise<PublicSalesRequestConfirmationDto> {
    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.submitPublicSalesRequest);
    const envelope = await this.httpClient.postJson<ApiEnvelope<PublicSalesRequestConfirmationDto>>(
      url,
      input,
    );
    return envelope.data;
  }

  async revalidateSubscriptionPackage(
    request: PackageRevalidationRequestDto,
    signal?: AbortSignal,
  ): Promise<PackageRevalidationResponseDto> {
    return this.revalidatePublicPackage(request, signal);
  }

  async getAuthenticatedTenantContext(signal?: AbortSignal): Promise<AuthenticatedTenantContextDto> {
    const contextUrl = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.dashboardContext);
    const subscribersUrl = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.mySubscribers);

    const [contextEnv, subscribersEnv] = await Promise.all([
      this.httpClient.getJson<ApiEnvelope<UserDashboardContext>>(contextUrl, { signal }),
      this.httpClient
        .getJson<ApiEnvelope<SubscriberSummaryDto[]>>(subscribersUrl, { signal })
        .catch(() => ({ success: true, data: [] as SubscriberSummaryDto[] })),
    ]);

    const ctx = contextEnv.data;
    const subscribers = Array.isArray(subscribersEnv.data) ? subscribersEnv.data : [];
    const primarySubscriber =
      subscribers.find((s) => s.status?.toUpperCase() === 'ACTIVE') ??
      subscribers.find((s) => s.status?.toUpperCase() === 'PENDING') ??
      subscribers[0];

    const tenants: UserTenantOptionDto[] = (ctx?.tenants ?? []).map((t) => ({
      tenantId: t.tenantId,
      tenantCode: t.tenantCode,
      tenantName: t.tenantName,
      status: t.status,
      canRequestApplications: Boolean(t.isOwner || t.isTenantAdmin || t.canManageSubscriptions),
    }));

    return {
      userDisplayName: ctx?.user?.displayName ?? null,
      userEmail: ctx?.user?.email ?? null,
      subscriberId: primarySubscriber?.id ?? null,
      tenants,
    };
  }

  async submitSubscriptionRequest(
    input: SubscriptionRequestSubmissionInputDto,
  ): Promise<SubscriptionRequestSubmissionResultDto> {
    const applicationSelection = {
      applicationId: input.applicationId,
      packageId: input.packageId,
      billingCycle: input.billingCycle,
      requestedSeats: input.requestedSeats,
      notes: input.notes,
      contactName: input.contactName,
      contactEmail: input.contactEmail,
      expectedPrice: input.expectedPrice,
      expectedCurrency: input.expectedCurrency,
    };

    if (input.tenantMode === 'existing') {
      if (!input.tenantId) {
        throw new Error('Please select an authorized tenant before submitting.');
      }
      const url = this.resolver.apiUrl(
        PUBLIC_PRODUCT_ENDPOINTS.submitTenantApplicationRequests(input.tenantId),
      );
      const envelope = await this.httpClient.postJson<ApiEnvelope<ApplicationRequestSummaryDto[]>>(
        url,
        { applications: [applicationSelection] },
      );
      const created = Array.isArray(envelope.data) ? envelope.data[0] : undefined;
      return {
        requestId: created?.id ?? `REQ-${Date.now()}`,
        status: created?.status ?? 'PENDING',
        tenantId: input.tenantId,
      };
    }

    if (!input.newTenantName?.trim()) {
      throw new Error('New tenant name is required.');
    }

    if (input.subscriberId) {
      const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.registerTenant);
      const envelope = await this.httpClient.postJson<ApiEnvelope<RegistrationSubmissionResponseDto>>(
        url,
        {
          subscriberId: input.subscriberId,
          name: input.newTenantName.trim(),
          code: input.newTenantCode?.trim() || undefined,
          applications: [applicationSelection],
        },
      );
      const createdReq = envelope.data?.applicationRequests?.[0];
      return {
        requestId: createdReq?.id ?? envelope.data?.tenant?.id ?? `REQ-${Date.now()}`,
        status: createdReq?.status ?? 'PENDING',
        tenantId: envelope.data?.tenant?.id,
      };
    }

    const url = this.resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.registerSubscriber);
    const subscriberType = input.subscriberType ?? 'ORGANIZATION';
    const envelope = await this.httpClient.postJson<ApiEnvelope<RegistrationSubmissionResponseDto>>(
      url,
      {
        subscriberType,
        displayName: input.contactName.trim() || input.newTenantName.trim(),
        organizationName: subscriberType === 'ORGANIZATION' ? input.newTenantName.trim() : undefined,
        contactEmail: input.contactEmail.trim(),
        initialTenantName: input.newTenantName.trim(),
        initialTenantCode: input.newTenantCode?.trim() || undefined,
        applications: [applicationSelection],
      },
    );
    const createdReq = envelope.data?.applicationRequests?.[0];
    return {
      requestId:
        createdReq?.id ?? envelope.data?.tenant?.id ?? envelope.data?.subscriber?.id ?? `REQ-${Date.now()}`,
      status: createdReq?.status ?? 'PENDING',
      tenantId: envelope.data?.tenant?.id,
    };
  }
}
