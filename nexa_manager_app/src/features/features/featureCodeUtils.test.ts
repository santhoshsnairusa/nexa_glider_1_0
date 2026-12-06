import { describe, expect, it } from 'vitest';
import { generateFeatureCode, getFeatureTypePrefix, mergeFeatureSuggestions } from './featureCodeUtils';

describe('featureCodeUtils', () => {
  it('derives 3 to 4 letter prefixes from feature types', () => {
    expect(getFeatureTypePrefix('BOOLEAN')).toBe('BOOL');
    expect(getFeatureTypePrefix('FEATURE')).toBe('FEAT');
    expect(getFeatureTypePrefix('MODULE')).toBe('MOD');
    expect(getFeatureTypePrefix('SUB_FEATURE')).toBe('SUBF');
    expect(getFeatureTypePrefix('NUMERIC_LIMIT')).toBe('NUM');
    expect(getFeatureTypePrefix('STORAGE_LIMIT')).toBe('STOR');
    expect(getFeatureTypePrefix('APPLICATION')).toBe('APP');
    expect(getFeatureTypePrefix('CATEGORY')).toBe('CAT');
    expect(getFeatureTypePrefix('CUSTOM_TYPE')).toBe('CUST');
  });

  it('auto-generates next sequential code for the selected feature type', () => {
    expect(generateFeatureCode('BOOLEAN', [])).toBe('BOOL-0001');
    expect(generateFeatureCode('BOOLEAN', ['BOOL-0001', 'BOOL-0003', 'FEAT-0010'])).toBe('BOOL-0004');
    expect(generateFeatureCode('MODULE', ['MOD-0002'])).toBe('MOD-0003');
  });

  it('merges and deduplicates suggestions for the selected feature type', () => {
    const merged = mergeFeatureSuggestions(
      [
        { featureName: 'AI Smart Chat', description: 'Assistant', featureType: 'FEATURE', category: 'CORE' },
        { featureName: 'Storage Quota', description: 'Quota', featureType: 'STORAGE_LIMIT', category: 'LIMITS' },
      ],
      [
        {
          id: 'f-1',
          applicationId: 'app-1',
          featureCode: 'FEAT-0001',
          featureName: 'ai smart chat',
          description: 'Duplicate case',
          category: 'CORE',
          featureType: 'FEATURE',
          displayOrder: 1,
          isPubliclyVisible: true,
          isAvailableForSubscription: true,
          isIndependentlySellable: false,
          isOptionalAddon: false,
          isActive: true,
          status: 'ACTIVE',
        },
        {
          id: 'f-2',
          applicationId: 'app-1',
          featureCode: 'FEAT-0002',
          featureName: 'Analytics Export',
          description: 'Export CSV',
          category: 'CORE',
          featureType: 'FEATURE',
          displayOrder: 2,
          isPubliclyVisible: true,
          isAvailableForSubscription: true,
          isIndependentlySellable: false,
          isOptionalAddon: false,
          isActive: true,
          status: 'ACTIVE',
        },
      ],
      'FEATURE',
    );

    expect(merged.map((item) => item.featureName)).toEqual(['AI Smart Chat', 'Analytics Export']);
  });
});
