export interface FetchRequestOptions {
  method?: string;
  headers?: Record<string, string>;
  body?: BodyInit | null;
  signal?: AbortSignal;
}

export interface IFetchHttpClient {
  request(url: string, options?: FetchRequestOptions): Promise<Response>;
  getJson<T>(url: string, options?: Omit<FetchRequestOptions, 'method' | 'body'>): Promise<T>;
  postJson<T>(url: string, body: unknown, options?: Omit<FetchRequestOptions, 'method' | 'body'>): Promise<T>;
}

export class HttpFetchError extends Error {
  readonly status: number;
  readonly url: string;
  readonly payload?: unknown;

  constructor(message: string, status: number, url: string, payload?: unknown) {
    super(message);
    this.name = 'HttpFetchError';
    this.status = status;
    this.url = url;
    this.payload = payload;
  }
}

export interface CreateFetchHttpClientOptions {
  /** Optional custom fetch implementation (for testing); native fetch is always called with globalThis/window context. */
  fetchFn?: typeof fetch;
  /** Optional bearer token provider for authenticated fetch calls. */
  getAccessToken?: () => string | null;
  /** Optional callback when a 401 Unauthorized response is received. */
  onUnauthorized?: () => void;
}

function invokeFetch(fetchFn: typeof fetch | undefined, input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  if (fetchFn) {
    // Bind native globalThis.fetch safely if the caller passed globalThis.fetch/window.fetch directly.
    if (typeof globalThis !== 'undefined' && fetchFn === globalThis.fetch) {
      return globalThis.fetch.call(globalThis, input, init);
    }
    return fetchFn(input, init);
  }
  return globalThis.fetch.call(globalThis, input, init);
}

export function createFetchHttpClient(options: CreateFetchHttpClientOptions = {}): IFetchHttpClient {
  const { fetchFn, getAccessToken, onUnauthorized } = options;

  const request = async (url: string, reqOptions: FetchRequestOptions = {}): Promise<Response> => {
    const headers: Record<string, string> = {
      Accept: 'application/json',
      ...(reqOptions.headers ?? {}),
    };

    const token = getAccessToken?.();
    if (token && !headers.Authorization) {
      headers.Authorization = `Bearer ${token}`;
    }

    const response = await invokeFetch(fetchFn, url, {
      method: reqOptions.method ?? 'GET',
      headers,
      body: reqOptions.body,
      signal: reqOptions.signal,
    });

    if (response.status === 401) {
      onUnauthorized?.();
    }

    return response;
  };

  const parseJsonResponse = async <T>(response: Response, url: string): Promise<T> => {
    if (!response.ok) {
      const payload = await response.json().catch(() => undefined);
      const serverMessage =
        payload && typeof payload === 'object' && 'error' in payload
          ? typeof (payload as { error?: unknown }).error === 'string'
            ? (payload as { error: string }).error
            : (payload as { error?: { message?: string } }).error?.message
          : undefined;
      throw new HttpFetchError(
        serverMessage || `Request failed with status ${response.status}.`,
        response.status,
        url,
        payload,
      );
    }
    return (await response.json()) as T;
  };

  const getJson = async <T>(
    url: string,
    reqOptions: Omit<FetchRequestOptions, 'method' | 'body'> = {},
  ): Promise<T> => {
    const response = await request(url, { ...reqOptions, method: 'GET' });
    return parseJsonResponse<T>(response, url);
  };

  const postJson = async <T>(
    url: string,
    body: unknown,
    reqOptions: Omit<FetchRequestOptions, 'method' | 'body'> = {},
  ): Promise<T> => {
    const response = await request(url, {
      ...reqOptions,
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(reqOptions.headers ?? {}),
      },
      body: JSON.stringify(body),
    });
    return parseJsonResponse<T>(response, url);
  };

  return { request, getJson, postJson };
}
