import { describe, expect, it } from 'vitest';
import { joinUrl, NotifyUrlResolver, validateProductionBaseUrls } from './urlResolver';

describe('NotifyUrlResolver & production URL validation', () => {
  it('preserves production subpaths without duplicating slashes', () => {
    const resolver = new NotifyUrlResolver({
      appBaseUrl: 'https://portal.nexaware.com/notify/',
      appBasePath: '/notify',
      notifyApiBaseUrl: 'https://api.nexaware.com/notify-api/',
      signalrHubUrl: 'https://api.nexaware.com/notify-api/hubs/notifications',
      authServiceUrl: 'https://api.nexaware.com/auth/',
      authUiBaseUrl: 'https://auth.nexaware.com/',
      assetBaseUrl: 'https://cdn.nexaware.com/notify-assets/',
      helpBaseUrl: 'https://help.nexaware.com/docs/',
      callbackBaseUrl: 'https://portal.nexaware.com/notify/callback',
    });

    expect(resolver.apiUrl('/api/v1/rules', { status: 'ACTIVE' }))
      .toBe('https://api.nexaware.com/notify-api/api/v1/rules?status=ACTIVE');
    expect(resolver.signalrUrl('tenant-1'))
      .toBe('https://api.nexaware.com/notify-api/hubs/notifications?tenantId=tenant-1');
    expect(resolver.helpUrl('nexa-notify', 'rules', 'rule-engine'))
      .toBe('https://help.nexaware.com/docs/help/nexa-notify/rules/rule-engine');
    expect(resolver.setupGuideUrl('sales-requests'))
      .toBe('https://portal.nexaware.com/notify/help.html#sales-requests');
    expect(joinUrl('https://portal.nexaware.com/notify/', '/inbox')).toBe('https://portal.nexaware.com/notify/inbox');
  });

  it('rejects localhost and plain HTTP URLs in production', () => {
    const errors = validateProductionBaseUrls({
      appBaseUrl: 'http://localhost:5176/',
      appBasePath: '/',
      notifyApiBaseUrl: 'http://api.example.com/',
      signalrHubUrl: 'https://api.example.com/hubs/notifications',
      authServiceUrl: 'https://auth.example.com/',
      authUiBaseUrl: 'https://auth.example.com/',
      assetBaseUrl: 'https://cdn.example.com/',
      helpBaseUrl: 'https://help.example.com/',
      callbackBaseUrl: 'https://app.example.com/cb',
    }, 'production', 'portal.example.com');

    expect(errors.length).toBeGreaterThanOrEqual(2);
    expect(errors.some((e) => e.includes('localhost'))).toBe(true);
    expect(errors.some((e) => e.includes('HTTPS'))).toBe(true);
  });
});
