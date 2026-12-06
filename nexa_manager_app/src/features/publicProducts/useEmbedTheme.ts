import { useEffect, useRef, useState } from 'react';
import {
  applyEmbedThemeToDocument,
  bootstrapEmbedTheme,
  isInIframe,
  mergeEmbedThemeState,
  parseNexawareInjectStyleMessage,
  persistEmbedThemeState,
  postParentEmbedResize,
  requestParentEmbedStyles,
  type EmbedThemeState,
} from '../../core/publicProducts/embedTheme';

export interface UseEmbedThemeOptions {
  allowedEmbedOrigins?: readonly string[];
  /** Optional dependency key (e.g. viewMode, selectedProductId, loading) to trigger height re-measurement on view transitions. */
  resizeTriggerKey?: string;
}

export interface UseEmbedThemeResult {
  state: EmbedThemeState;
  /** True when embed=true is active (hides app header/footer). */
  isEmbedded: boolean;
  /** True when embed=true OR any injected website theme/style is active (activates transparent background & CSS var inheritance). */
  isInjectedThemeActive: boolean;
  /** Resolved color scheme ('dark' | 'light'), defaults to 'light' when unspecified. */
  colorScheme: 'dark' | 'light';
}

export function useEmbedTheme(options: UseEmbedThemeOptions = {}): UseEmbedThemeResult {
  const { allowedEmbedOrigins = [], resizeTriggerKey } = options;
  const allowedOriginsRef = useRef<readonly string[]>(allowedEmbedOrigins);

  useEffect(() => {
    allowedOriginsRef.current = allowedEmbedOrigins;
  }, [allowedEmbedOrigins]);

  const [state, setState] = useState<EmbedThemeState>(() =>
    bootstrapEmbedTheme(allowedEmbedOrigins),
  );

  const isEmbedded = state.embed;
  const isInjectedThemeActive = state.embed || state.hasInjectedTheme;
  const colorScheme: 'dark' | 'light' = state.theme === 'dark' ? 'dark' : 'light';

  // Keep DOM <head> links, <style>, classes, and CSS variables synchronized with state
  useEffect(() => {
    applyEmbedThemeToDocument(state, allowedOriginsRef.current);
  }, [state]);

  // Listen for NEXAWARE_INJECT_STYLE messages from allowed parent origins and request styles on mount in iframe
  useEffect(() => {
    if (typeof window === 'undefined') return;

    const handleMessage = (event: MessageEvent) => {
      const patch = parseNexawareInjectStyleMessage(event, allowedOriginsRef.current);
      if (!patch) return;

      setState((prev) => {
        const nextEmbed =
          patch.embed !== undefined ? patch.embed : prev.embed || isInIframe();
        const merged = mergeEmbedThemeState(prev, {
          ...patch,
          embed: nextEmbed,
          hasInjectedTheme: true,
        });
        persistEmbedThemeState(merged);
        applyEmbedThemeToDocument(merged, allowedOriginsRef.current);
        return merged;
      });
    };

    window.addEventListener('message', handleMessage);

    if (isInIframe()) {
      requestParentEmbedStyles();
    }

    return () => {
      window.removeEventListener('message', handleMessage);
    };
  }, []);

  // Re-sync query params on popstate (browser Back/Forward across /products/, /cardview, /listview)
  useEffect(() => {
    if (typeof window === 'undefined') return;
    const handlePopState = () => {
      setState(bootstrapEmbedTheme(allowedOriginsRef.current));
    };
    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, []);

  // Auto-resize iframe height via ResizeObserver when embedded in an iframe
  useEffect(() => {
    if (typeof window === 'undefined' || typeof document === 'undefined') return;
    if (!isInjectedThemeActive && !isInIframe()) return;

    const targetOrigin = state.parentOrigin || '*';
    let lastHeight = -1;
    let rafId: number | null = null;

    const measureAndPost = () => {
      const rootEl =
        document.getElementById('public-products-root') ??
        document.getElementById('root');
      const docHeight = document.documentElement?.scrollHeight ?? 0;
      const bodyHeight = document.body?.scrollHeight ?? 0;
      const rootHeight = rootEl ? Math.ceil(rootEl.getBoundingClientRect().height) : 0;
      const measured = Math.ceil(Math.max(docHeight, bodyHeight, rootHeight));

      if (measured > 0 && measured !== lastHeight) {
        lastHeight = measured;
        postParentEmbedResize(measured, targetOrigin);
      }
    };

    const scheduleMeasure = () => {
      if (typeof window.requestAnimationFrame === 'function') {
        if (rafId !== null) window.cancelAnimationFrame(rafId);
        rafId = window.requestAnimationFrame(() => {
          rafId = null;
          measureAndPost();
        });
      } else {
        measureAndPost();
      }
    };

    measureAndPost();

    let observer: ResizeObserver | null = null;
    if (typeof ResizeObserver !== 'undefined') {
      observer = new ResizeObserver(() => {
        scheduleMeasure();
      });
      if (document.body) {
        observer.observe(document.body);
      }
      const rootEl =
        document.getElementById('public-products-root') ??
        document.getElementById('root');
      if (rootEl && rootEl !== document.body) {
        observer.observe(rootEl);
      }
    }

    window.addEventListener('resize', scheduleMeasure);
    window.addEventListener('load', scheduleMeasure);

    return () => {
      if (rafId !== null && typeof window.cancelAnimationFrame === 'function') {
        window.cancelAnimationFrame(rafId);
      }
      observer?.disconnect();
      window.removeEventListener('resize', scheduleMeasure);
      window.removeEventListener('load', scheduleMeasure);
    };
  }, [isInjectedThemeActive, resizeTriggerKey, state.parentOrigin]);

  return {
    state,
    isEmbedded,
    isInjectedThemeActive,
    colorScheme,
  };
}
