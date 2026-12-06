import { StrictMode } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { bootstrapEmbedTheme } from './core/publicProducts/embedTheme';
import type { RawPublicProductConfig } from './core/publicProducts/publicProductConfig';
import type { PublicProductViewMode } from './core/publicProducts/urlResolver';
import type { NexaPricingThemeOverrides } from './features/publicProducts/pricingTheme';
import { PublicProductMicroUiApp } from './features/publicProducts/PublicProductMicroUiApp';

export interface MountPublicProductsOptions {
  runtimeConfig?: Partial<RawPublicProductConfig>;
  initialProductId?: string | null;
  initialViewMode?: PublicProductViewMode;
  theme?: NexaPricingThemeOverrides;
  inheritHostStyles?: boolean;
  source?: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED';
}

declare global {
  interface Window {
    NexaPublicProducts?: {
      mount: (container: HTMLElement, options?: MountPublicProductsOptions) => Root;
    };
  }
}

const SCRIPT_DEPLOYMENT_URL =
  typeof import.meta !== 'undefined' && typeof import.meta.url === 'string' && /^https?:/.test(import.meta.url)
    ? import.meta.url
    : undefined;

export function mountPublicProductsMicroUi(
  container: HTMLElement,
  options: MountPublicProductsOptions = {},
): Root {
  const root = createRoot(container);
  const isStandalonePage = container.id === 'public-products-root';
  root.render(
    <StrictMode>
      <PublicProductMicroUiApp
        configContext={{
          runtimeConfig: options.runtimeConfig,
          deploymentUrl: SCRIPT_DEPLOYMENT_URL ?? (typeof window !== 'undefined' ? window.location.href : undefined),
        }}
        initialProductId={options.initialProductId}
        initialViewMode={options.initialViewMode}
        theme={options.theme}
        inheritHostStyles={options.inheritHostStyles ?? !isStandalonePage}
        enableCssBaseline={isStandalonePage}
        source={options.source}
      />
    </StrictMode>,
  );
  return root;
}

if (typeof window !== 'undefined') {
  // Apply persisted/query-param embed styles before first paint across /products/, /cardview, and /listview
  bootstrapEmbedTheme();

  window.NexaPublicProducts = {
    mount: mountPublicProductsMicroUi,
  };

  const standaloneRoot = document.getElementById('public-products-root');
  if (standaloneRoot) {
    mountPublicProductsMicroUi(standaloneRoot);
  }
}
