import { describe, expect, it } from 'vitest';
import { extractNotificationMessages, parseSignalRFrames, toWebSocketUrl } from './salesRequestLiveNotifications';

describe('salesRequestLiveNotifications SignalR frame utilities', () => {
  it('parses SignalR JSON hub frames and extracts ReceiveNotification payloads', () => {
    const raw = [
      JSON.stringify({}),
      JSON.stringify({
        type: 1,
        target: 'ReceiveNotification',
        arguments: [{
          eventId: 'evt-1',
          deliveryJobId: 'job-1',
          actionType: 'TOAST',
          eventType: 'sales_request.submitted',
          severity: 'INFO',
          title: 'New Sales Request SRQ-2026-0001',
          body: 'Acme Marine requested Nexa CRM — Business Pro.',
          actionUrl: '/sales-requests',
        }],
      }),
      JSON.stringify({ type: 6 }),
    ].join('\x1e') + '\x1e';

    const frames = parseSignalRFrames(raw);
    expect(frames).toHaveLength(3);

    const messages = extractNotificationMessages(raw);
    expect(messages).toHaveLength(1);
    expect(messages[0].title).toBe('New Sales Request SRQ-2026-0001');
    expect(messages[0].eventType).toBe('sales_request.submitted');
  });

  it('builds secure wss/ws SignalR hub URLs preserving subpath and connection token', () => {
    const wss = toWebSocketUrl('https://api.example.com/notify/hubs/notifications', 'conn-tok-1', 'jwt-abc');
    expect(wss).toContain('wss://api.example.com/notify/hubs/notifications?');
    expect(wss).toContain('id=conn-tok-1');
    expect(wss).toContain('access_token=jwt-abc');
    expect(wss).toContain('tenantId=default');
  });
});
