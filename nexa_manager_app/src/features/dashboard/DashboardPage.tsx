import { Alert, Box, Button, Chip, Stack, Typography } from '@mui/material';
import { Link } from 'react-router-dom';
import { useDashboardContext } from '../../core/auth/useDashboardContext';
import { runtimeConfigurationErrors } from '../../core/config/runtimeErrors';
import { DashboardMetrics } from './DashboardMetrics';
import { TenantDashboardSection } from '../onboarding/TenantDashboardSection';

export function DashboardPage() {
  const { context, activeScope, isRouteAllowed } = useDashboardContext();

  const apps = context?.applications ?? [];
  const tenants = context?.tenants ?? [];
  const activeAppsCount = apps.filter((a) => a.accessStatus === 'ACTIVE').length;
  const expiringCount = apps.filter((a) => a.expiringSoon || a.accessStatus === 'EXPIRED').length;

  const headingByScope = {
    PLATFORM_ADMIN: {
      title: 'Platform Administration Dashboard',
      subtitle: 'Manage Nexa applications, approvals, subscriptions, tenants, and governance within your permitted scope.',
      metrics: [
        { label: 'Applications', value: 'Registry', detail: 'Platform catalog & lifecycle', color: 'primary' as const },
        { label: 'Approvals', value: 'Queue', detail: 'Subscribers, tenants & apps', color: 'warning' as const },
        { label: 'Subscriptions', value: 'Monitored', detail: 'Seats, packages & expiry', color: 'success' as const },
        { label: 'Tenants', value: String(tenants.length), detail: 'Associated tenants', color: 'secondary' as const },
      ],
    },
    APPLICATION_ADMIN: {
      title: 'Application Administration Dashboard',
      subtitle: 'Administer your assigned applications, releases, packages, and scoped application users.',
      metrics: [
        { label: 'Administered Apps', value: String(context?.administeredApplicationIds.length ?? 0), detail: 'Scoped admin access', color: 'primary' as const },
        { label: 'Active Access', value: String(activeAppsCount), detail: 'Launchable apps', color: 'success' as const },
        { label: 'Tenants', value: String(tenants.length), detail: 'Tenant memberships', color: 'secondary' as const },
        { label: 'Attention Needed', value: String(expiringCount), detail: 'Expiring or expired', color: 'warning' as const },
      ],
    },
    TENANT_OWNER: {
      title: 'Tenant & Subscriber Dashboard',
      subtitle: 'View associated applications, subscription statuses, tenant members, and permitted management actions.',
      metrics: [
        { label: 'Tenants', value: String(tenants.length), detail: 'Owned & member tenants', color: 'primary' as const },
        { label: 'Active Apps', value: String(activeAppsCount), detail: 'Approved entitlements', color: 'success' as const },
        { label: 'Attention Needed', value: String(expiringCount), detail: 'Expiring or expired', color: 'warning' as const },
        { label: 'Billing Access', value: context?.canManageBilling ? 'Permitted' : 'View Only', detail: 'Explicitly authorized', color: 'secondary' as const },
      ],
    },
    APPLICATION_USER: {
      title: 'My Applications Dashboard',
      subtitle: 'Access your assigned Nexa applications and permitted user/viewer features.',
      metrics: [
        { label: 'Assigned Apps', value: String(apps.length), detail: 'Across active tenants', color: 'primary' as const },
        { label: 'Active Access', value: String(activeAppsCount), detail: 'Ready to launch', color: 'success' as const },
        { label: 'Tenants', value: String(tenants.length), detail: 'Active memberships', color: 'secondary' as const },
        { label: 'Identity', value: 'Verified', detail: 'NexaAuth session' },
      ],
    },
  }[activeScope];

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>
        {headingByScope.title}
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2.5 }}>
        {headingByScope.subtitle}
      </Typography>

      {runtimeConfigurationErrors.length > 0 && (
        <Alert severity="warning" sx={{ mb: 2 }}>
          {runtimeConfigurationErrors.join('; ')}
        </Alert>
      )}

      {context && context.effectiveRoles.length > 0 && (
        <Stack direction="row" spacing={1} useFlexGap sx={{ mb: 2, flexWrap: 'wrap' }}>
          {context.effectiveRoles.map((role) => (
            <Chip key={role} size="small" label={role} />
          ))}
        </Stack>
      )}

      {activeScope === 'PLATFORM_ADMIN' && (
        <Stack direction="row" spacing={1.5} useFlexGap sx={{ mb: 3, flexWrap: 'wrap' }}>
          {isRouteAllowed('/applications') && (
            <Button component={Link} to="/applications" variant="contained" size="small">
              Manage Applications
            </Button>
          )}
          {isRouteAllowed('/approvals') && (
            <Button component={Link} to="/approvals" variant="outlined" size="small">
              Pending Approvals
            </Button>
          )}
          {isRouteAllowed('/subscriptions') && (
            <Button component={Link} to="/subscriptions" variant="outlined" size="small">
              Manage Subscriptions
            </Button>
          )}
        </Stack>
      )}

      {activeScope === 'APPLICATION_ADMIN' && isRouteAllowed('/applications') && (
        <Stack direction="row" spacing={1.5} useFlexGap sx={{ mb: 3, flexWrap: 'wrap' }}>
          <Button component={Link} to="/applications" variant="contained" size="small">
            Administer Assigned Applications
          </Button>
        </Stack>
      )}

      <DashboardMetrics metrics={headingByScope.metrics} />
      <TenantDashboardSection />
    </Box>
  );
}
