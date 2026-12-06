import { describe, expect, it } from 'vitest';
import { buildHelpUrl, resolveManagerHelpTarget } from './helpUrlBuilder';

describe('Manager helpUrlBuilder', () => {
  it('builds contextual help URLs for local and production origins without sensitive data', () => {
    expect(
      buildHelpUrl(
        {
          projectCode: 'nexa-manager',
          moduleCode: 'applications',
          topicSlug: 'application-registration',
          query: 'status token=secret123 user@example.com',
          anchor: 'statuses',
        },
        'https://help.nexaware.com/',
      ),
    ).toBe('https://help.nexaware.com/help/nexa-manager/applications/application-registration?q=status#statuses');
  });

  it('maps manager routes to corresponding contextual help targets', () => {
    expect(resolveManagerHelpTarget('/applications')).toEqual({
      projectCode: 'nexa-manager',
      moduleCode: 'applications',
      topicSlug: 'application-registration',
    });
    expect(resolveManagerHelpTarget('/approvals')).toEqual({
      projectCode: 'nexa-manager',
      moduleCode: 'approvals',
      topicSlug: 'approval-workflows',
    });
    expect(resolveManagerHelpTarget('/subscriptions')).toEqual({
      projectCode: 'nexa-manager',
      moduleCode: 'subscriptions',
      topicSlug: 'subscriptions-and-seats',
    });
  });
});
