import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { ReleaseService } from './releaseService';

function fakeClient() {
  const release = {
    id: 'release-1', applicationId: 'app-1', version: '1.0.0', status: 'PLANNED',
    createdByUserId: 'user-1', createdAt: '2026-11-29T00:00:00Z', updatedAt: '2026-11-29T00:00:00Z',
    environment: 'PRODUCTION', isPublic: false,
  };
  return {
    client: {
      get: vi.fn(() => ({ data: { data: [release] } })),
      post: vi.fn(() => ({ data: { data: release } })),
      patch: vi.fn(() => ({ data: { data: release } })),
    } as unknown as AxiosInstance,
    release,
  };
}

describe('ReleaseService', () => {
  it('unwraps list and create envelopes', async () => {
    const { client, release } = fakeClient();
    const service = new ReleaseService(client);

    await expect(service.list('app-1')).resolves.toEqual([release]);
    await expect(service.create('app-1', { version: '1.0.0' })).resolves.toEqual(release);
  });

  it('unwraps publish and rollback envelopes', async () => {
    const { client, release } = fakeClient();
    client.post = vi.fn()
      .mockResolvedValueOnce({ data: { data: release } })
      .mockResolvedValueOnce({ data: { data: { release } } });
    const service = new ReleaseService(client);

    await expect(service.publish('app-1', 'release-1')).resolves.toEqual(release);
    await expect(service.rollback('app-1', 'release-1')).resolves.toEqual(release);
  });
});
