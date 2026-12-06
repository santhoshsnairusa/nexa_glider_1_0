import { describe, expect, it } from 'vitest';
import { validateRuntimeConfig } from './validateRuntimeConfig';

describe('validateRuntimeConfig', () => {
  it('accepts complete HTTP and HTTPS configuration', () => {
    const errors = validateRuntimeConfig({
      authServiceUrl: 'http://localhost:5080',
      appServiceUrl: 'https://apps.example.com',
      authApplicationCode: 'NEX-IDENTITY',
      hubUrl: 'https://hub.example.com',
      authUrl: 'https://auth.example.com',
      appManagerUrl: 'https://apps.example.com/admin/apps',
      helpUrl: 'https://help.example.com',
    });

    expect(errors).toEqual([]);
  });

  it('accepts same-origin proxy paths', () => {
    expect(validateRuntimeConfig({
      authServiceUrl: 'http://localhost:5080',
      appServiceUrl: '/service-api',
      authApplicationCode: 'NEX-IDENTITY',
      hubUrl: 'http://localhost:3001',
      authUrl: 'http://localhost:3000',
      appManagerUrl: '/app-manager',
      helpUrl: 'http://localhost:5175',
    })).toEqual([]);
  });

  it('reports missing and invalid URLs', () => {
    const errors = validateRuntimeConfig({
      authServiceUrl: '',
      appServiceUrl: 'ftp://invalid',
      authApplicationCode: '',
      hubUrl: '',
      authUrl: 'not-a-url',
      appManagerUrl: '',
      helpUrl: '',
    });

    expect(errors.length).toBeGreaterThanOrEqual(5);
  });
});
