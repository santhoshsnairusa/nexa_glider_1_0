import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { ApplicationService } from './applicationService';

function client(get: (url?: string, config?: unknown) => unknown, post?: () => unknown, patch?: () => unknown) {
  return {
    get: vi.fn(get),
    post: vi.fn(post ?? (() => ({ data: { data: null } }))),
    patch: vi.fn(patch ?? (() => ({ data: { success: true, data: null } }))),
  } as unknown as AxiosInstance;
}

describe('ApplicationService', () => {
  it('uses the central API for list, detail, and atomic update with userIds', async () => {
    const application = { id: 'app-1', code: 'NEX-PROJECT-00001', name: 'Atlas', status: 'DRAFT', ownerId: 'owner-1' };
    const central = client(
      (url?: string) => url?.includes('/app-1')
        ? { data: { success: true, data: application, error: null } }
        : { data: [application] },
      undefined,
      () => ({ data: { success: true, data: { ...application, name: 'Atlas 2' }, error: null } }),
    );
    const service = new ApplicationService(central);

    await expect(service.list('Atlas')).resolves.toEqual([application]);
    await expect(service.getById('app-1')).resolves.toEqual(application);
    await expect(service.update('app-1', { name: 'Atlas 2', userIds: ['user-1', 'user-2'] }))
      .resolves.toEqual({ ...application, name: 'Atlas 2' });

    expect(central.get).toHaveBeenCalledWith('/api/applications/app-1');
    expect(central.patch).toHaveBeenCalledWith('/api/applications/app-1', { name: 'Atlas 2', userIds: ['user-1', 'user-2'] });
  });

  it('unwraps the centralized create response envelope', async () => {
    const application = { id: 'app-2', code: 'NEX-PRODUCT-00001', name: 'Glider', status: 'DRAFT', ownerId: 'owner-2' };
    const central = client(
      () => ({ data: [] }),
      () => ({ data: { success: true, data: application, error: null } }),
    );
    const service = new ApplicationService(central);

    await expect(service.create({ name: 'Glider', ownerId: 'owner-2' })).resolves.toEqual(application);
  });

  it('loads existing application users and searches scoped eligible users from the central API', async () => {
    const userRows = [
      { id: 'row-1', applicationId: 'app-1', nexaAuthUserId: 'user-1', email: 'one@nexa.test', displayName: 'User One' },
      { id: 'row-2', applicationId: 'app-1', nexaAuthUserId: 'user-2', email: 'two@nexa.test', displayName: 'User Two' },
    ];
    const eligiblePage = {
      items: [{ id: 'user-3', email: 'three@nexa.test', displayName: 'User Three' }],
      page: 1,
      pageSize: 25,
      totalCount: 1,
    };
    const central = client((url?: string) => (
      url?.includes('/users/eligible')
        ? { data: { success: true, data: eligiblePage } }
        : { data: { success: true, data: userRows } }
    ));
    const service = new ApplicationService(central);

    await expect(service.listUsers('app-1')).resolves.toEqual(userRows);
    await expect(service.listUserIds('app-1')).resolves.toEqual(['user-1', 'user-2']);
    await expect(service.searchEligibleUsers('app-1', 'three', 1, 25)).resolves.toEqual(eligiblePage);

    expect(central.get).toHaveBeenCalledWith('/api/apps/app-1/users');
    expect(central.get).toHaveBeenCalledWith('/api/apps/app-1/users/eligible', {
      params: { query: 'three', page: 1, pageSize: 25 },
    });
  });
});
