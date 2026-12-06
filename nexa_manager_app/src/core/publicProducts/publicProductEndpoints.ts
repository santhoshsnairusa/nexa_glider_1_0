export const PUBLIC_PRODUCT_ENDPOINTS = {
  catalog: 'api/v1/public/applications',
  applicationDetail: (applicationId: string) =>
    `api/v1/public/applications/${encodeURIComponent(applicationId)}`,
  applicationPricing: (applicationId: string) =>
    `api/v1/public/applications/${encodeURIComponent(applicationId)}/pricing`,
  applicationPricingMatrix: (applicationId: string) =>
    `api/v1/public/applications/${encodeURIComponent(applicationId)}/pricing-matrix`,
  dashboardContext: 'api/apps/dashboard/context',
  mySubscribers: 'api/apps/onboarding/my-subscribers',
  revalidateSubscriptionPackage: 'api/apps/onboarding/subscription-requests/revalidate',
  registerSubscriber: 'api/apps/onboarding/subscribers',
  registerTenant: 'api/apps/onboarding/tenants',
  submitTenantApplicationRequests: (tenantId: string) =>
    `api/apps/onboarding/tenants/${encodeURIComponent(tenantId)}/application-requests`,
  publicRevalidatePackage: 'api/v1/public/sales-requests/revalidate',
  submitPublicSalesRequest: 'api/v1/public/sales-requests',
  verifiedCustomerContext: 'api/apps/sales-requests/customer-context',
  lookupEmail: 'api/auth/lookup-email',
  authLogin: 'api/auth/login',
  externalProviderChallenge: (provider: string) =>
    `api/auth/external/${encodeURIComponent(provider)}/challenge`,
} as const;
