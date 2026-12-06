import { useMemo, useState, type FormEvent } from 'react';
import {
  Alert, Avatar, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, TextField, Tooltip, Typography,
} from '@mui/material';
import { Add, AdminPanelSettings, Autorenew, Launch, People } from '@mui/icons-material';
import { Link } from 'react-router-dom';
import { useDashboardContext } from '../../core/auth/useDashboardContext';
import {
  useAllocateTenantUser,
  useApproveTenantMember,
  useAuthorizeLaunch,
  useEligibleApplications,
  useInviteTenantMember,
  useSubmitTenantApplicationRequests,
  useTenantMembers,
} from './useOnboarding';
import type { ApplicationSelectionInput } from './onboardingTypes';
import type { DashboardEnrichedApplication } from '../dashboard/dashboardContextTypes';
import { EligibleApplicationMultiSelector } from './EligibleApplicationMultiSelector';

export function TenantDashboardSection() {
  const { context, selectedTenantId, setSelectedTenantId, refetch } = useDashboardContext();
  const authorizeLaunch = useAuthorizeLaunch();
  const submitAppRequests = useSubmitTenantApplicationRequests();

  const [error, setError] = useState<string>();
  const [info, setInfo] = useState<string>();
  const [manageTenantId, setManageTenantId] = useState<string>('');
  const [requestDialogOpen, setRequestDialogOpen] = useState(false);
  const [requestTenantId, setRequestTenantId] = useState<string>('');
  const [selectedApps, setSelectedApps] = useState<ApplicationSelectionInput[]>([]);

  const eligibleAppsQuery = useEligibleApplications(requestDialogOpen);

  const allTenants = useMemo(() => context?.tenants ?? [], [context?.tenants]);
  const activeManageableTenants = useMemo(
    () => allTenants.filter((tenant) => tenant.status === 'ACTIVE' && tenant.canManageUsers),
    [allTenants],
  );
  const activeRequestTenants = useMemo(
    () => allTenants.filter((tenant) => tenant.status === 'ACTIVE' && (tenant.isOwner || tenant.isTenantAdmin)),
    [allTenants],
  );

  const allApps = useMemo(() => context?.applications ?? [], [context?.applications]);
  const visibleApps = useMemo(
    () => (selectedTenantId ? allApps.filter((app) => app.tenantId === selectedTenantId) : allApps),
    [allApps, selectedTenantId],
  );

  const effectiveRequestTenantId =
    requestTenantId ||
    (selectedTenantId && activeRequestTenants.some((t) => t.tenantId === selectedTenantId)
      ? selectedTenantId
      : activeRequestTenants[0]?.tenantId || '');

  const approvedAppsForManagedTenant = useMemo(
    () => allApps.filter((item) => item.tenantId === manageTenantId && item.accessStatus === 'ACTIVE'),
    [allApps, manageTenantId],
  );

  const handleLaunch = async (app: DashboardEnrichedApplication) => {
    setError(undefined);
    setInfo(undefined);
    try {
      const auth = await authorizeLaunch.mutateAsync({
        tenantId: app.tenantId,
        applicationId: app.applicationId,
      });
      if (!auth.allowed || !auth.launchUrl) {
        setError(auth.message || 'Launch access is not currently permitted.');
        return;
      }
      window.open(auth.launchUrl, '_blank', 'noopener,noreferrer');
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to authorize application launch.'));
    }
  };

  const handleRequestApplications = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    setInfo(undefined);
    if (!effectiveRequestTenantId || selectedApps.length === 0) {
      setError('Select a tenant and at least one eligible application.');
      return;
    }
    try {
      const created = await submitAppRequests.mutateAsync({
        tenantId: effectiveRequestTenantId,
        applications: selectedApps,
      });
      setRequestDialogOpen(false);
      setSelectedApps([]);
      await refetch();
      setInfo(`Submitted ${created.length} application access request(s) with PENDING status.`);
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to submit application access requests.'));
    }
  };

  return (
    <Box sx={{ mt: 3 }}>
      <Box
        sx={{
          display: 'flex',
          flexDirection: { xs: 'column', sm: 'row' },
          justifyContent: 'space-between',
          alignItems: { xs: 'stretch', sm: 'center' },
          gap: 2,
          mb: 2,
        }}
      >
        <Box>
          <Typography variant="h5" sx={{ fontWeight: 800 }}>My Applications</Typography>
          <Typography color="text.secondary">
            Assigned applications, subscription statuses, and permitted actions
          </Typography>
        </Box>
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ alignItems: { sm: 'center' } }}>
          {allTenants.length > 1 && (
            <TextField
              select
              size="small"
              label="Tenant"
              aria-label="Filter by tenant"
              value={selectedTenantId}
              onChange={(event) => setSelectedTenantId(event.target.value)}
              sx={{ minWidth: 210, bgcolor: 'background.paper' }}
            >
              <MenuItem value="">All tenants ({allTenants.length})</MenuItem>
              {allTenants.map((tenant) => (
                <MenuItem key={tenant.tenantId} value={tenant.tenantId}>
                  {tenant.tenantName} ({tenant.status})
                </MenuItem>
              ))}
            </TextField>
          )}
          {activeManageableTenants.length > 0 && (
            <Button
              variant="outlined"
              startIcon={<People />}
              onClick={() =>
                setManageTenantId(
                  selectedTenantId && activeManageableTenants.some((t) => t.tenantId === selectedTenantId)
                    ? selectedTenantId
                    : activeManageableTenants[0].tenantId,
                )
              }
            >
              Manage Users
            </Button>
          )}
          {activeRequestTenants.length > 0 && (
            <Button
              variant="contained"
              startIcon={<Add />}
              onClick={() => {
                setRequestTenantId(effectiveRequestTenantId);
                setSelectedApps([]);
                setRequestDialogOpen(true);
              }}
            >
              Request Applications
            </Button>
          )}
        </Stack>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      {info && <Alert severity="success" sx={{ mb: 2 }}>{info}</Alert>}

      {visibleApps.length === 0 ? (
        <Paper variant="outlined" sx={{ p: 3 }}>
          <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 0.5 }}>
            No applications available
          </Typography>
          <Typography color="text.secondary" sx={{ mb: 2 }}>
            {selectedTenantId
              ? 'No applications are currently assigned or requested under the selected tenant.'
              : 'Your identity does not currently have any active or requested application entitlements. Register a subscriber/tenant or contact your tenant administrator to request access.'}
          </Typography>
          <Stack direction="row" spacing={1}>
            <Button component={Link} to="/onboarding" variant="outlined" size="small">
              Subscriber &amp; Tenant Registration
            </Button>
          </Stack>
        </Paper>
      ) : (
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)', xl: 'repeat(3, 1fr)' }, gap: 2 }}>
          {visibleApps.map((app) => {
            const canLaunch = app.accessStatus === 'ACTIVE' && Boolean(app.launchUrl);
            return (
              <Paper
                key={`${app.tenantId}-${app.applicationId}`}
                variant="outlined"
                sx={{ p: 2, display: 'flex', flexDirection: 'column', gap: 1.5 }}
              >
                <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5 }}>
                  <Avatar src={app.iconUrl || undefined} alt={app.applicationName}>
                    {app.applicationName.slice(0, 1).toUpperCase()}
                  </Avatar>
                  <Box sx={{ flex: 1, minWidth: 0 }}>
                    <Typography sx={{ fontWeight: 800 }} noWrap>{app.applicationName}</Typography>
                    <Typography variant="caption" color="text.secondary" sx={{ display: 'block' }} noWrap>
                      <Tooltip title={`Tenant ID: ${app.tenantId}`} arrow>
                        <Box component="span" sx={{ cursor: 'help' }}>{app.tenantName}</Box>
                      </Tooltip>
                      {' · '}
                      <Tooltip title={app.packageId ? `Package ID: ${app.packageId}` : 'Standard package'} arrow>
                        <Box component="span" sx={{ cursor: 'help' }}>{app.packageName || 'Standard package'}</Box>
                      </Tooltip>
                    </Typography>
                  </Box>
                </Box>

                <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
                  <Chip
                    size="small"
                    label={app.accessStatus}
                    color={
                      app.accessStatus === 'ACTIVE'
                        ? 'success'
                        : app.accessStatus === 'PENDING'
                          ? 'warning'
                          : 'error'
                    }
                  />
                  {app.expiringSoon && <Chip size="small" label="Expiring soon" color="warning" variant="outlined" />}
                  {app.roleCode && <Chip size="small" label={app.roleCode} variant="outlined" />}
                </Stack>

                <Typography variant="caption" color="text.secondary">
                  Subscription: {app.subscriptionStatus} · Expiry:{' '}
                  {app.expiresAt ? new Date(app.expiresAt).toLocaleDateString() : 'No expiry set'}
                </Typography>

                <Box sx={{ mt: 'auto', display: 'flex', gap: 1, flexWrap: 'wrap' }}>
                  {canLaunch && (
                    <Button
                      size="small"
                      variant="contained"
                      endIcon={<Launch />}
                      disabled={authorizeLaunch.isPending}
                      onClick={() => void handleLaunch(app)}
                    >
                      Launch
                    </Button>
                  )}
                  {app.canRenewSubscription && (
                    <Button
                      component={Link}
                      to={`/subscriptions?tenantId=${encodeURIComponent(app.tenantId)}&applicationId=${encodeURIComponent(app.applicationId)}`}
                      size="small"
                      variant="outlined"
                      color="warning"
                      startIcon={<Autorenew />}
                    >
                      Renew / Manage Subscription
                    </Button>
                  )}
                  {app.canAdministerApplication && (
                    <Button
                      component={Link}
                      to={`/applications/${encodeURIComponent(app.applicationId)}`}
                      size="small"
                      variant="outlined"
                      startIcon={<AdminPanelSettings />}
                    >
                      Administer App
                    </Button>
                  )}
                  {app.canManageUsers && (
                    <Button
                      size="small"
                      variant="outlined"
                      startIcon={<People />}
                      onClick={() => setManageTenantId(app.tenantId)}
                    >
                      Manage Users
                    </Button>
                  )}
                </Box>
              </Paper>
            );
          })}
        </Box>
      )}

      <Dialog open={requestDialogOpen} onClose={() => setRequestDialogOpen(false)} fullWidth maxWidth="md">
        <Box component="form" onSubmit={handleRequestApplications}>
          <DialogTitle>Request Applications</DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              <TextField
                select
                label="Tenant"
                value={effectiveRequestTenantId}
                onChange={(event) => setRequestTenantId(event.target.value)}
                required
              >
                {activeRequestTenants.map((tenant) => (
                  <MenuItem key={tenant.tenantId} value={tenant.tenantId}>
                    {tenant.tenantName} ({tenant.tenantCode})
                  </MenuItem>
                ))}
              </TextField>
              <EligibleApplicationMultiSelector
                applications={eligibleAppsQuery.data ?? []}
                selected={selectedApps}
                onChange={setSelectedApps}
                isLoading={eligibleAppsQuery.isLoading}
              />
            </Stack>
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setRequestDialogOpen(false)}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={submitAppRequests.isPending || selectedApps.length === 0}>
              Submit requests
            </Button>
          </DialogActions>
        </Box>
      </Dialog>

      {manageTenantId && (
        <ManageTenantUsersDialog
          tenantId={manageTenantId}
          approvedApplications={approvedAppsForManagedTenant}
          onClose={() => setManageTenantId('')}
        />
      )}
    </Box>
  );
}

function ManageTenantUsersDialog({
  tenantId,
  approvedApplications,
  onClose,
}: {
  tenantId: string;
  approvedApplications: DashboardEnrichedApplication[];
  onClose: () => void;
}) {
  const membersQuery = useTenantMembers(tenantId, true);
  const inviteMember = useInviteTenantMember(tenantId);
  const approveMember = useApproveTenantMember(tenantId);
  const allocateUser = useAllocateTenantUser(tenantId);

  const [emailOrUserId, setEmailOrUserId] = useState('');
  const [selectedAppByMember, setSelectedAppByMember] = useState<Record<string, string>>({});
  const [error, setError] = useState<string>();
  const [success, setSuccess] = useState<string>();

  const defaultAppId = approvedApplications[0]?.applicationId ?? '';

  const handleInvite = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    setSuccess(undefined);
    try {
      await inviteMember.mutateAsync({ emailOrUserId: emailOrUserId.trim() });
      setEmailOrUserId('');
      setSuccess('User invitation submitted.');
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to invite registered user.'));
    }
  };

  const handleApprove = async (userId: string) => {
    setError(undefined);
    setSuccess(undefined);
    try {
      await approveMember.mutateAsync({ userId });
      setSuccess('Tenant member approved.');
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to approve tenant member.'));
    }
  };

  const handleAllocate = async (userId: string) => {
    setError(undefined);
    setSuccess(undefined);
    const applicationId = selectedAppByMember[userId] || defaultAppId;
    if (!applicationId) {
      setError('No approved application available to allocate.');
      return;
    }
    try {
      await allocateUser.mutateAsync({ applicationId, userId });
      setSuccess('User allocated to application.');
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to allocate user to application.'));
    }
  };

  return (
    <Dialog open onClose={onClose} fullWidth maxWidth="md">
      <DialogTitle>Manage Tenant Users</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}
          {success && <Alert severity="success">{success}</Alert>}

          <Box component="form" onSubmit={handleInvite} sx={{ display: 'flex', gap: 1 }}>
            <TextField
              size="small"
              label="Registered user email or ID"
              value={emailOrUserId}
              onChange={(event) => setEmailOrUserId(event.target.value)}
              fullWidth
              required
            />
            <Button type="submit" variant="contained" disabled={inviteMember.isPending}>Invite</Button>
          </Box>

          {membersQuery.isLoading ? (
            <Typography color="text.secondary">Loading tenant members...</Typography>
          ) : (membersQuery.data ?? []).length === 0 ? (
            <Typography color="text.secondary">No tenant members found.</Typography>
          ) : (
            <Stack spacing={1.5}>
              {(membersQuery.data ?? []).map((member) => (
                <Paper key={member.membershipId} variant="outlined" sx={{ p: 1.5 }}>
                  <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'flex-start', sm: 'center' }, gap: 1 }}>
                    <Box>
                      <Typography sx={{ fontWeight: 700 }}>{member.displayName}</Typography>
                      <Typography variant="caption" color="text.secondary">
                        {member.email} · {member.tenantRoles.join(', ') || 'Member'}
                      </Typography>
                    </Box>
                    <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
                      <Chip size="small" label={member.status} color={member.status === 'ACTIVE' ? 'success' : 'warning'} />
                      {member.status === 'PENDING' && (
                        <Button size="small" variant="outlined" onClick={() => void handleApprove(member.userId)} disabled={approveMember.isPending}>
                          Approve member
                        </Button>
                      )}
                      {member.status === 'ACTIVE' && approvedApplications.length > 0 && (
                        <>
                          <TextField
                            select
                            size="small"
                            label="Application"
                            value={selectedAppByMember[member.userId] || defaultAppId}
                            onChange={(event) => setSelectedAppByMember({ ...selectedAppByMember, [member.userId]: event.target.value })}
                            sx={{ minWidth: 160 }}
                          >
                            {approvedApplications.map((app) => (
                              <MenuItem key={app.applicationId} value={app.applicationId}>{app.applicationName}</MenuItem>
                            ))}
                          </TextField>
                          <Button size="small" variant="contained" onClick={() => void handleAllocate(member.userId)} disabled={allocateUser.isPending}>
                            Allocate
                          </Button>
                        </>
                      )}
                    </Stack>
                  </Box>
                </Paper>
              ))}
            </Stack>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Close</Button>
      </DialogActions>
    </Dialog>
  );
}

function getErrorMessage(reason: unknown, fallback: string): string {
  if (reason && typeof reason === 'object' && 'response' in reason) {
    const data = (reason as { response?: { data?: { error?: { message?: string } | string } } }).response?.data;
    if (typeof data?.error === 'string') return data.error;
    if (data?.error?.message) return data.error.message;
  }
  return fallback;
}
