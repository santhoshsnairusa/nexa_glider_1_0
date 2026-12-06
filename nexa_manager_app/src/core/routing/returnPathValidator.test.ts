import { describe, expect, it } from 'vitest';
import { isReturnPathAuthorized, validateReturnPath } from './returnPathValidator';

describe('returnPathValidator', () => {
  it('accepts safe relative paths and same-origin production subpath URLs', () => {
    expect(validateReturnPath('/onboarding?applicationId=app-1&packageId=pkg-1')).toBe(
      '/onboarding?applicationId=app-1&packageId=pkg-1',
    );
    expect(validateReturnPath('/products/index.html?productId=app-1#pricing')).toBe(
      '/products/index.html?productId=app-1#pricing',
    );
    expect(
      validateReturnPath(
        'https://example.com/application_manager/onboarding?applicationId=app-1',
        'https://example.com/application_manager/',
      ),
    ).toBe('/onboarding?applicationId=app-1');
  });

  it('rejects external origins, protocol-relative URLs, wrong subpaths, unsafe schemes, and login loops', () => {
    expect(validateReturnPath('https://evil.com/steal', 'https://example.com/application_manager/')).toBeNull();
    expect(validateReturnPath('//evil.com/steal')).toBeNull();
    expect(validateReturnPath('/\\evil.com')).toBeNull();
    expect(validateReturnPath('javascript:alert(1)')).toBeNull();
    expect(validateReturnPath('/login')).toBeNull();
    expect(
      validateReturnPath(
        'https://example.com/other-app/dashboard',
        'https://example.com/application_manager/',
      ),
    ).toBeNull();
  });

  it('enforces backend-derived capability checks on return paths', () => {
    const plainSubscriber = {
      isPlatformAdmin: false,
      isApplicationAdmin: false,
      administeredApplicationIds: [],
      canManageSubscriptions: false,
      canManageUsers: true,
      effectivePermissions: [],
    };
    expect(isReturnPathAuthorized('/dashboard', plainSubscriber)).toBe(true);
    expect(isReturnPathAuthorized('/onboarding?applicationId=app-1', plainSubscriber)).toBe(true);
    expect(isReturnPathAuthorized('/approvals', plainSubscriber)).toBe(false);
    expect(isReturnPathAuthorized('/applications', plainSubscriber)).toBe(false);
    expect(isReturnPathAuthorized('/subscriptions', plainSubscriber)).toBe(false);

    const scopedAppAdmin = {
      isPlatformAdmin: false,
      isApplicationAdmin: true,
      administeredApplicationIds: ['app-1'],
      canManageSubscriptions: false,
      canManageUsers: false,
      effectivePermissions: [],
    };
    expect(isReturnPathAuthorized('/applications', scopedAppAdmin)).toBe(true);
    expect(isReturnPathAuthorized('/applications/app-1', scopedAppAdmin)).toBe(true);
    expect(isReturnPathAuthorized('/applications/app-2', scopedAppAdmin)).toBe(false);
    expect(isReturnPathAuthorized('/approvals', scopedAppAdmin)).toBe(false);
  });
});
