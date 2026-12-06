import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { PackageService } from './packageService';

describe('PackageService', () => {
  it('unwraps package list and publication result', async () => {
    const pkg = { id: 'package-1', applicationId: 'app-1', packageCode: 'BASIC', packageName: 'Basic', tier: 'BASIC', status: 'ACTIVE', publicationStatus: 'DRAFT', displayOrder: 1, isHighlighted: false, minimumUsers: 1, maximumUsers: 10, trialDays: 0, billingCycle: 'MONTHLY', pricingModel: 'FLAT_RATE' };
    const client = {
      get: vi.fn(() => ({ data: [pkg] })),
      post: vi.fn(() => ({ data: { success: true, version: 1 } })),
      put: vi.fn(() => ({ data: pkg })),
      delete: vi.fn(() => ({ data: { success: true } })),
    } as unknown as AxiosInstance;
    const service = new PackageService(client);

    await expect(service.list('app-1')).resolves.toEqual([pkg]);
    await expect(service.publish('app-1', 'Initial')).resolves.toEqual({ success: true, version: 1 });
  });

  it('returns null for unpublished public pricing', async () => {
    const error = { response: { status: 404 } };
    const client = {
      get: vi.fn(() => Promise.reject(error)),
    } as unknown as AxiosInstance;
    const service = new PackageService(client);

    await expect(service.publicPricing('app-1')).resolves.toBeNull();
  });
});
