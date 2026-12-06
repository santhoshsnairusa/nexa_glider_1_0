# Host-Themed Public Product Request Integration Examples

## 1. Same-Document Embed (Inherits Host Fonts & Transparent Background)

```html
<div id="partner-products"></div>
<script type="module">
  import { mountPublicProductsMicroUi } from 'https://portal.example.com/application_manager/assets/products.js';

  mountPublicProductsMicroUi(document.getElementById('partner-products'), {
    inheritHostStyles: true,
    initialViewMode: 'listview', // 'cardview' (default) or 'listview' (matrix)
    source: 'HOST_EMBED',
    runtimeConfig: {
      APP_BASE_URL: 'https://portal.example.com/application_manager/',
      PUBLIC_API_BASE_URL: 'https://api.example.com/nexa/',
      ASSET_BASE_URL: 'https://cdn.example.com/static/',
      AUTH_BASE_URL: 'https://auth.example.com/',
      HELP_BASE_URL: 'https://help.example.com/',
    },
    // Host Theme A: Transparent Ocean Partner
    theme: {
      backgroundType: 'transparent',
      fontFamily: 'inherit',
      headingFontFamily: 'inherit',
      navy: '#0b4f6c',
      navyHover: '#083b52',
      buttonBg: '#0b4f6c',
      buttonText: '#ffffff',
      buttonHoverBg: '#083b52',
      cardRadius: '14px',
      brandName: 'Ocean Partner Solutions',
      authBrandKey: 'ocean',
    },
  });
</script>
```

## 2. Cross-Origin Iframe Embed with Validated `postMessage` Host Theme

Configure the exact host origin in `ALLOWED_EMBED_ORIGINS=https://partner.example.com` (never `*`).

```html
<!-- Use /products/cardview (or /products/index.html) for Card View, or /products/listview for Matrix List View -->
<iframe
  id="nexa-products-frame"
  src="https://portal.example.com/application_manager/products/listview"
  style="width: 100%; min-height: 920px; border: 0;"
  title="Nexa Product Catalog"
></iframe>

<script>
  const frame = document.getElementById('nexa-products-frame');
  const TARGET_ORIGIN = 'https://portal.example.com';

  frame.addEventListener('load', () => {
    // Host Theme B: Emerald Gradient Enterprise
    frame.contentWindow.postMessage(
      {
        type: 'NEXA_HOST_THEME',
        theme: {
          backgroundType: 'gradient',
          backgroundGradient: 'linear-gradient(135deg, #ecfdf5 0%, #d1fae5 100%)',
          fontFamily: '"Inter", sans-serif',
          cardBg: '#ffffff',
          navy: '#065f46',
          navyHover: '#047857',
          buttonBg: '#065f46',
          buttonText: '#ffffff',
          buttonHoverBg: '#047857',
          borderColor: '#a7f3d0',
          cardRadius: '20px',
          buttonRadius: '999px',
          brandName: 'Emerald Cloud Suite',
          authBrandKey: 'emerald',
        },
      },
      TARGET_ORIGIN,
    );
  });
</script>
```

## 3. NexawareTech Iframe Embed with Dynamic Style Injection & Auto-Resize

The Products Micro UI (`/products/`, `/products/cardview`, and `/products/listview`) dynamically accepts theme, stylesheet, font, background, and layout settings from the parent NexawareTech website via URL query parameters and `postMessage`, persisting them in `sessionStorage` when switching between Card View and List View.

```html
<iframe
  id="nw-products-frame"
  src="https://apps.nexawaretech.com/products/cardview?embed=true&theme=dark&bg=%230a0f1c&surface=%23131c31&color=%23f1f5f9&muted=%2394a3b8&primary=%2338bdf8&accent=%23818cf8&font=Inter&headingFont=Space%20Grotesk&fontSize=15px&marginX=24px&marginY=16px&maxWidth=1280px"
  style="width: 100%; border: 0; background: transparent;"
  allowtransparency="true"
  title="NexawareTech Products"
></iframe>

<script>
  const frame = document.getElementById('nw-products-frame');
  const TARGET_ORIGIN = 'https://apps.nexawaretech.com';

  function sendLiveStyles() {
    frame.contentWindow.postMessage(
      {
        type: 'NEXAWARE_INJECT_STYLE',
        embed: true,
        theme: 'dark',
        backgroundColor: '#0a0f1c',
        backgroundImage: 'radial-gradient(circle at top, rgba(56,189,248,0.16), transparent 60%)',
        styleUrl: 'https://www.nexawaretech.com/assets/theme.css',
        fontStylesheetUrl: 'https://fonts.googleapis.com/css2?family=Inter:wght@400;600;700&family=Space+Grotesk:wght@600;700&display=swap',
        cssVariables: {
          '--color-background': '#0a0f1c',
          '--color-surface-container': '#131c31',
          '--color-on-surface': '#f1f5f9',
          '--color-on-surface-variant': '#94a3b8',
          '--color-outline-variant': 'rgba(148, 163, 184, 0.24)',
          '--color-primary': '#38bdf8',
          '--color-tertiary': '#818cf8',
          '--nw-font-body': '"Inter", sans-serif',
          '--nw-font-headline': '"Space Grotesk", sans-serif',
          '--nw-font-size': '15px',
          '--nw-margin-x': '24px',
          '--nw-margin-y': '16px',
          '--nw-content-max-width': '1280px',
        },
        cssText: 'body { background-attachment: fixed; }',
      },
      TARGET_ORIGIN,
    );
  }

  window.addEventListener('message', (event) => {
    if (event.origin !== TARGET_ORIGIN) return;
    if (event.data?.type === 'NEXAWARE_REQUEST_STYLE') {
      sendLiveStyles();
    } else if (event.data?.type === 'NEXAWARE_RESIZE' && typeof event.data.height === 'number') {
      frame.style.height = `${event.data.height}px`;
    }
  });
</script>
```

> **Security Notes**:
> - `NEXA_HOST_THEME` messages require exact origins listed in `ALLOWED_EMBED_ORIGINS`.
> - `NEXAWARE_INJECT_STYLE` messages are accepted only from `localhost`, `127.0.0.1`, `www.nexawaretech.com`, `nexawaretech.com`, or exact origins configured in `ALLOWED_EMBED_ORIGINS`.
> - `styleUrl` and `fontStylesheetUrl` must use `http:`/`https:` on those allowed hosts or `fonts.googleapis.com`.
> - Non-allowlisted keys, arbitrary scripts, `@import`, `expression()`, and unsafe URL directives are stripped; themes cannot override `APP_BASE_URL`, `PUBLIC_API_BASE_URL`, `AUTH_BASE_URL`, `ASSET_BASE_URL`, or security settings.
