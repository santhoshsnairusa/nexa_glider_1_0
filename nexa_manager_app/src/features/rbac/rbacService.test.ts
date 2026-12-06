import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { RbacService } from './rbacService';

describe('RbacService', () => {
  it('unwraps roles and user assignments', async () => {
    const role = { id: 'role-1', code: 'NEXA_APPS_ADMIN', name: 'Apps Admin', scope: 'PLATFORM', isActive: true, permissions: ['APPLICATION_ASSIGN_USER'] };
    const assignment = { id: 'assignment-1', userId: 'user-1', roleId: 'role-1', roleCode: 'NEXA_APPS_ADMIN', scopeType: 'PLATFORM', effectiveAt: '2026-11-29T00:00:00Z', status: 'ACTIVE' };
    const client = {
      get: vi.fn()
        .mockResolvedValueOnce({ data: { data: [role] } })
        .mockResolvedValueOnce({ data: { data: [assignment] } }),
    } as unknown as AxiosInstance;
    const service = new RbacService(client);

    await expect(service.listRoles()).resolves.toEqual([role]);
    await expect(service.listUserRoles('user-1')).resolves.toEqual([assignment]);
  });

  it('sends role scope and audit filters', async () => {
    const post = vi.fn(() => ({ data: { data: { id: 'assignment-1' } } }));
    const get = vi.fn(() => ({ data: { data: [] } }));
    const client = { post, get } as unknown as AxiosInstance;
    const service = new RbacService(client);

    await service.assignRole('user-1', { roleId: 'role-1', scopeType: 'APPLICATION', applicationId: 'app-1', reason: 'Grant access' });
    await service.searchAudit({ applicationId: 'app-1', eventType: 'ROLE_ASSIGNMENT', page: 2, pageSize: 25 });

    expect(post).toHaveBeenCalledWith('/api/auth/users/user-1/roles', {
      roleId: 'role-1', scopeType: 'APPLICATION', applicationId: 'app-1', reason: 'Grant access',
    });
    expect(get).toHaveBeenCalledWith('/api/auth/audit/search', {
      params: expect.objectContaining({ applicationId: 'app-1', eventType: 'ROLE_ASSIGNMENT', page: 2, pageSize: 25 }),
    });
  });
});
