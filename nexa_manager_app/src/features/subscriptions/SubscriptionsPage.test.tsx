import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SubscriptionsPage } from './SubscriptionsPage';

const mockApps = [{ id: 'app-1', code: 'NEXA-CRM', name: 'Nexa CRM' }];
const mockTenants = [{ id: 'tenant-guid-111', name: 'Acme Marine Corp', code: 'ACME', status: 'ACTIVE' }];
const mockPackages = [{ id: 'pkg-guid-222', packageCode: 'PKG_CRM_PRO_0001', packageName: 'Enterprise Pro', tier: 'ENTERPRISE' }];
const mockRoles = [
  { id: 'role-guid-1', code: 'APPLICATION_USER', name: 'Application User', scope: 'APPLICATION', isActive: true, permissions: [] },
  { id: 'role-guid-2', code: 'APPLICATION_ADMIN', name: 'Application Admin', scope: 'APPLICATION', isActive: true, permissions: [] },
];
const mockSubscriptions = [
  {
    id: 'sub-1',
    applicationId: 'app-1',
    tenantId: 'tenant-guid-111',
    tenantName: 'Acme Marine Corp',
    packageId: 'pkg-guid-222',
    packageName: 'Enterprise Pro',
    subscriptionStart: '2026-01-01T00:00:00Z',
    subscriptionEnd: '2027-01-01T00:00:00Z',
    licensedUserLimit: 25,
    activeAllocationCount: 4,
    status: 'ACTIVE',
    approvalStatus: 'APPROVED',
    paymentStatus: 'PAID',
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
];
const mockAllocations = [
  {
    id: 'alloc-1',
    applicationId: 'app-1',
    subscriptionId: 'sub-1',
    tenantId: 'tenant-guid-111',
    tenantName: 'Acme Marine Corp',
    userId: 'user-guid-333',
    userDisplayName: 'Alex Morgan',
    packageId: 'pkg-guid-222',
    packageName: 'Enterprise Pro',
    roleId: 'APPLICATION_ADMIN',
    allocationStart: '2026-01-01T00:00:00Z',
    approvalStatus: 'APPROVED',
    allocationStatus: 'ACTIVE',
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  },
];

vi.mock('../../core/auth/sessionClaims', () => ({
  getSessionClaims: () => ({ userId: 'admin-1', roles: ['PLATFORM_SUPER_ADMIN'], permissions: [] }),
}));
vi.mock('../../core/di/container', () => ({
  container: {
    users: {
      searchUsers: vi.fn(async () => ({
        items: [
          { id: 'user-guid-444', email: 'priya@acme.test', displayName: 'Priya Nair' },
          { id: 'user-guid-333', email: 'alex@acme.test', displayName: 'Alex Morgan' },
        ],
        page: 1,
        pageSize: 25,
        totalCount: 2,
      })),
      getUser: vi.fn(async (id: string) => ({ id, email: 'user@acme.test', displayName: 'Resolved User' })),
      getCurrentUser: vi.fn(async () => ({ id: 'admin-1', email: 'admin@nexa.test', displayName: 'Admin User' })),
    },
  },
}));
vi.mock('../applications/hooks/useApplications', () => ({
  useApplications: () => ({ data: mockApps, isLoading: false, isError: false }),
}));
vi.mock('../tenants/useTenants', () => ({
  useTenants: () => ({ data: [], isLoading: false, isError: false }),
}));
vi.mock('../onboarding/useOnboarding', () => ({
  useMyTenants: () => ({ data: mockTenants, isLoading: false, isError: false }),
}));
vi.mock('../packages/usePackages', () => ({
  usePackages: () => ({ data: mockPackages, isLoading: false, isError: false }),
}));
vi.mock('../rbac/useRbac', () => ({
  useRoles: () => ({ data: mockRoles, isLoading: false, isError: false }),
}));
vi.mock('./useSubscriptions', () => ({
  useSubscriptions: () => ({ data: mockSubscriptions, isLoading: false, isError: false }),
  useAllocations: () => ({ data: mockAllocations, isLoading: false, isError: false }),
  useCreateSubscription: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useCreateAllocation: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useRevokeAllocation: () => ({ mutate: vi.fn(), isPending: false }),
}));

function renderPage() {
  window.history.replaceState({}, '', '/subscriptions?applicationId=app-1');
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <SubscriptionsPage />
    </QueryClientProvider>,
  );
}

afterEach(() => {
  cleanup();
  window.history.replaceState({}, '', '/');
});

describe('SubscriptionsPage', () => {
  it('displays tenant name, package name, user name, and role name instead of raw IDs with IDs in tooltips', () => {
    renderPage();

    // Subscriptions tab: shows readable names, not raw GUIDs
    const tenantCell = screen.getByText('Acme Marine Corp');
    const packageCell = screen.getByText('Enterprise Pro');
    expect(tenantCell).toBeInTheDocument();
    expect(packageCell).toBeInTheDocument();
    expect(screen.queryByText('tenant-guid-111')).not.toBeInTheDocument();
    expect(screen.queryByText('pkg-guid-222')).not.toBeInTheDocument();
    expect(screen.getByText('25 (21 remaining)')).toBeInTheDocument();

    // Tooltips expose the underlying IDs
    expect(tenantCell).toHaveAttribute('aria-label', 'Tenant ID: tenant-guid-111');
    expect(packageCell).toHaveAttribute('aria-label', 'Package ID: pkg-guid-222');

    // Switch to Allocations tab and verify tenant name, package name, user name, and role name with ID tooltips
    fireEvent.click(screen.getByRole('tab', { name: 'Allocations' }));
    const allocUser = screen.getByText('Alex Morgan');
    const allocTenant = screen.getByText('Acme Marine Corp');
    const allocPkg = screen.getByText('Enterprise Pro');
    const allocRole = screen.getByText('Application Admin');
    expect(allocUser).toHaveAttribute('aria-label', 'User ID: user-guid-333');
    expect(allocTenant).toHaveAttribute('aria-label', 'Tenant ID: tenant-guid-111');
    expect(allocPkg).toHaveAttribute('aria-label', 'Package ID: pkg-guid-222');
    expect(allocRole).toHaveAttribute('aria-label', 'Role ID: role-guid-2 (APPLICATION_ADMIN)');
  });

  it('uses searchable User name selector and Role name dropdown in the Allocate user dialog', async () => {
    renderPage();

    fireEvent.click(screen.getByRole('tab', { name: 'Allocations' }));
    fireEvent.click(screen.getByRole('button', { name: 'Allocate user' }));

    const dialog = screen.getByRole('dialog');

    // Should NOT render raw Tenant ID, User ID, or Role ID text inputs inside the dialog
    expect(within(dialog).queryByLabelText(/Tenant ID/i)).not.toBeInTheDocument();
    expect(within(dialog).queryByLabelText(/User ID/i)).not.toBeInTheDocument();
    expect(within(dialog).queryByLabelText(/Role ID/i)).not.toBeInTheDocument();

    // Selecting a subscription displays Tenant Name in the Tenant field with Tenant ID in tooltip
    const subscriptionSelect = within(dialog).getByRole('combobox', { name: /Subscription/i });
    fireEvent.mouseDown(subscriptionSelect);
    fireEvent.click(await screen.findByRole('option', { name: 'Acme Marine Corp — Enterprise Pro' }));

    const tenantInput = within(dialog).getByRole('textbox', { name: /Tenant/i }) as HTMLInputElement;
    expect(tenantInput.value).toBe('Acme Marine Corp');
    expect(within(dialog).queryByText(/tenant-guid-111/)).not.toBeInTheDocument();
    expect(tenantInput.closest('[aria-label]')?.getAttribute('aria-label')).toBe('Tenant ID: tenant-guid-111');

    // Searchable user selector lists user names and populates user name on select
    const userCombo = within(dialog).getByRole('combobox', { name: /User/i });
    fireEvent.mouseDown(userCombo);
    const priyaOption = await screen.findByText('Priya Nair');
    fireEvent.click(priyaOption);
    await waitFor(() => expect(userCombo).toHaveValue('Priya Nair'));

    // Role dropdown lists readable role names
    const roleSelect = within(dialog).getByRole('combobox', { name: /Role/i });
    fireEvent.mouseDown(roleSelect);
    expect(await screen.findByRole('option', { name: 'Application User' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Application Admin' })).toBeInTheDocument();

    // Allocation start and end dates default to current local date and time (YYYY-MM-DDTHH:mm)
    const startInput = within(dialog).getByLabelText(/Allocation start/i) as HTMLInputElement;
    const endInput = within(dialog).getByLabelText(/Allocation end/i) as HTMLInputElement;
    expect(startInput.value).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/);
    expect(endInput.value).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/);
    expect(startInput.value).toBe(endInput.value);
  });
});
