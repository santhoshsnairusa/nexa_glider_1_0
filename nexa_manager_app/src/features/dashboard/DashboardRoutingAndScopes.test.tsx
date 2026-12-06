import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it } from 'vitest';
import { DashboardContextProvider } from '../../core/auth/DashboardContextProvider';
import { DashboardLayout } from '../../components/layout/DashboardLayout';
import { DashboardPage } from './DashboardPage';
import type { UserDashboardContext } from './dashboardContextTypes';

afterEach(cleanup);

function renderWithContext(context: UserDashboardContext, initialRoute = '/dashboard') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[initialRoute]}>
        <DashboardContextProvider initialContext={context}>
          <Routes>
            <Route element={<DashboardLayout />}>
              <Route path="/dashboard" element={<DashboardPage />} />
            </Route>
          </Routes>
        </DashboardContextProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('Role-based Dashboard routing, multi-tenant selector, scope switching, and expired subscription rules', () => {
  it('supports multi-tenant filtering, explicit billing renewal, and hides Launch for expired apps while never granting app-admin to plain subscribers', () => {
    const context: UserDashboardContext = {
      user: { id: 'sub-1', email: 'owner@acme.com', displayName: 'Acme Owner', status: 'ACTIVE' },
      isPlatformAdmin: false,
      isApplicationAdmin: false,
      isSubscriber: true,
      canManageBilling: true,
      defaultScope: 'TENANT_OWNER',
      availableScopes: ['TENANT_OWNER', 'APPLICATION_USER'],
      effectiveRoles: ['TENANT_OWNER', 'BILLING_ADMIN'],
      effectivePermissions: ['SUBSCRIPTION_MANAGE', 'TENANT_MANAGE_USERS'],
      administeredApplicationIds: [],
      tenants: [
        {
          tenantId: 't-north',
          tenantCode: 'NORTH',
          tenantName: 'Acme North',
          status: 'ACTIVE',
          isOwner: true,
          isTenantAdmin: true,
          canManageUsers: true,
          canManageSubscriptions: true,
          roles: ['TENANT_OWNER'],
        },
        {
          tenantId: 't-south',
          tenantCode: 'SOUTH',
          tenantName: 'Acme South',
          status: 'ACTIVE',
          isOwner: true,
          isTenantAdmin: true,
          canManageUsers: true,
          canManageSubscriptions: true,
          roles: ['TENANT_OWNER'],
        },
      ],
      applications: [
        {
          applicationId: 'app-crm',
          applicationCode: 'CRM',
          applicationName: 'Nexa CRM',
          tenantId: 't-north',
          tenantName: 'Acme North',
          packageName: 'Pro',
          accessStatus: 'EXPIRED',
          subscriptionStatus: 'EXPIRED',
          expiresAt: '2026-01-01T00:00:00Z',
          expiringSoon: false,
          launchUrl: null,
          canManageUsers: true,
          canRenewSubscription: true,
          canAdministerApplication: false,
        },
        {
          applicationId: 'app-hr',
          applicationCode: 'HR',
          applicationName: 'Nexa HR',
          tenantId: 't-south',
          tenantName: 'Acme South',
          packageName: 'Basic',
          accessStatus: 'ACTIVE',
          subscriptionStatus: 'ACTIVE',
          expiresAt: '2027-01-01T00:00:00Z',
          expiringSoon: false,
          launchUrl: 'https://hr.example.com',
          canManageUsers: true,
          canRenewSubscription: false,
          canAdministerApplication: false,
        },
      ],
    };

    renderWithContext(context);

    expect(screen.getByText('Tenant & Subscriber Dashboard')).toBeInTheDocument();
    expect(screen.getByText('Nexa CRM')).toBeInTheDocument();
    expect(screen.getByText('Nexa HR')).toBeInTheDocument();

    // Expired app shows renewal action (billing permitted), NEVER Launch or Administer App
    expect(screen.getByRole('link', { name: /Renew \/ Manage Subscription/i })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Administer App/i })).not.toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: /Launch/i })).toHaveLength(1); // Only Nexa HR

    // Subscriber never sees Platform Approval Center in navigation
    expect(screen.queryByText('Approval center')).not.toBeInTheDocument();
    expect(screen.queryByText('Applications')).not.toBeInTheDocument();

    // Multi-tenant selector filters to Acme North only
    const tenantSelect = screen.getByLabelText('Tenant');
    fireEvent.mouseDown(tenantSelect);
    fireEvent.click(screen.getByRole('option', { name: /Acme North/i }));
    expect(screen.getByText('Nexa CRM')).toBeInTheDocument();
    expect(screen.queryByText('Nexa HR')).not.toBeInTheDocument();
  });

  it('shows informative empty state for application users with no assigned applications and hides admin/billing controls', () => {
    const context: UserDashboardContext = {
      user: { id: 'viewer-1', email: 'viewer@acme.com', displayName: 'Viewer', status: 'ACTIVE' },
      isPlatformAdmin: false,
      isApplicationAdmin: false,
      isSubscriber: false,
      canManageBilling: false,
      defaultScope: 'APPLICATION_USER',
      availableScopes: ['APPLICATION_USER'],
      effectiveRoles: ['USER'],
      effectivePermissions: [],
      administeredApplicationIds: [],
      tenants: [],
      applications: [],
    };

    renderWithContext(context);

    expect(screen.getByText('My Applications Dashboard')).toBeInTheDocument();
    expect(screen.getByText('No applications available')).toBeInTheDocument();
    expect(screen.queryByLabelText('View scope')).not.toBeInTheDocument();
    expect(screen.queryByText('Subscriptions')).not.toBeInTheDocument();
    expect(screen.queryByText('Approval center')).not.toBeInTheDocument();
  });
});
