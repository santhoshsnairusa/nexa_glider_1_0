import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr';
import type { InboxNotification, InboxPage, RealtimeNotificationMessage } from '../core/types/notifyTypes';

export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

export interface SignalRTransport {
  start(): Promise<void>;
  stop(): Promise<void>;
  invoke(methodName: string, ...args: unknown[]): Promise<unknown>;
  on(methodName: string, handler: (msg: RealtimeNotificationMessage) => void): void;
  off(methodName: string, handler: (msg: RealtimeNotificationMessage) => void): void;
  onReconnecting(cb: () => void): void;
  onReconnected(cb: () => void): void;
  onClose(cb: () => void): void;
}

export interface NexaNotifyProviderProps {
  hubUrl: string;
  accessToken: string | null;
  tenantId: string;
  syncInbox: (sinceIso?: string) => Promise<InboxPage>;
  transportFactory?: (hubUrl: string, accessToken: string) => SignalRTransport;
  children: ReactNode;
}

export interface NexaNotifyContextValue {
  status: ConnectionStatus;
  unreadCount: number;
  liveMessages: RealtimeNotificationMessage[];
  syncedItems: InboxNotification[];
  updatePrompt: RealtimeNotificationMessage | null;
  dismissUpdatePrompt: () => void;
  resyncNow: () => Promise<void>;
  subscribeScope: (scope: 'page' | 'component' | 'resource', key: string) => () => void;
  onInvalidate: (listener: (msg: RealtimeNotificationMessage) => void) => () => void;
}

const NexaNotifyContext = createContext<NexaNotifyContextValue | null>(null);

function createDefaultTransport(hubUrl: string, accessToken: string): SignalRTransport {
  const conn: HubConnection = new HubConnectionBuilder()
    .withUrl(hubUrl, { accessTokenFactory: () => accessToken })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Warning)
    .build();

  return {
    start: async () => {
      if (conn.state === HubConnectionState.Disconnected) {
        await conn.start();
      }
    },
    stop: async () => {
      await conn.stop();
    },
    invoke: (method, ...args) => conn.invoke(method, ...args),
    on: (method, handler) => conn.on(method, handler),
    off: (method, handler) => conn.off(method, handler),
    onReconnecting: (cb) => conn.onreconnecting(() => cb()),
    onReconnected: (cb) => conn.onreconnected(() => cb()),
    onClose: (cb) => conn.onclose(() => cb()),
  };
}

function dedupKey(msg: RealtimeNotificationMessage): string {
  return msg.deliveryJobId || msg.inboxNotificationId || `${msg.eventId}:${msg.actionType}`;
}

/**
 * Reusable NexaNotify React SDK Provider:
 * - Maintains ONE SignalR connection per authenticated session.
 * - Reference-counted authorized subscriptions (page, component, resource) with automatic cleanup.
 * - Client-side deduplication by deliveryJobId/inboxNotificationId.
 * - Automatic reconnect resynchronization against durable /api/v1/inbox/sync.
 */
export function NexaNotifyProvider({
  hubUrl,
  accessToken,
  tenantId,
  syncInbox,
  transportFactory = createDefaultTransport,
  children,
}: NexaNotifyProviderProps) {
  const [status, setStatus] = useState<ConnectionStatus>('disconnected');
  const [unreadCount, setUnreadCount] = useState(0);
  const [liveMessages, setLiveMessages] = useState<RealtimeNotificationMessage[]>([]);
  const [syncedItems, setSyncedItems] = useState<InboxNotification[]>([]);
  const [updatePrompt, setUpdatePrompt] = useState<RealtimeNotificationMessage | null>(null);

  const transportRef = useRef<SignalRTransport | null>(null);
  const seenKeysRef = useRef<Set<string>>(new Set());
  const lastSyncIsoRef = useRef<string | undefined>(undefined);
  const scopeCountsRef = useRef<Map<string, number>>(new Map());
  const invalidateListenersRef = useRef<Set<(msg: RealtimeNotificationMessage) => void>>(new Set());

  const invokeScope = useCallback(async (action: 'Subscribe' | 'Unsubscribe', scope: 'page' | 'component' | 'resource', key: string) => {
    const transport = transportRef.current;
    if (!transport) return;
    const suffix = scope === 'page' ? 'Page' : scope === 'component' ? 'Component' : 'Resource';
    try {
      await transport.invoke(`${action}${suffix}`, key);
    } catch {
      // Subscription will be re-established on reconnect
    }
  }, []);

  const resyncNow = useCallback(async () => {
    if (!accessToken) return;
    try {
      const page = await syncInbox(lastSyncIsoRef.current);
      lastSyncIsoRef.current = page.serverTimestampUtc || new Date().toISOString();
      setUnreadCount(page.unreadCount);
      setSyncedItems((prev) => {
        const merged = new Map<string, InboxNotification>();
        for (const item of [...page.items, ...prev]) {
          seenKeysRef.current.add(item.deliveryJobId);
          seenKeysRef.current.add(item.id);
          if (!merged.has(item.id)) merged.set(item.id, item);
        }
        return Array.from(merged.values()).sort((a, b) => b.createdAt.localeCompare(a.createdAt)).slice(0, 100);
      });
    } catch {
      // Transient sync failure will retry on next reconnect or manual sync
    }
  }, [accessToken, syncInbox]);

  useEffect(() => {
    if (!accessToken || !hubUrl) {
      setStatus('disconnected');
      return;
    }

    let cancelled = false;
    const targetUrl = hubUrl.includes('?') ? `${hubUrl}&tenantId=${encodeURIComponent(tenantId)}` : `${hubUrl}?tenantId=${encodeURIComponent(tenantId)}`;
    const transport = transportFactory(targetUrl, accessToken);
    transportRef.current = transport;
    setStatus('connecting');

    const handleIncoming = (msg: RealtimeNotificationMessage) => {
      if (cancelled) return;
      const key = dedupKey(msg);
      if (seenKeysRef.current.has(key)) return;
      seenKeysRef.current.add(key);

      setLiveMessages((prev) => [msg, ...prev].slice(0, 50));
      if (msg.actionType === 'INBOX') {
        setUnreadCount((c) => c + 1);
      } else if (msg.actionType === 'UPDATE_PROMPT') {
        setUpdatePrompt(msg);
      } else if (msg.actionType === 'BADGE_INVALIDATE' || msg.actionType === 'DATA_INVALIDATE') {
        for (const listener of invalidateListenersRef.current) listener(msg);
      }
    };

    transport.on('ReceiveNotification', handleIncoming);
    transport.onReconnecting(() => { if (!cancelled) setStatus('reconnecting'); });
    transport.onClose(() => { if (!cancelled) setStatus('disconnected'); });
    transport.onReconnected(async () => {
      if (cancelled) return;
      setStatus('connected');
      for (const [compound, count] of scopeCountsRef.current.entries()) {
        if (count > 0) {
          const [scope, ...rest] = compound.split(':') as ['page' | 'component' | 'resource', ...string[]];
          await invokeScope('Subscribe', scope, rest.join(':'));
        }
      }
      await resyncNow();
    });

    (async () => {
      try {
        await transport.start();
        if (cancelled) return;
        setStatus('connected');
        for (const [compound, count] of scopeCountsRef.current.entries()) {
          if (count > 0) {
            const [scope, ...rest] = compound.split(':') as ['page' | 'component' | 'resource', ...string[]];
            await invokeScope('Subscribe', scope, rest.join(':'));
          }
        }
        await resyncNow();
      } catch {
        if (!cancelled) setStatus('disconnected');
      }
    })();

    return () => {
      cancelled = true;
      transport.off('ReceiveNotification', handleIncoming);
      transportRef.current = null;
      void transport.stop();
    };
  }, [accessToken, hubUrl, tenantId, transportFactory, invokeScope, resyncNow]);

  const subscribeScope = useCallback((scope: 'page' | 'component' | 'resource', key: string) => {
    const compound = `${scope}:${key}`;
    const prev = scopeCountsRef.current.get(compound) ?? 0;
    scopeCountsRef.current.set(compound, prev + 1);
    if (prev === 0) void invokeScope('Subscribe', scope, key);

    return () => {
      const next = (scopeCountsRef.current.get(compound) ?? 1) - 1;
      if (next <= 0) {
        scopeCountsRef.current.delete(compound);
        void invokeScope('Unsubscribe', scope, key);
      } else {
        scopeCountsRef.current.set(compound, next);
      }
    };
  }, [invokeScope]);

  const onInvalidate = useCallback((listener: (msg: RealtimeNotificationMessage) => void) => {
    invalidateListenersRef.current.add(listener);
    return () => { invalidateListenersRef.current.delete(listener); };
  }, []);

  const value = useMemo<NexaNotifyContextValue>(() => ({
    status,
    unreadCount,
    liveMessages,
    syncedItems,
    updatePrompt,
    dismissUpdatePrompt: () => setUpdatePrompt(null),
    resyncNow,
    subscribeScope,
    onInvalidate,
  }), [status, unreadCount, liveMessages, syncedItems, updatePrompt, resyncNow, subscribeScope, onInvalidate]);

  return <NexaNotifyContext.Provider value={value}>{children}</NexaNotifyContext.Provider>;
}

export function useNexaNotify(): NexaNotifyContextValue {
  const ctx = useContext(NexaNotifyContext);
  if (!ctx) throw new Error('useNexaNotify must be used inside NexaNotifyProvider.');
  return ctx;
}

export function useNotifySubscription(scope: 'page' | 'component' | 'resource', key: string | null | undefined): void {
  const { subscribeScope } = useNexaNotify();
  useEffect(() => {
    if (!key) return;
    return subscribeScope(scope, key);
  }, [subscribeScope, scope, key]);
}
