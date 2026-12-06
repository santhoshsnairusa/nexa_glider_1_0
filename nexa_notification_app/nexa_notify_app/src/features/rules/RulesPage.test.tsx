import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ConnectionsPage } from '../connections/ConnectionsPage';
import { RulesPage } from './RulesPage';

vi.mock('../../core/di/container', () => ({
  notifyContainer: {
    settings: { isDevelopment: true, runtimeEnv: 'development', configErrors: [] },
    api: {
      listApplications: vi.fn(async () => [{
        id: 'app-1',
        tenantId: 't1',
        code: 'BILLING',
        name: 'Billing Portal',
        status: 'ACTIVE',
        capabilities: { pages: ['invoices'], components: ['invoice-badge'], resources: ['invoice'], supportedActions: ['INBOX'] },
        createdBy: 'admin',
        createdAt: '2026-12-05T00:00:00Z',
        updatedAt: '2026-12-05T00:00:00Z',
      }]),
      listEvents: vi.fn(async () => [{
        id: 'evt-1',
        tenantId: 't1',
        applicationId: 'app-1',
        eventType: 'invoice.overdue',
        version: '1.0',
        displayName: 'Invoice Overdue',
        category: 'BILLING',
        payloadSchema: { type: 'object', properties: { amount: { type: 'number' }, invoiceId: { type: 'string' } } },
        samplePayload: { invoiceId: 'INV-1', amount: 800 },
        status: 'ACTIVE',
        createdAt: '2026-12-05T00:00:00Z',
        updatedAt: '2026-12-05T00:00:00Z',
      }]),
      listConnections: vi.fn(async () => ({
        connections: [],
        catalog: [
          { channelType: 'WEBHOOK', displayName: 'Signed Webhooks', category: 'Integration', availability: 'AVAILABLE', isPaidChannel: false, description: 'Signed', requiredSecrets: [] },
          { channelType: 'SMS', displayName: 'Transactional SMS', category: 'Paid Messaging', availability: 'COMING_SOON', isPaidChannel: true, description: 'Carrier SMS', requiredSecrets: [] },
          { channelType: 'GMAIL', displayName: 'Gmail API', category: 'Email', availability: 'COMING_SOON', isPaidChannel: false, description: 'Gmail', requiredSecrets: [] },
        ],
      })),
      listRules: vi.fn(async () => [{
        id: 'rule-1',
        tenantId: 't1',
        applicationId: 'app-1',
        eventDefinitionId: 'evt-1',
        name: 'Overdue Alert',
        status: 'DRAFT',
        priority: 100,
        conditions: [{ field: 'amount', operator: 'gte', value: 500 }],
        targets: [{ targetType: 'USER', value: 'u-1' }],
        actions: [{ actionType: 'INBOX', titleTemplate: 'Overdue' }],
        createdAt: '2026-12-05T00:00:00Z',
        updatedAt: '2026-12-05T00:00:00Z',
      }]),
      testRule: vi.fn(async () => ({
        matched: true,
        schemaErrors: [],
        plannedDeliveries: [{ actionType: 'INBOX', targetType: 'USER', targetValue: 'u-1', renderedTitle: 'Overdue', renderedBody: 'Amount 800' }],
      })),
      updateRuleStatus: vi.fn(async () => ({})),
    },
  },
}));

afterEach(cleanup);

describe('NexaNotify Rules & Coming Soon Connections UI', () => {
  it('renders Draft rule and executes sample-event dry-run preview', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <RulesPage />
      </QueryClientProvider>,
    );

    expect(await screen.findByText('Overdue Alert')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Test with Sample' }));
    expect(await screen.findByText(/Planned 1 delivery action/)).toBeInTheDocument();
  });

  it('displays unavailable connectors as Coming Soon with deferred billing badge', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <ConnectionsPage />
      </QueryClientProvider>,
    );

    expect(await screen.findByText('Transactional SMS')).toBeInTheDocument();
    expect(screen.getByText('Gmail API')).toBeInTheDocument();
    expect(screen.getAllByText('Coming Soon').length).toBeGreaterThanOrEqual(2);
    expect(screen.getByText(/Billing Deferred/i)).toBeInTheDocument();
  });
});
