import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { runtimeConfig } from '../config/runtimeConfig';
import { container } from '../di/container';

const RECORD_SEPARATOR = '\x1e';

export interface SalesRequestNotificationToast {
  id: string;
  title: string;
  body: string;
  severity: 'info' | 'warning' | 'error' | 'success';
  actionUrl?: string | null;
}

export interface IncomingNotifyMessage {
  eventId?: string;
  deliveryJobId?: string;
  actionType?: string;
  eventType?: string;
  severity?: string;
  title?: string;
  body?: string;
  actionUrl?: string | null;
  refreshKey?: string | null;
}

export function parseSignalRFrames(raw: string): Array<Record<string, unknown>> {
  return raw
    .split(RECORD_SEPARATOR)
    .map((chunk) => chunk.trim())
    .filter(Boolean)
    .flatMap((chunk) => {
      try {
        return [JSON.parse(chunk) as Record<string, unknown>];
      } catch {
        return [];
      }
    });
}

export function extractNotificationMessages(raw: string): IncomingNotifyMessage[] {
  const frames = parseSignalRFrames(raw);
  const results: IncomingNotifyMessage[] = [];
  for (const frame of frames) {
    if (frame.type === 1 && frame.target === 'ReceiveNotification' && Array.isArray(frame.arguments) && frame.arguments[0]) {
      results.push(frame.arguments[0] as IncomingNotifyMessage);
    }
  }
  return results;
}

export function toWebSocketUrl(hubUrl: string, connectionToken: string | undefined, accessToken: string): string {
  const parsed = new URL(hubUrl, typeof window !== 'undefined' ? window.location.origin : 'http://localhost');
  parsed.protocol = parsed.protocol === 'https:' ? 'wss:' : 'ws:';
  parsed.searchParams.set('tenantId', 'default');
  if (connectionToken) parsed.searchParams.set('id', connectionToken);
  parsed.searchParams.set('access_token', accessToken);
  return parsed.toString();
}

function mapSeverity(raw?: string): 'info' | 'warning' | 'error' | 'success' {
  switch ((raw || '').toUpperCase()) {
    case 'CRITICAL':
    case 'ERROR':
      return 'error';
    case 'WARNING':
      return 'warning';
    case 'SUCCESS':
      return 'success';
    default:
      return 'info';
  }
}

/**
 * Connects signed-in Platform Admins to NexaNotify's SignalR hub (/hubs/notifications),
 * subscribes to page:sales-requests & component:sales-requests-table, shows live toasts,
 * and invalidates the Sales Requests React Query cache in real time.
 */
export function useSalesRequestLiveNotifications(enabled: boolean) {
  const queryClient = useQueryClient();
  const [latestToast, setLatestToast] = useState<SalesRequestNotificationToast | null>(null);
  const [unreadCount, setUnreadCount] = useState(0);
  const seenIdsRef = useRef<Set<string>>(new Set());

  useEffect(() => {
    const hubUrl = runtimeConfig.notifySignalrUrl?.trim();
    const accessToken = container.tokens.getAccessToken();
    if (!enabled || !hubUrl || !accessToken || typeof WebSocket === 'undefined') {
      return;
    }

    let disposed = false;
    let ws: WebSocket | null = null;
    let reconnectTimer: ReturnType<typeof setTimeout> | null = null;
    let retryDelayMs = 2000;

    const connect = async () => {
      if (disposed) return;
      try {
        const negotiateUrl = new URL(`${hubUrl.replace(/\/+$/, '')}/negotiate`, window.location.origin);
        negotiateUrl.searchParams.set('negotiateVersion', '1');
        negotiateUrl.searchParams.set('tenantId', 'default');

        const negotiateRes = await fetch(negotiateUrl.toString(), {
          method: 'POST',
          headers: { Authorization: `Bearer ${accessToken}` },
        });
        if (!negotiateRes.ok) {
          scheduleReconnect();
          return;
        }
        const negotiateData = (await negotiateRes.json()) as { connectionToken?: string };
        if (disposed) return;

        const wsUrl = toWebSocketUrl(hubUrl, negotiateData.connectionToken, accessToken);
        ws = new WebSocket(wsUrl);

        ws.onopen = () => {
          retryDelayMs = 2000;
          ws?.send(`${JSON.stringify({ protocol: 'json', version: 1 })}${RECORD_SEPARATOR}`);
        };

        let handshakeComplete = false;
        ws.onmessage = (event) => {
          if (disposed || typeof event.data !== 'string') return;

          if (!handshakeComplete) {
            handshakeComplete = true;
            ws?.send(`${JSON.stringify({ type: 1, target: 'SubscribePage', arguments: ['sales-requests'] })}${RECORD_SEPARATOR}`);
            ws?.send(`${JSON.stringify({ type: 1, target: 'SubscribeComponent', arguments: ['sales-requests-table'] })}${RECORD_SEPARATOR}`);
          }

          const messages = extractNotificationMessages(event.data);
          for (const msg of messages) {
            const key = msg.deliveryJobId || `${msg.eventId || ''}:${msg.actionType || ''}`;
            if (key && seenIdsRef.current.has(key)) continue;
            if (key) seenIdsRef.current.add(key);

            const action = (msg.actionType || '').toUpperCase();
            if (action === 'DATA_INVALIDATE' || action === 'BADGE_INVALIDATE' || msg.eventType === 'sales_request.submitted') {
              void queryClient.invalidateQueries({ queryKey: ['sales-requests'] });
            }
            if (action === 'TOAST' || action === 'INBOX') {
              setUnreadCount((c) => c + 1);
              setLatestToast({
                id: key || String(Date.now()),
                title: msg.title || 'New Sales Request',
                body: msg.body || 'A new sales request was submitted.',
                severity: mapSeverity(msg.severity),
                actionUrl: msg.actionUrl || '/sales-requests',
              });
            }
          }
        };

        ws.onclose = () => {
          if (!disposed) scheduleReconnect();
        };
        ws.onerror = () => {
          ws?.close();
        };
      } catch {
        scheduleReconnect();
      }
    };

    const scheduleReconnect = () => {
      if (disposed) return;
      reconnectTimer = setTimeout(() => {
        retryDelayMs = Math.min(30000, retryDelayMs * 2);
        void connect();
      }, retryDelayMs);
    };

    void connect();

    return () => {
      disposed = true;
      if (reconnectTimer) clearTimeout(reconnectTimer);
      ws?.close();
    };
  }, [enabled, queryClient]);

  return {
    latestToast,
    unreadCount,
    clearToast: () => setLatestToast(null),
    resetUnread: () => setUnreadCount(0),
  };
}
