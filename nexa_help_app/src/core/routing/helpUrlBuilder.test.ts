import { describe, expect, it } from 'vitest';
import { resolveHelpRuntimeConfig } from '../config/runtimeConfig';
import { buildAbsoluteHelpUrl, buildHelpPath } from './helpUrlBuilder';

describe('helpUrlBuilder and runtime config', () => {
  it('builds all contextual routes with scoped search and subsection anchors', () => {
    expect(buildHelpPath()).toBe('/');
    expect(buildHelpPath({ projectCode: 'nexa-manager' })).toBe('/help/nexa-manager');
    expect(buildHelpPath({ projectCode: 'nexa-manager', moduleCode: 'packages-features' }))
      .toBe('/help/nexa-manager/packages-features');
    expect(
      buildHelpPath({
        projectCode: 'nexa-manager',
        moduleCode: 'packages-features',
        topicSlug: 'packages-and-features',
        query: 'PKG_AUTH',
        anchor: 'validation-rules',
      }),
    ).toBe('/help/nexa-manager/packages-features/packages-and-features?q=PKG_AUTH#validation-rules');
  });

  it('supports local and production help origins from environment configuration', () => {
    const localConfig = resolveHelpRuntimeConfig(undefined, {
      VITE_HELP_ORIGIN: 'http://localhost:5175/',
      VITE_APP_SERVICE_URL: 'http://localhost:5081/',
    });
    expect(localConfig.helpOrigin).toBe('http://localhost:5175');
    expect(buildAbsoluteHelpUrl(localConfig.helpOrigin, { projectCode: 'nexa-auth', moduleCode: 'access' }))
      .toBe('http://localhost:5175/help/nexa-auth/access');

    const prodConfig = resolveHelpRuntimeConfig(undefined, {
      VITE_HELP_ORIGIN: 'https://help.nexaware.com/',
      VITE_APP_SERVICE_URL: 'https://api.nexaware.com/',
    });
    expect(prodConfig.helpOrigin).toBe('https://help.nexaware.com');
    expect(
      buildAbsoluteHelpUrl(prodConfig.helpOrigin, {
        projectCode: 'nexa-manager',
        moduleCode: 'approvals',
        topicSlug: 'approval-workflows',
      }),
    ).toBe('https://help.nexaware.com/help/nexa-manager/approvals/approval-workflows');
  });

  it('strips credentials, tokens, and email addresses from help URLs', () => {
    const url = buildAbsoluteHelpUrl('https://help.nexaware.com', {
      projectCode: 'nexa-auth',
      moduleCode: 'users',
      query: 'user-access bearer=abc123 password=secret admin@nexawaretech.com',
    });
    expect(url).toBe('https://help.nexaware.com/help/nexa-auth/users?q=user-access');
    expect(url).not.toContain('abc123');
    expect(url).not.toContain('secret');
    expect(url).not.toContain('admin@nexawaretech.com');
  });
});
