export interface PublicCatalogProductDto {
  id: string;
  code: string;
  name: string;
  logo?: string | null;
  description?: string | null;
  category?: string | null;
  productType?: string | null;
  publicVersion?: string | null;
  releaseDate?: string | null;
  pricingPublished: boolean;
  startingPrice?: number | null;
  currency?: string | null;
}

export interface PublicCatalogResponseDto {
  products: PublicCatalogProductDto[];
  categories: string[];
  productTypes: string[];
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}

export interface PublicApplicationFeatureDto {
  id?: string;
  featureCode?: string;
  code?: string;
  featureName?: string;
  name?: string;
  description?: string | null;
  category?: string | null;
  categoryName?: string | null;
}

export interface PublicApplicationServiceDto {
  id?: string;
  serviceCode?: string;
  serviceName?: string;
  name?: string;
  description?: string | null;
  category?: string | null;
  pricingModel?: string | null;
  basePrice?: number | null;
  currency?: string | null;
  billingUnit?: string | null;
}

export interface PublicBundledApplicationDto {
  id?: string;
  code?: string;
  name?: string;
  description?: string | null;
  logo?: string | null;
  iconUrl?: string | null;
}

export interface PublicApplicationDetailResponseDto {
  application: {
    id: string;
    code: string;
    name: string;
    logo?: string | null;
    description?: string | null;
    overview?: string | null;
    category?: string | null;
    productType?: string | null;
    currentVersion?: string | null;
    releaseDate?: string | null;
    releaseNotes?: string | null;
    screenshots?: unknown;
    documentationLinks?: unknown;
    allowSelfSubscribe: boolean;
    hasPublishedPricing: boolean;
  };
  features: PublicApplicationFeatureDto[];
  services: PublicApplicationServiceDto[];
  bundledApplications: PublicBundledApplicationDto[];
}

export interface PublicPackageEntitlementDto {
  featureId?: string;
  featureCode?: string;
  featureName?: string;
  description?: string | null;
  included?: boolean;
  isIncluded?: boolean;
  limitValue?: string | number | null;
  limitUnit?: string | null;
  displayValue?: string | null;
  quota?: string | number | null;
  notes?: string | null;
}

export interface PublicPricingPackageDto {
  id: string;
  code?: string;
  packageCode?: string;
  name?: string;
  packageName?: string;
  tier?: string;
  displayOrder?: number;
  price?: number | null;
  monthlyPrice?: number | null;
  annualPrice?: number | null;
  originalMonthlyPrice?: number | null;
  originalAnnualPrice?: number | null;
  currency?: string | null;
  pricingModel?: string | null;
  billingCycle?: string | null;
  annualDiscountPercent?: number | null;
  description?: string | null;
  shortDescription?: string | null;
  featuresCsv?: string | null;
  minimumUsers?: number | null;
  maximumUsers?: number | null;
  minimumSeats?: number | null;
  setupFee?: number | null;
  taxConfigReference?: string | null;
  renewalTerms?: string | null;
  cancellationTerms?: string | null;
  recommendationBadge?: string | null;
  promotionLabel?: string | null;
  usageHighlight?: string | null;
  isHighlighted?: boolean;
  trialDays?: number | null;
  includedApplications?: PublicBundledApplicationDto[];
  entitlements?: PublicPackageEntitlementDto[];
}

export interface PublicPricingResponseDto {
  application: Record<string, unknown>;
  publication?: {
    version?: number;
    publishedAt?: string;
  } | null;
  tiers: string[];
  packages: PublicPricingPackageDto[];
  features: PublicApplicationFeatureDto[];
}

export interface PublicCatalogFilter {
  search?: string;
  category?: string;
  type?: string;
  sort?: string;
  page?: number;
  pageSize?: number;
}
