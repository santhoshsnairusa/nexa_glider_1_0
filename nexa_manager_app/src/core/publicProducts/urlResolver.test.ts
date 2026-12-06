import { describe, expect, it } from 'vitest';
import {
  inferDeploymentBasePath,
  resolvePublicProductConfig,
} from './publicProductConfig';
import { PUBLIC_PRODUCT_ENDPOINTS } from './publicProductEndpoints';
import {
  joinUrl,
  normalizeBaseUrl,
  PublicProductUrlResolver,
  resolveAssetUrl,
} from './urlResolver';

describe('Public product URL resolver and runtime configuration', () => {
  it('satisfies acceptance examples with and without trailing/leading slashes', () => {
    expect(
      joinUrl('https://example.com/application_manager/', 'products/index.html'),
    ).toBe('https://example.com/application_manager/products/index.html');

    expect(
      joinUrl('https://example.com/application_manager', '/products/index.html'),
    ).toBe('https://example.com/application_manager/products/index.html');

    expect(
      joinUrl('https://api.example.com/nexa/', 'public/products'),
    ).toBe('https://api.example.com/nexa/public/products');

    expect(
      joinUrl('https://api.example.com/nexa', '//public//products'),
    ).toBe('https://api.example.com/nexa/public/products');

    expect(normalizeBaseUrl('https://example.com///')).toBe('https://example.com');
  });

  it('supports domain-root hosting and subpath cross-origin hosting for all link types', () => {
    const rootResolver = new PublicProductUrlResolver({
      appBaseUrl: 'https://apps.example.com/',
      publicApiBaseUrl: 'https://api.example.com',
      assetBaseUrl: 'https://cdn.example.com/',
      authBaseUrl: 'https://auth.example.com/',
      helpBaseUrl: 'https://help.example.com',
    });

    expect(rootResolver.productCatalogUrl()).toBe('https://apps.example.com/products/index.html');
    expect(rootResolver.productCatalogViewUrl('listview')).toBe('https://apps.example.com/products/listview');
    expect(rootResolver.productCatalogViewUrl('cardview')).toBe('https://apps.example.com/products/cardview');
    expect(rootResolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.catalog, { page: 2 })).toBe(
      'https://api.example.com/api/v1/public/applications?page=2',
    );
    expect(rootResolver.assetUrl('/logos/crm.svg')).toBe('https://cdn.example.com/logos/crm.svg');
    expect(rootResolver.assetUrl('https://other-cdn.example.com/icon.png')).toBe(
      'https://other-cdn.example.com/icon.png',
    );
    expect(rootResolver.assetUrl('javascript:alert(1)')).toBeNull();

    const subpathResolver = new PublicProductUrlResolver({
      appBaseUrl: 'https://example.com/application_manager/',
      publicApiBaseUrl: 'https://api.example.com/nexa/',
      assetBaseUrl: 'https://cdn.example.com/nexa-assets/',
      authBaseUrl: 'https://auth.example.com/identity/',
      helpBaseUrl: 'https://help.example.com/portal/',
    });

    expect(subpathResolver.productDetailUrl('app-1')).toBe(
      'https://example.com/application_manager/products/index.html?productId=app-1',
    );
    expect(subpathResolver.productDetailUrl('app-1', { view: 'listview' })).toBe(
      'https://example.com/application_manager/products/listview?productId=app-1',
    );
    expect(subpathResolver.productDetailUrl('app-1', { view: 'cardview' })).toBe(
      'https://example.com/application_manager/products/cardview?productId=app-1',
    );
    expect(subpathResolver.packageDetailUrl('app-1', 'PKG_CRM_BSC_0001')).toBe(
      'https://example.com/application_manager/products/index.html?productId=app-1&package=PKG_CRM_BSC_0001#pricing',
    );
    expect(subpathResolver.packageDetailUrl('app-1', 'PKG_CRM_BSC_0001', { view: 'listview' })).toBe(
      'https://example.com/application_manager/products/listview?productId=app-1&package=PKG_CRM_BSC_0001#pricing',
    );
    expect(subpathResolver.subscribeActionUrl('app-1', 'pkg-1')).toBe(
      'https://example.com/application_manager/login?returnTo=%2Fonboarding%3FapplicationId%3Dapp-1%26packageId%3Dpkg-1',
    );
    expect(subpathResolver.managerLoginUrl('/dashboard')).toBe(
      'https://example.com/application_manager/login?returnTo=%2Fdashboard',
    );
    expect(subpathResolver.authRedirectUrl('onboarding', { applicationId: 'app-1' })).toBe(
      'https://auth.example.com/identity/login?redirect=https%3A%2F%2Fexample.com%2Fapplication_manager%2Fonboarding%3FapplicationId%3Dapp-1',
    );
    expect(
      subpathResolver.helpUrl({
        projectCode: 'nexa-manager',
        moduleCode: 'public-products',
        topicSlug: 'public-product-micro-ui',
        query: 'token=secret user@example.com subpath',
        anchor: 'configuration',
      }),
    ).toBe(
      'https://help.example.com/portal/help/nexa-manager/public-products/public-product-micro-ui?q=subpath#configuration',
    );
  });

  it('defaults same-origin APP_BASE_URL relative to the micro UI deployment, not the embedding host website', () => {
    // Embedded on partner website (e.g. https://partner.org/page), script served from micro UI deployment:
    const embeddedResult = resolvePublicProductConfig({
      deploymentUrl: 'https://portal.nexa.com/application_manager/assets/products-abc123.js',
      runtimeConfig: {
        // APP_BASE_URL omitted -> resolved from micro UI deployment origin + inferred subpath
        PUBLIC_API_BASE_URL: 'https://api.nexa.com/nexa/',
        ASSET_BASE_URL: 'https://cdn.nexa.com/assets',
        AUTH_BASE_URL: 'https://auth.nexa.com',
        HELP_BASE_URL: 'https://help.nexa.com',
      },
      buildEnv: {},
      isProduction: true,
    });

    expect(embeddedResult.errors).toEqual([]);
    expect(embeddedResult.config?.appBaseUrl).toBe('https://portal.nexa.com/application_manager');
    expect(embeddedResult.config?.publicApiBaseUrl).toBe('https://api.nexa.com/nexa');
    expect(inferDeploymentBasePath('https://example.com/application_manager/products/index.html')).toBe(
      '/application_manager/',
    );
    expect(inferDeploymentBasePath('https://example.com/application_manager/products/listview')).toBe(
      '/application_manager/',
    );
    expect(inferDeploymentBasePath('https://example.com/application_manager/products/cardview/')).toBe(
      '/application_manager/',
    );
  });

  it('supports local development configuration and lets runtime config override build-time VITE_ variables', () => {
    const localResult = resolvePublicProductConfig({
      deploymentUrl: 'http://localhost:5183/products/index.html',
      buildEnv: {
        VITE_APP_BASE_URL: 'http://localhost:5183/',
        VITE_PUBLIC_API_BASE_URL: 'http://localhost:5081/',
        VITE_ASSET_BASE_URL: 'http://localhost:5183/assets/',
        VITE_AUTH_BASE_URL: 'http://localhost:5184/',
        VITE_HELP_BASE_URL: 'http://localhost:5185/',
      },
      runtimeConfig: {
        PUBLIC_API_BASE_URL: 'http://localhost:5080',
      },
      isProduction: false,
    });

    expect(localResult.errors).toEqual([]);
    expect(localResult.configSource).toBe('mixed');
    expect(localResult.config?.publicApiBaseUrl).toBe('http://localhost:5080');
    expect(localResult.config?.appBaseUrl).toBe('http://localhost:5183');

    // Same production Vite bundle deployed locally via Docker on http://localhost:5183
    const localDockerProdBundle = resolvePublicProductConfig({
      deploymentUrl: 'http://localhost:5183/products/index.html',
      buildEnv: { PROD: true, MODE: 'production' },
      runtimeConfig: {
        APP_BASE_URL: 'http://localhost:5183/',
        PUBLIC_API_BASE_URL: 'http://localhost:5081/',
        ASSET_BASE_URL: 'http://localhost:5183/',
        AUTH_BASE_URL: 'http://localhost:5184/',
        HELP_BASE_URL: 'http://localhost:5185/',
      },
    });
    expect(localDockerProdBundle.errors).toEqual([]);
    expect(localDockerProdBundle.config?.appBaseUrl).toBe('http://localhost:5183');

    // Same production Vite bundle deployed on a real domain rejects localhost even without explicit isProduction
    const remoteProdBundle = resolvePublicProductConfig({
      deploymentUrl: 'https://example.com/application_manager/products/index.html',
      buildEnv: { PROD: true, MODE: 'production' },
      runtimeConfig: {
        APP_BASE_URL: 'https://example.com/application_manager/',
        PUBLIC_API_BASE_URL: 'http://localhost:5081/',
        ASSET_BASE_URL: 'https://cdn.example.com/',
        AUTH_BASE_URL: 'https://auth.example.com/',
        HELP_BASE_URL: 'https://help.example.com/',
      },
    });
    expect(remoteProdBundle.config).toBeNull();
    expect(remoteProdBundle.errors.map((err) => err.key)).toEqual(['PUBLIC_API_BASE_URL']);
  });

  it('fails validation at startup when required cross-origin bases are missing or point to localhost in production', () => {
    const missingResult = resolvePublicProductConfig({
      deploymentUrl: 'https://example.com/application_manager/products/index.html',
      runtimeConfig: {},
      buildEnv: {},
      isProduction: true,
    });

    expect(missingResult.config).toBeNull();
    expect(missingResult.errors.map((err) => err.key)).toEqual([
      'PUBLIC_API_BASE_URL',
      'ASSET_BASE_URL',
      'AUTH_BASE_URL',
      'HELP_BASE_URL',
    ]);

    const localhostProdResult = resolvePublicProductConfig({
      deploymentUrl: 'https://example.com/application_manager/products/index.html',
      runtimeConfig: {
        APP_BASE_URL: 'https://example.com/application_manager/',
        PUBLIC_API_BASE_URL: 'http://localhost:5080/',
        ASSET_BASE_URL: 'https://cdn.example.com/',
        AUTH_BASE_URL: 'http://127.0.0.1:5184/',
        HELP_BASE_URL: 'https://help.example.com/',
      },
      buildEnv: {},
      isProduction: true,
    });

    expect(localhostProdResult.config).toBeNull();
    expect(localhostProdResult.errors.map((err) => err.key)).toEqual([
      'PUBLIC_API_BASE_URL',
      'AUTH_BASE_URL',
    ]);
    expect(resolveAssetUrl('https://cdn.example.com/static/', 'images/hero.png')).toBe(
      'https://cdn.example.com/static/images/hero.png',
    );
  });
});
