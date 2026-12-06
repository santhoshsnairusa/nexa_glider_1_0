import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { UserDirectoryService } from './userDirectoryService';

describe('UserDirectoryService', () => {
  it('loads the signed-in user from the Auth API', async () => {
    const user = { id: 'user-id', displayName: 'Current user', email: 'current@example.test' };
    const get = vi.fn().mockResolvedValue({ data: { data: user } });
    const service = new UserDirectoryService({ get } as unknown as AxiosInstance);

    await expect(service.getCurrentUser()).resolves.toEqual(user);
    expect(get).toHaveBeenCalledWith('/api/auth/me');
  });

  it('searches active users with server pagination', async () => {
    const page = { items: [], page: 2, pageSize: 25, totalCount: 30 };
    const get = vi.fn().mockResolvedValue({ data: { data: page } });
    const service = new UserDirectoryService({ get } as unknown as AxiosInstance);

    await expect(service.searchUsers('  Name  ', 2, 25)).resolves.toEqual(page);
    expect(get).toHaveBeenCalledWith('/api/auth/users/search', {
      params: { query: 'Name', status: 'ACTIVE', page: 2, pageSize: 25 },
    });
  });

  it('resolves an existing selected user by ID', async () => {
    const user = { id: 'user-id', displayName: 'User', email: 'user@example.test' };
    const get = vi.fn().mockResolvedValue({ data: { data: user } });
    const service = new UserDirectoryService({ get } as unknown as AxiosInstance);

    await expect(service.getUser('user-id')).resolves.toEqual(user);
    expect(get).toHaveBeenCalledWith('/api/auth/users/user-id');
  });
});