import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { ApprovalService } from './approvalService';

describe('ApprovalService', () => {
  const request = {
    id: 'request-1', applicationId: 'app-1', tenantId: 'tenant-1', userId: 'user-1',
    requestedStart: '2026-11-29T00:00:00Z', status: 'PENDING', requestedAt: '2026-11-29T00:00:00Z',
  };

  it('unwraps access request list and approve envelopes', async () => {
    const client = {
      get: vi.fn(() => ({ data: { data: [request] } })),
      post: vi.fn(() => ({ data: { data: { ...request, status: 'APPROVED' } } })),
    } as unknown as AxiosInstance;
    const service = new ApprovalService(client);

    await expect(service.list('PENDING')).resolves.toEqual([request]);
    await expect(service.approve('request-1')).resolves.toMatchObject({ id: 'request-1', status: 'APPROVED' });
  });

  it('passes rejection notes to the central API', async () => {
    const post = vi.fn(() => ({ data: { data: { ...request, status: 'REJECTED', reviewNotes: 'Not eligible' } } }));
    const client = { get: vi.fn(), post } as unknown as AxiosInstance;
    const service = new ApprovalService(client);

    await expect(service.reject('request-1', 'Not eligible')).resolves.toMatchObject({ status: 'REJECTED' });
    expect(post).toHaveBeenCalledWith('/api/apps/access-requests/request-1/reject', { reviewNotes: 'Not eligible' });
  });
});
