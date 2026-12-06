import { beforeEach, describe, expect, it, vi } from 'vitest';
import { getSessionClaims } from './sessionClaims';

const tokens = vi.hoisted(() => ({ getAccessToken: vi.fn() }));
vi.mock('../di/container', () => ({ container: { tokens } }));

describe('getSessionClaims', () => {
  beforeEach(() => tokens.getAccessToken.mockReset());

  it('extracts the authenticated subject and role claims', () => {
    const payload = btoa(JSON.stringify({ sub: 'user-id', roles: 'PLATFORM_SUPER_ADMIN', permissions: 'USER_VIEW' }));
    tokens.getAccessToken.mockReturnValue(`header.${payload}.signature`);

    expect(getSessionClaims()).toMatchObject({ userId: 'user-id', roles: ['PLATFORM_SUPER_ADMIN'], permissions: ['USER_VIEW'] });
  });

  it('does not expose a subject for an invalid token', () => {
    tokens.getAccessToken.mockReturnValue('invalid');

    expect(getSessionClaims()).toEqual({ roles: [], permissions: [] });
  });
});