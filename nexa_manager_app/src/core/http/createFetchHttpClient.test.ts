import { afterEach, describe, expect, it, vi } from 'vitest';
import { createFetchHttpClient, HttpFetchError } from './createFetchHttpClient';
import { PublicProductUrlResolver } from '../publicProducts/urlResolver';
import { HttpPublicProductApiService } from '../../features/publicProducts/publicProductApiService';

describe('createFetchHttpClient and HttpPublicProductApiService fetch context safety', () => {
  const originalFetch = globalThis.fetch;

  afterEach(() => {
    globalThis.fetch = originalFetch;
  });

  it('invokes native fetch bound to globalThis/Window rather than an unrelated service object', async () => {
    // Simulate real browser Window.fetch Illegal Invocation guard
    const strictBrowserFetch = function (this: unknown, _input: RequestInfo | URL, _init?: RequestInit) {
      if (this !== globalThis) {
        throw new TypeError("'fetch' called on an object that does not implement interface Window.");
      }
      return Promise.resolve(
        new Response(
          JSON.stringify({
            products: [],
            categories: [],
            productTypes: [],
            pagination: { page: 1, pageSize: 9, total: 0, totalPages: 0 },
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        ),
      );
    } as typeof fetch;

    globalThis.fetch = strictBrowserFetch;

    const resolver = new PublicProductUrlResolver({
      appBaseUrl: 'https://example.com/application_manager/',
      publicApiBaseUrl: 'https://api.example.com/nexa/',
      assetBaseUrl: 'https://cdn.example.com/',
      authBaseUrl: 'https://auth.example.com/',
      helpBaseUrl: 'https://help.example.com/',
    });

    const service = new HttpPublicProductApiService(resolver);
    const controller = new AbortController();
    const result = await service.listProducts({ search: 'crm' }, controller.signal);
    expect(result.products).toEqual([]);
  });

  it('preserves bearer auth header, AbortSignal, 401 callback, and structured HttpFetchError', async () => {
    const onUnauthorized = vi.fn();
    let capturedAuthHeader: string | undefined;
    let capturedSignal: AbortSignal | null | undefined;

    const fakeFetch: typeof fetch = async (_input, init) => {
      capturedAuthHeader = (init?.headers as Record<string, string>)?.Authorization;
      capturedSignal = init?.signal;
      return new Response(
        JSON.stringify({ error: { message: 'Token expired' } }),
        { status: 401, headers: { 'Content-Type': 'application/json' } },
      );
    };

    const client = createFetchHttpClient({
      fetchFn: fakeFetch,
      getAccessToken: () => 'jwt-token-123',
      onUnauthorized,
    });

    const controller = new AbortController();
    await expect(
      client.getJson('https://api.example.com/nexa/protected', { signal: controller.signal }),
    ).rejects.toThrow(HttpFetchError);

    expect(capturedAuthHeader).toBe('Bearer jwt-token-123');
    expect(capturedSignal).toBe(controller.signal);
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });
});
