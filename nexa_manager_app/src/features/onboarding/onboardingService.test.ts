import { describe, expect, it, vi } from 'vitest';
import type { AxiosInstance } from 'axios';
import { OnboardingService } from './onboardingService';

describe('OnboardingService', () => {
  it('calls app_service onboarding, approval, and dashboard endpoints and unwraps envelopes', async () => {
    const get = vi.fn((url: string) => {
      if (url === '/api/apps/onboarding/eligible-applications') {
        return { data: { success: true, data: [{ id: 'app-1', code: 'APP-1', name: 'Atlas', status: 'ACTIVE', packages: [] }] } };
      }
      if (url === '/api/apps/dashboard/applications') {
        return { data: { success: true, data: [{ applicationId: 'app-1', accessStatus: 'ACTIVE', launchUrl: 'https://atlas.example.test' }] } };
      }
      return { data: { success: true, data: { allowed: true, launchUrl: 'https://atlas.example.test' } } };
    });
    const post = vi.fn(() => ({ data: { success: true, data: { subscriber: { id: 'sub-1', status: 'PENDING' }, applicationRequests: [] } } }));

    const service = new OnboardingService({ get, post } as unknown as AxiosInstance);

    const eligible = await service.listEligibleApplications();
    expect(eligible).toHaveLength(1);
    expect(get).toHaveBeenCalledWith('/api/apps/onboarding/eligible-applications');

    await service.registerSubscriber({
      subscriberType: 'INDIVIDUAL',
      displayName: 'Alex Morgan',
      contactEmail: 'alex@example.test',
      initialTenantName: 'Alex Workspace',
      applications: [{ applicationId: 'app-1' }],
    });
    expect(post).toHaveBeenCalledWith('/api/apps/onboarding/subscribers', expect.objectContaining({
      subscriberType: 'INDIVIDUAL',
      displayName: 'Alex Morgan',
    }));

    const launch = await service.authorizeLaunch('tenant-1', 'app-1');
    expect(launch.allowed).toBe(true);
    expect(get).toHaveBeenCalledWith('/api/apps/dashboard/tenants/tenant-1/applications/app-1/authorize');
  });
});
