import { act, cleanup, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { NexaNotifyProvider, useNexaNotify, useNotifySubscription, type SignalRTransport } from './NexaNotifyProvider';
import type { RealtimeNotificationMessage } from '../core/types/notifyTypes';

afterEach(cleanup);

function createMockTransport() {
  let receiveHandler: ((msg: RealtimeNotificationMessage) => void) | null = null;
  let reconnectedHandler: (() => void) | null = null;
  const invoked: Array<{ method: string; args: unknown[] }> = [];
  const start = vi.fn(async () => {});
  const stop = vi.fn(async () => {});

  const transport: SignalRTransport = {
    start,
    stop,
    invoke: async (method, ...args) => { invoked.push({ method, args }); },
    on: (_m, handler) => { receiveHandler = handler; },
    off: () => { receiveHandler = null; },
    onReconnecting: () => {},
    onReconnected: (cb) => { reconnectedHandler = cb; },
    onClose: () => {},
  };

  return {
    transport,
    start,
    stop,
    invoked,
    emit: (msg: RealtimeNotificationMessage) => receiveHandler?.(msg),
    triggerReconnected: () => reconnectedHandler?.(),
  };
}

function ProbeComponent() {
  const { status, unreadCount, liveMessages } = useNexaNotify();
  useNotifySubscription('page', 'invoices');
  useNotifySubscription('component', 'invoice-badge');
  return (
    <div>
      <span data-testid="status">{status}</span>
      <span data-testid="unread">{unreadCount}</span>
      <span data-testid="live-count">{liveMessages.length}</span>
    </div>
  );
}

describe('NexaNotifyProvider React SDK', () => {
  it('maintains single connection, subscribes/cleans up scopes, deduplicates messages, and resyncs on reconnect', async () => {
    const mock = createMockTransport();
    const factory = vi.fn(() => mock.transport);
    const syncInbox = vi.fn(async () => ({
      items: [],
      unreadCount: 1,
      totalCount: 1,
      serverTimestampUtc: '2026-12-05T12:00:00Z',
    }));

    const { rerender, unmount } = render(
      <NexaNotifyProvider
        hubUrl="https://api.example.com/hubs/notifications"
        accessToken="eyJ.test.sig"
        tenantId="tenant-1"
        syncInbox={syncInbox}
        transportFactory={factory}
      >
        <ProbeComponent />
      </NexaNotifyProvider>,
    );

    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('connected'));
    expect(factory).toHaveBeenCalledTimes(1);
    expect(mock.start).toHaveBeenCalledTimes(1);
    expect(syncInbox).toHaveBeenCalledTimes(1);
    expect(mock.invoked.some((i) => i.method === 'SubscribePage' && i.args[0] === 'invoices')).toBe(true);
    expect(mock.invoked.some((i) => i.method === 'SubscribeComponent' && i.args[0] === 'invoice-badge')).toBe(true);

    const msg: RealtimeNotificationMessage = {
      tenantId: 'tenant-1',
      eventId: 'evt-1',
      deliveryJobId: 'job-1',
      inboxNotificationId: 'inb-1',
      actionType: 'INBOX',
      targetType: 'USER',
      targetValue: 'u-1',
      eventType: 'invoice.overdue',
      category: 'BILLING',
      severity: 'WARNING',
      title: 'Overdue',
      body: 'Pay now',
      createdAtUtc: '2026-12-05T12:01:00Z',
    };

    // Emit duplicate message twice — must deduplicate to 1
    act(() => {
      mock.emit(msg);
      mock.emit(msg);
    });
    expect(screen.getByTestId('live-count')).toHaveTextContent('1');
    expect(screen.getByTestId('unread')).toHaveTextContent('2');

    // Reconnect triggers inbox resync
    await act(async () => {
      mock.triggerReconnected();
    });
    await waitFor(() => expect(syncInbox).toHaveBeenCalledTimes(2));

    // Navigating away from child unsubscribes scopes while keeping the single session connection open
    rerender(
      <NexaNotifyProvider
        hubUrl="https://api.example.com/hubs/notifications"
        accessToken="eyJ.test.sig"
        tenantId="tenant-1"
        syncInbox={syncInbox}
        transportFactory={factory}
      >
        <div>Other Page</div>
      </NexaNotifyProvider>,
    );
    expect(mock.invoked.some((i) => i.method === 'UnsubscribePage' && i.args[0] === 'invoices')).toBe(true);
    expect(mock.invoked.some((i) => i.method === 'UnsubscribeComponent' && i.args[0] === 'invoice-badge')).toBe(true);
    expect(mock.stop).toHaveBeenCalledTimes(0);

    // Unmounting provider stops the SignalR connection
    unmount();
    expect(mock.stop).toHaveBeenCalledTimes(1);
  });
});
