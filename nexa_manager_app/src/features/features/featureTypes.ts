export interface FeatureCategoryRecord {
  id: string;
  applicationId: string;
  categoryCode: string;
  categoryName: string;
  description?: string | null;
  displayOrder: number;
  createdAt: string;
  updatedAt: string;
}

export interface FeatureRecord {
  id: string;
  applicationId: string;
  featureCode: string;
  featureName: string;
  description?: string | null;
  category: string;
  categoryId?: string | null;
  featureType: string;
  displayOrder: number;
  icon?: string | null;
  isPubliclyVisible: boolean;
  isAvailableForSubscription: boolean;
  isIndependentlySellable: boolean;
  isOptionalAddon: boolean;
  defaultUnit?: string | null;
  isActive: boolean;
  parentFeatureId?: string | null;
  status: string;
}

export interface FeatureSuggestionRecord {
  featureName: string;
  description?: string | null;
  featureType: string;
  category: string;
  defaultUnit?: string | null;
}

export interface CreateFeatureRequest {
  featureCode?: string;
  featureName: string;
  description?: string;
  category?: string;
  categoryId?: string;
  featureType?: string;
  parentFeatureId?: string;
  displayOrder?: number;
  icon?: string;
  status?: 'DRAFT' | 'ACTIVE' | 'INACTIVE';
  isPubliclyVisible?: boolean;
  isAvailableForSubscription?: boolean;
  isIndependentlySellable?: boolean;
  isOptionalAddon?: boolean;
  defaultUnit?: string;
}

export interface UpdateFeatureRequest {
  featureName?: string;
  description?: string;
  category?: string;
  categoryId?: string | null;
  featureType?: string;
  parentFeatureId?: string | null;
  displayOrder?: number;
  icon?: string;
  status?: 'DRAFT' | 'ACTIVE' | 'INACTIVE';
  isPubliclyVisible?: boolean;
  isAvailableForSubscription?: boolean;
  isIndependentlySellable?: boolean;
  isOptionalAddon?: boolean;
  defaultUnit?: string | null;
}
