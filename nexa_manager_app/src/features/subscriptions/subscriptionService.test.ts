import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { SubscriptionService } from './subscriptionService';

describe('SubscriptionService', () => {
  it('unwraps central .NET API envelopes for subscriptions and allocations', async () => {
    const sub = { id: 'subscription-1', applicationId: 'app-1', tenantId: 'tenant-1', packageId: 'package-1', status: 'ACTIVE', licensedUserLimit: 5, subscriptionStart: '2026-11-29T00:00:00Z' };
    const central = {
      get: vi.fn((url: string) => (
        url === '/api/v1/subscriptions'
          ? { data: { success: true, data: [sub], error: null } }
          : { data: { success: true, data: [], error: null } }
      )),
      post: vi.fn((url: string) => (
        url === '/api/v1/subscriptions'
          ? { data: { success: true, data: sub, error: null } }
          : { data: { success: true, data: { id: 'allocation-1', allocationStatus: 'ACTIVE' }, error: null } }
      )),
    } as unknown as AxiosInstance;

    const service = new SubscriptionService(central);

    await expect(service.list('app-1')).resolves.toEqual([sub]);
    await expect(service.create({ applicationId: 'app-1', tenantId: 'tenant-1', packageId: 'package-1', subscriptionStart: '2026-11-29T00:00:00Z' })).resolves.toMatchObject({ id: 'subscription-1' });
    await expect(service.listAllocations('app-1')).resolves.toEqual([]);
  });

  it('remains compatible with raw array responses', async () => {
    const central = {
      get: vi.fn(() => ({ data: [] })),
    } as unknown as AxiosInstance;
    const service = new SubscriptionService(central);

    await expect(service.list('app-1')).resolves.toEqual([]);
  });
});
