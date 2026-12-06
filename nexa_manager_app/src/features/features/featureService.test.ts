import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { FeatureService } from './featureService';

describe('FeatureService', () => {
  it('unwraps feature list and creation envelopes', async () => {
    const feature = {
      id: 'feature-1', applicationId: 'app-1', featureCode: 'API_ACCESS', featureName: 'API Access',
      category: 'CORE', featureType: 'BOOLEAN', displayOrder: 1, isPubliclyVisible: true,
      isAvailableForSubscription: true, isIndependentlySellable: false, isOptionalAddon: false,
      isActive: true, status: 'ACTIVE', createdBy: 'user-1', updatedBy: 'user-1',
      createdAt: '2026-11-29T00:00:00Z', updatedAt: '2026-11-29T00:00:00Z',
    };
    const client = {
      get: vi.fn(() => ({ data: { data: { features: [feature], categories: [] } } })),
      post: vi.fn(() => ({ data: { data: feature } })),
      put: vi.fn(() => ({ data: { data: feature } })),
      delete: vi.fn(() => ({ data: { data: { feature } } })),
    } as unknown as AxiosInstance;
    const service = new FeatureService(client);

    await expect(service.list('app-1')).resolves.toEqual({ features: [feature], categories: [] });
    await expect(service.create('app-1', { featureCode: 'API_ACCESS', featureName: 'API Access' })).resolves.toEqual(feature);
  });

  it('fetches feature suggestions by feature type', async () => {
    const suggestions = [
      { featureName: 'AI-Powered Smart Chat', description: 'Chat', featureType: 'FEATURE', category: 'CORE' },
    ];
    const get = vi.fn(() => ({ data: { data: suggestions } }));
    const service = new FeatureService({ get } as unknown as AxiosInstance);

    await expect(service.listSuggestions('app-1', 'FEATURE')).resolves.toEqual(suggestions);
    expect(get).toHaveBeenCalledWith('/api/apps/app-1/features/suggestions', {
      params: { featureType: 'FEATURE' },
    });
  });
});
