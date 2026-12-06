import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { isReturnPathAuthorized } from '../../core/routing/returnPathValidator';
import { SalesRequestsPage } from './SalesRequestsPage';

const mockUpdateStatus = vi.fn(async () => ({}));
const mockConvert = vi.fn(async () => ({}));

const mockDetail = {
  request: {
    id: 'sr-1',
    requestNumber: 'SRQ-2026-0001',
    applicationId: 'app-1',
    applicationCode: 'NEX-CRM',
    applicationName: 'Nexa CRM',
    packageId: 'pkg-1',
    packageCode: 'PKG_PRO',
    packageName: 'Pro Plan',
    billingCycle: 'YEARLY',
    requestedSeats: 10,
    quotedPrice: 490,
    currency: 'USD',
    customerMode: 'NEW_CUSTOMER',
    accountType: 'BUSINESS',
    businessName: 'Acme Marine',
    contactName: 'Jane Doe',
    contactEmail: 'jane@acme.test',
    notes: 'Interested in fleet rollout next quarter.',
    source: 'EMBEDDED_IFRAME',
    customerRelationship: 'PROSPECT',
    suggestedSubscriberId: 'sub-match-1',
    status: 'QUALIFIED',
    createdAt: '2026-12-04T00:00:00Z',
    updatedAt: '2026-12-04T00:00:00Z',
  },
  auditHistory: [
    {
      id: 'h-1',
      entityType: 'SALES_REQUEST',
      entityId: 'sr-1',
      action: 'STATUS_CHANGED',
      previousStatus: 'IN_REVIEW',
      newStatus: 'QUALIFIED',
      actorUserId: 'admin-1',
      actorDisplayName: 'Platform Admin',
      comments: 'Budget verified',
      createdAt: '2026-12-04T01:00:00Z',
    },
  ],
};

vi.mock('../../core/auth/sessionClaims', () => ({
  getSessionClaims: () => ({ userId: 'admin-1', roles: ['PLATFORM_SUPER_ADMIN'], permissions: [] }),
}));
vi.mock('../applications/hooks/useApplications', () => ({
  useApplications: () => ({ data: [{ id: 'app-1', name: 'Nexa CRM' }] }),
}));
vi.mock('./useSalesRequests', () => ({
  useSalesRequests: () => ({
    data: { items: [mockDetail.request], page: 1, pageSize: 15, totalCount: 1, totalPages: 1 },
    isLoading: false,
    isError: false,
  }),
  useSalesRequestDetail: (id: string | null) => ({
    data: id ? mockDetail : undefined,
    isLoading: false,
  }),
  useSalesRequestMutations: () => ({
    assign: { mutateAsync: vi.fn(), isPending: false },
    addNote: { mutateAsync: vi.fn(), isPending: false },
    recordContact: { mutateAsync: vi.fn(), isPending: false },
    updateStatus: { mutateAsync: mockUpdateStatus, isPending: false },
    linkCustomer: { mutateAsync: vi.fn(), isPending: false },
    createOnboarding: { mutateAsync: vi.fn(), isPending: false },
    convert: { mutateAsync: mockConvert, isPending: false },
  }),
}));

afterEach(cleanup);

describe('SalesRequestsPage & admin RBAC', () => {
  it('renders searchable sales request queue, shows audit history & internal match suggestion, and blocks conversion before linking', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <SalesRequestsPage />
      </QueryClientProvider>,
    );

    expect(screen.getByText('SRQ-2026-0001')).toBeInTheDocument();
    expect(screen.getByText('Acme Marine')).toBeInTheDocument();
    expect(screen.getByText('jane@acme.test')).toBeInTheDocument();
    expect(screen.getByText('Interested in fleet rollout next quarter.')).toBeInTheDocument();
    expect(screen.getByText('PROSPECT')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Review' }));
    expect(await screen.findByText('Sales Request SRQ-2026-0001')).toBeInTheDocument();
    expect(screen.getByText(/Request Message:/)).toBeInTheDocument();
    expect(screen.getAllByText(/Interested in fleet rollout next quarter\./).length).toBeGreaterThanOrEqual(2);
    expect(screen.getByText(/sub-match-1/)).toBeInTheDocument();
    expect(screen.getByText('Budget verified')).toBeInTheDocument();

    // Convert button must be disabled until a customer/tenant record is linked
    expect(screen.getByRole('button', { name: 'Convert Request' })).toBeDisabled();

    // Reject button requires rejection reason
    const rejectBtn = screen.getByRole('button', { name: 'Reject' });
    expect(rejectBtn).toBeDisabled();
    fireEvent.change(screen.getByLabelText(/Rejection Reason/i), { target: { value: 'Out of region' } });
    expect(rejectBtn).toBeEnabled();
  });

  it('restricts /sales-requests route to authorized platform admins only', () => {
    expect(
      isReturnPathAuthorized('/sales-requests', {
        isPlatformAdmin: false,
        isApplicationAdmin: true,
        administeredApplicationIds: ['app-1'],
        canManageSubscriptions: true,
        canManageUsers: true,
        effectivePermissions: [],
      }),
    ).toBe(false);

    expect(
      isReturnPathAuthorized('/sales-requests', {
        isPlatformAdmin: true,
        isApplicationAdmin: false,
        administeredApplicationIds: [],
        canManageSubscriptions: true,
        canManageUsers: true,
        effectivePermissions: [],
      }),
    ).toBe(true);
  });
});
