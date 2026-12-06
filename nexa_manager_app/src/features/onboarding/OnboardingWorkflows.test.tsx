import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { SubscriberRegistrationPage } from './SubscriberRegistrationPage';
import { TenantDashboardSection } from './TenantDashboardSection';
import { ApprovalCenterPage } from '../approvals/ApprovalCenterPage';

const registerSubscriber = vi.hoisted(() => vi.fn());
const registerAdditionalTenant = vi.hoisted(() => vi.fn());
const decideApplicationRequest = vi.hoisted(() => vi.fn());
const authorizeLaunch = vi.hoisted(() => vi.fn());

vi.mock('@mui/icons-material', () => ({
  Add: () => null,
  Launch: () => null,
  People: () => null,
  Cancel: () => null,
  CheckCircle: () => null,
  Visibility: () => null,
}));
vi.mock('../../core/auth/sessionClaims', () => ({
  getSessionClaims: () => ({ roles: ['USER'], permissions: [], userId: 'user-owner-1' }),
}));
vi.mock('../../core/auth/useDashboardContext', () => ({
  useDashboardContext: () => ({
    selectedTenantId: null,
    setSelectedTenantId: vi.fn(),
    refetch: vi.fn(),
    context: {
      isPlatformAdmin: false,
      isApplicationAdmin: false,
      administeredApplicationIds: [],
      canManageSubscriptions: false,
      canManageUsers: true,
      effectivePermissions: [],
      tenants: [{ tenantId: 'tenant-1', tenantName: 'Acme Ops', status: 'ACTIVE', isOwner: true, isTenantAdmin: true, canManageUsers: true, canManageBilling: true, canRenewSubscription: true }],
      applications: [
        {
          applicationId: 'app-1',
          applicationCode: 'NEX-ATLAS',
          applicationName: 'Atlas Suite',
          tenantId: 'tenant-1',
          tenantName: 'Acme Ops',
          packageName: 'Basic',
          accessStatus: 'ACTIVE',
          subscriptionStatus: 'ACTIVE',
          expiresAt: '2027-01-01T00:00:00Z',
          expiringSoon: false,
          canLaunch: true,
          launchUrl: 'https://atlas.example.test',
          canManageUsers: true,
        },
        {
          applicationId: 'app-2',
          applicationCode: 'NEX-FLEET',
          applicationName: 'Fleet Manager',
          tenantId: 'tenant-1',
          tenantName: 'Acme Ops',
          packageName: 'Advanced',
          accessStatus: 'PENDING',
          subscriptionStatus: 'PENDING',
          expiresAt: null,
          expiringSoon: false,
          canLaunch: false,
          launchUrl: null,
          canManageUsers: true,
        },
      ],
    },
  }),
}));
vi.mock('../lookups/useLookups', () => ({
  useLookup: () => ({
    data: {
      code: 'SUBSCRIBER_TYPE',
      values: [
        { id: 'st-1', code: 'INDIVIDUAL', displayName: 'Individual', sortOrder: 10, isActive: true },
        { id: 'st-2', code: 'ORGANIZATION', displayName: 'Organization', sortOrder: 20, isActive: true },
      ],
    },
    isError: false,
  }),
}));
vi.mock('./useOnboarding', () => ({
  useEligibleApplications: () => ({
    data: [
      {
        id: 'app-1',
        code: 'NEX-ATLAS',
        name: 'Atlas Suite',
        status: 'ACTIVE',
        packages: [{ id: 'pkg-1', packageCode: 'PKG_ATLAS_BSC_0001', packageName: 'Basic', tier: 'BASIC', minimumUsers: 1, maximumUsers: 5 }],
      },
      {
        id: 'app-2',
        code: 'NEX-FLEET',
        name: 'Fleet Manager',
        status: 'ACTIVE',
        packages: [{ id: 'pkg-2', packageCode: 'PKG_FLEET_ADV_0001', packageName: 'Advanced', tier: 'ADVANCED', minimumUsers: 1, maximumUsers: 20 }],
      },
    ],
    isLoading: false,
  }),
  useMySubscribers: () => ({
    data: [{ id: 'sub-1', ownerUserId: 'user-owner-1', subscriberType: 'ORGANIZATION', displayName: 'Acme Maritime', contactEmail: 'ops@acme.test', status: 'ACTIVE', createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }],
  }),
  useMyTenants: () => ({
    data: [{ id: 'tenant-1', subscriberId: 'sub-1', ownerUserId: 'user-owner-1', code: 'ACME-OPS', name: 'Acme Ops', status: 'ACTIVE', createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }],
  }),
  useRegisterSubscriber: () => ({ mutateAsync: registerSubscriber, isPending: false }),
  useRegisterAdditionalTenant: () => ({ mutateAsync: registerAdditionalTenant, isPending: false }),
  useSubmitTenantApplicationRequests: () => ({ mutateAsync: vi.fn(), isPending: false }),
  usePendingApprovals: () => ({
    data: {
      subscribers: [{ id: 'sub-p1', ownerUserId: 'u-1', ownerDisplayName: 'Alex Morgan', subscriberType: 'INDIVIDUAL', displayName: 'Alex Consulting', contactEmail: 'alex@test.com', status: 'PENDING', createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }],
      tenants: [{ id: 'ten-p1', code: 'ALEX-WS', name: 'Alex Workspace', ownerDisplayName: 'Alex Morgan', status: 'PENDING', createdAt: '2026-12-01T00:00:00Z', updatedAt: '2026-12-01T00:00:00Z' }],
      applicationRequests: [{
        id: 'req-1',
        applicationId: 'app-1',
        applicationCode: 'NEX-ATLAS',
        applicationName: 'Atlas Suite',
        tenantId: 'tenant-1',
        tenantName: 'Acme Ops',
        userId: 'u-1',
        userDisplayName: 'Alex Morgan',
        userEmail: 'alex@acme.test',
        packageName: 'Basic',
        requestedStart: '2026-12-01T00:00:00Z',
        status: 'PENDING',
        requestedAt: '2026-12-01T00:00:00Z',
        requestMessage: 'Need Q1 onboarding access for 5 users.',
      }],
      history: [],
    },
    isLoading: false,
    isError: false,
  }),
  useDecideSubscriber: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDecideTenant: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDecideApplicationRequest: () => ({ mutateAsync: decideApplicationRequest, isPending: false }),
  useDashboardApplications: () => ({
    data: [
      {
        applicationId: 'app-1',
        applicationCode: 'NEX-ATLAS',
        applicationName: 'Atlas Suite',
        tenantId: 'tenant-1',
        tenantName: 'Acme Ops',
        packageName: 'Basic',
        accessStatus: 'ACTIVE',
        subscriptionStatus: 'ACTIVE',
        expiresAt: '2027-01-01T00:00:00Z',
        expiringSoon: false,
        launchUrl: 'https://atlas.example.test',
        canManageUsers: true,
      },
      {
        applicationId: 'app-2',
        applicationCode: 'NEX-FLEET',
        applicationName: 'Fleet Manager',
        tenantId: 'tenant-1',
        tenantName: 'Acme Ops',
        packageName: 'Advanced',
        accessStatus: 'PENDING',
        subscriptionStatus: 'PENDING',
        expiresAt: null,
        expiringSoon: false,
        launchUrl: null,
        canManageUsers: true,
      },
    ],
    isLoading: false,
  }),
  useAuthorizeLaunch: () => ({ mutateAsync: authorizeLaunch, isPending: false }),
  useTenantMembers: () => ({ data: [], isLoading: false }),
  useInviteTenantMember: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useApproveTenantMember: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useAllocateTenantUser: () => ({ mutateAsync: vi.fn(), isPending: false }),
}));

afterEach(cleanup);
beforeEach(() => {
  registerSubscriber.mockReset();
  registerAdditionalTenant.mockReset();
  decideApplicationRequest.mockReset();
  authorizeLaunch.mockReset();
  registerSubscriber.mockResolvedValue({ subscriber: { id: 'sub-new', status: 'PENDING' }, tenant: { id: 'ten-new', status: 'PENDING' }, applicationRequests: [{ id: 'r1' }, { id: 'r2' }] });
  decideApplicationRequest.mockResolvedValue({ id: 'req-1', status: 'APPROVED' });
  authorizeLaunch.mockResolvedValue({ allowed: true, launchUrl: 'https://atlas.example.test' });
});

describe('Subscriber/Tenant onboarding, approvals, and dashboard UI', () => {
  it('submits organization subscriber registration with multiple selected eligible applications', async () => {
    render(<SubscriberRegistrationPage />);

    // Select Organization from lookup
    fireEvent.mouseDown(screen.getByLabelText(/Subscriber type/i));
    fireEvent.click(await screen.findByRole('option', { name: 'Organization' }));

    fireEvent.change(screen.getByLabelText(/Subscriber display name/i), { target: { value: 'Nordic Shipping' } });
    fireEvent.change(screen.getByLabelText(/Organization name/i), { target: { value: 'Nordic Shipping AS' } });
    fireEvent.change(screen.getByLabelText(/Contact email/i), { target: { value: 'ops@nordic.test' } });
    fireEvent.change(screen.getByLabelText(/Tenant name/i), { target: { value: 'Nordic Fleet' } });

    // Select both eligible applications
    fireEvent.click(screen.getByLabelText(/Atlas Suite/i));
    fireEvent.click(screen.getByLabelText(/Fleet Manager/i));

    fireEvent.click(screen.getByRole('button', { name: /Submit registration/i }));

    await waitFor(() => expect(registerSubscriber).toHaveBeenCalledWith(expect.objectContaining({
      subscriberType: 'ORGANIZATION',
      displayName: 'Nordic Shipping',
      organizationName: 'Nordic Shipping AS',
      applications: [
        expect.objectContaining({ applicationId: 'app-1', packageId: 'pkg-1' }),
        expect.objectContaining({ applicationId: 'app-2', packageId: 'pkg-2' }),
      ],
    })));
  });

  it('approves an individual application access request with comments in Pending Approvals', async () => {
    render(<ApprovalCenterPage />);

    fireEvent.click(screen.getByRole('tab', { name: /Application requests/i }));
    expect(screen.getByText('alex@acme.test')).toBeInTheDocument();
    expect(screen.getByText('Need Q1 onboarding access for 5 users.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'View' }));
    const viewDialog = screen.getByRole('dialog');
    expect(within(viewDialog).getByText(/alex@acme\.test/)).toBeInTheDocument();
    expect(within(viewDialog).getByText(/Need Q1 onboarding access for 5 users\./)).toBeInTheDocument();
    fireEvent.click(within(viewDialog).getByRole('button', { name: 'Close' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());

    fireEvent.click(screen.getByRole('button', { name: 'Approve' }));

    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Comments/i), { target: { value: 'Approved for Q1 rollout' } });
    fireEvent.click(within(dialog).getByRole('button', { name: /Confirm approval/i }));

    await waitFor(() => expect(decideApplicationRequest).toHaveBeenCalledWith({
      requestId: 'req-1',
      action: 'approve',
      comments: 'Approved for Q1 rollout',
    }));
  });

  it('shows launch button only for approved active applications and validates launch with backend', async () => {
    const openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
    render(
      <MemoryRouter>
        <TenantDashboardSection />
      </MemoryRouter>,
    );

    const launchButtons = screen.getAllByRole('button', { name: 'Launch' });
    expect(launchButtons).toHaveLength(1); // Hidden for PENDING Fleet Manager

    fireEvent.click(launchButtons[0]);
    await waitFor(() => expect(authorizeLaunch).toHaveBeenCalledWith({
      tenantId: 'tenant-1',
      applicationId: 'app-1',
    }));
    expect(openSpy).toHaveBeenCalledWith('https://atlas.example.test', '_blank', 'noopener,noreferrer');
    openSpy.mockRestore();
  });
});
