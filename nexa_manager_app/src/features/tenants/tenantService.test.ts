import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { TenantService } from './tenantService';

describe('TenantService', () => {
  it('unwraps tenant and membership envelope variants', async () => {
    const tenant = { id: 'tenant-1', name: 'Acme', status: 'ACTIVE' };
    const membership = { id: 'membership-1', tenantId: 'tenant-1', userId: 'user-1', status: 'ACTIVE' };
    const client = {
      get: vi.fn()
        .mockResolvedValueOnce({ data: { data: [tenant] } })
        .mockResolvedValueOnce({ data: { data: [membership] } }),
      post: vi.fn(() => ({ data: { data: tenant } })),
    } as unknown as AxiosInstance;
    const service = new TenantService(client);

    await expect(service.listTenants()).resolves.toEqual([tenant]);
    await expect(service.listMemberships('user-1')).resolves.toEqual([membership]);
  });

  it('passes role IDs to application allocation endpoint', async () => {
    const put = vi.fn(() => ({ data: { data: { applicationId: 'app-1', status: 'ACTIVE' } } }));
    const client = { put } as unknown as AxiosInstance;
    const service = new TenantService(client);

    await expect(service.allocateApplication('user-1', 'app-1', { roleIds: ['role-1', 'role-2'] }))
      .resolves.toMatchObject({ applicationId: 'app-1', status: 'ACTIVE' });
    expect(put).toHaveBeenCalledWith(
      '/api/users/user-1/applications/app-1/allocation',
      { roleIds: ['role-1', 'role-2'] },
    );
  });
});
