import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { LookupService } from './lookupService';

describe('LookupService', () => {
  it('loads active values from the central Auth API', async () => {
    const category = { code: 'APPLICATION_CATEGORY', values: [] };
    const get = vi.fn().mockResolvedValue({ data: { success: true, data: category } });
    const service = new LookupService({ get } as unknown as AxiosInstance);

    await expect(service.getActive('APPLICATION_CATEGORY')).resolves.toEqual(category);
    expect(get).toHaveBeenCalledWith('/api/auth/lookups/APPLICATION_CATEGORY');
  });

  it('reports an unsuccessful API response', async () => {
    const get = vi.fn().mockResolvedValue({ data: { success: false, error: { message: 'Unavailable' } } });
    const service = new LookupService({ get } as unknown as AxiosInstance);

    await expect(service.getActive('APPLICATION_TYPE')).rejects.toThrow('Unavailable');
  });

  it('creates and edits values through the management API', async () => {
    const saved = { id: 'value-id', code: 'CUSTOM', displayName: 'Custom', sortOrder: 20, isActive: true };
    const post = vi.fn().mockResolvedValue({ data: { success: true, data: saved } });
    const patch = vi.fn().mockResolvedValue({ data: { success: true, data: saved } });
    const service = new LookupService({ post, patch } as unknown as AxiosInstance);
    const value = { displayName: 'Custom', sortOrder: 20, isActive: true };

    await expect(service.create('APPLICATION_TYPE', { ...value, code: 'CUSTOM' })).resolves.toEqual(saved);
    await expect(service.update('APPLICATION_TYPE', 'value-id', value)).resolves.toEqual(saved);
    expect(post).toHaveBeenCalledWith('/api/auth/lookups/APPLICATION_TYPE/values', { ...value, code: 'CUSTOM' });
    expect(patch).toHaveBeenCalledWith('/api/auth/lookups/APPLICATION_TYPE/values/value-id', value);
  });
});