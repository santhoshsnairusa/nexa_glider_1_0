export interface PackageRecord {
  id: string;
  applicationId: string;
  packageCode: string;
  packageName: string;
  description?: string | null;
  shortDescription?: string | null;
  tier: string;
  publicationStatus: string;
  status: string;
  displayOrder: number;
  isHighlighted: boolean;
  minimumUsers: number;
  maximumUsers: number;
  trialDays: number;
  monthlyPrice?: number | null;
  annualPrice?: number | null;
  currency?: string | null;
  billingCycle: string;
  pricingModel: string;
  entitlements?: Array<Record<string, unknown>>;
  features?: Array<Record<string, unknown>>;
  prices?: Array<Record<string, unknown>>;
  _count?: { subscriptions: number };
}

export interface CreatePackageRequest {
  applicationId: string;
  packageCode?: string;
  packageName: string;
  tier?: string;
  description?: string;
  shortDescription?: string;
  displayOrder?: number;
  isHighlighted?: boolean;
  minimumUsers?: number;
  maximumUsers?: number;
  trialDays?: number;
  status?: string;
  publicationStatus?: string;
  monthlyPrice?: number;
  annualPrice?: number;
  currency?: string;
  billingCycle?: string;
  pricingModel?: string;
}

export interface UpdatePackageRequest {
  packageName?: string;
  tier?: string;
  description?: string;
  shortDescription?: string;
  displayOrder?: number;
  isHighlighted?: boolean;
  minimumUsers?: number;
  maximumUsers?: number;
  trialDays?: number;
  status?: string;
  publicationStatus?: string;
  monthlyPrice?: number;
  annualPrice?: number;
  currency?: string;
  billingCycle?: string;
  pricingModel?: string;
}

export interface PublicPricingResult {
  application: { id: string; code: string; name: string };
  publication?: { version: number; publishedAt: string } | null;
  tiers: string[];
  packages: Array<Record<string, unknown>>;
  features: Array<Record<string, unknown>>;
}
