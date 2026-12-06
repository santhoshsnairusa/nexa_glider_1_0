import { useMemo, useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, Tab, Tabs, TextField, Tooltip, Typography,
} from '@mui/material';
import Add from '@mui/icons-material/Add';
import Block from '@mui/icons-material/Block';
import { useApplications } from '../applications/hooks/useApplications';
import { useMyTenants } from '../onboarding/useOnboarding';
import { usePackages } from '../packages/usePackages';
import { useRoles } from '../rbac/useRbac';
import { useTenants } from '../tenants/useTenants';
import { UserSelector } from '../users/UserSelector';
import {
  useAllocations,
  useCreateAllocation,
  useCreateSubscription,
  useRevokeAllocation,
  useSubscriptions,
} from './useSubscriptions';

interface RoleChoice {
  value: string;
  name: string;
  id: string;
  code: string;
}

const FALLBACK_ROLE_CHOICES: RoleChoice[] = [
  { value: 'STANDARD_USER', name: 'Standard User', id: 'STANDARD_USER', code: 'STANDARD_USER' },
  { value: 'APPLICATION_USER', name: 'Application User', id: 'APPLICATION_USER', code: 'APPLICATION_USER' },
  { value: 'APPLICATION_ADMIN', name: 'Application Admin', id: 'APPLICATION_ADMIN', code: 'APPLICATION_ADMIN' },
  { value: 'VIEWER', name: 'Viewer', id: 'VIEWER', code: 'VIEWER' },
];

function readInitialApplicationId(): string {
  if (typeof window === 'undefined') return '';
  return new URLSearchParams(window.location.search).get('applicationId') ?? '';
}

function toLocalDateTimeInputValue(date = new Date()): string {
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export function SubscriptionsPage() {
  const applicationsQuery = useApplications();
  const tenantsQuery = useTenants();
  const myTenantsQuery = useMyTenants();
  const rolesQuery = useRoles();
  const [applicationId, setApplicationId] = useState(readInitialApplicationId);
  const [tab, setTab] = useState(0);

  const subscriptionsQuery = useSubscriptions(applicationId || undefined);
  const allocationsQuery = useAllocations(applicationId);
  const createSubscription = useCreateSubscription();
  const createAllocation = useCreateAllocation(applicationId);
  const revokeAllocation = useRevokeAllocation(applicationId);

  const [today] = useState(() => new Date());
  const [subscriptionDialog, setSubscriptionDialog] = useState(false);
  const [allocationDialog, setAllocationDialog] = useState(false);
  const [error, setError] = useState<string>();
  const [subscriptionForm, setSubscriptionForm] = useState({ tenantId: '', packageId: '', subscriptionStart: '', subscriptionEnd: '', licensedUserLimit: '1', status: 'ACTIVE', billingPeriod: 'MONTHLY', priceAgreed: '0', currency: 'USD', externalBillingReference: '' });
  const [allocationForm, setAllocationForm] = useState(() => {
    const nowLocal = toLocalDateTimeInputValue();
    return { subscriptionId: '', tenantId: '', userId: '', roleId: '', allocationStart: nowLocal, allocationEnd: nowLocal };
  });

  const openAllocationDialog = () => {
    const nowLocal = toLocalDateTimeInputValue();
    setError(undefined);
    setAllocationForm({
      subscriptionId: '',
      tenantId: '',
      userId: '',
      roleId: '',
      allocationStart: nowLocal,
      allocationEnd: nowLocal,
    });
    setAllocationDialog(true);
  };

  const packagesQuery = usePackages(applicationId);

  const tenants = useMemo(() => {
    const map = new Map<string, { id: string; name: string }>();
    for (const t of Array.isArray(tenantsQuery.data) ? tenantsQuery.data : []) {
      if (t.id) map.set(t.id.toLowerCase(), { id: t.id, name: t.name || t.id });
    }
    for (const t of Array.isArray(myTenantsQuery.data) ? myTenantsQuery.data : []) {
      if (t.id && !map.has(t.id.toLowerCase())) {
        map.set(t.id.toLowerCase(), { id: t.id, name: t.name || t.id });
      }
    }
    for (const s of Array.isArray(subscriptionsQuery.data) ? subscriptionsQuery.data : []) {
      if (s.tenantId && !map.has(s.tenantId.toLowerCase())) {
        map.set(s.tenantId.toLowerCase(), { id: s.tenantId, name: s.tenantName || s.tenantId });
      }
    }
    return [...map.values()];
  }, [myTenantsQuery.data, subscriptionsQuery.data, tenantsQuery.data]);
  const packages = useMemo(
    () => (Array.isArray(packagesQuery.data) ? packagesQuery.data : []),
    [packagesQuery.data],
  );
  const subscriptions = useMemo(
    () => (Array.isArray(subscriptionsQuery.data) ? subscriptionsQuery.data : []),
    [subscriptionsQuery.data],
  );
  const allocations = useMemo(
    () => (Array.isArray(allocationsQuery.data) ? allocationsQuery.data : []),
    [allocationsQuery.data],
  );

  const roles = useMemo(
    () => (Array.isArray(rolesQuery.data) ? rolesQuery.data : []),
    [rolesQuery.data],
  );
  const roleChoices = useMemo<RoleChoice[]>(() => {
    const activeRoles = roles.filter(
      (role) =>
        role.isActive !== false &&
        (!role.applicationId || !applicationId || role.applicationId === applicationId),
    );
    if (activeRoles.length === 0) return FALLBACK_ROLE_CHOICES;
    return activeRoles.map((role) => ({
      value: role.code || role.id,
      name: role.name || role.code,
      id: role.id,
      code: role.code,
    }));
  }, [applicationId, roles]);

  const roleNameByKey = useMemo(() => {
    const map = new Map<string, { name: string; tooltip: string }>();
    for (const role of FALLBACK_ROLE_CHOICES) {
      map.set(role.code.toLowerCase(), { name: role.name, tooltip: `Role: ${role.code}` });
    }
    for (const role of roles) {
      const label = role.name || role.code;
      const tip = role.id && role.id !== role.code ? `Role ID: ${role.id} (${role.code})` : `Role: ${role.code}`;
      if (role.id) map.set(role.id.toLowerCase(), { name: label, tooltip: tip });
      if (role.code) map.set(role.code.toLowerCase(), { name: label, tooltip: tip });
    }
    return map;
  }, [roles]);

  const resolveRoleDisplay = (roleId?: string | null): { label: string; tooltip: string } => {
    const key = (roleId || 'STANDARD_USER').trim();
    const matched = roleNameByKey.get(key.toLowerCase());
    if (matched) return { label: matched.name, tooltip: matched.tooltip };
    return { label: key, tooltip: `Role ID: ${key}` };
  };

  const tenantNameById = useMemo(
    () => new Map(tenants.map((t) => [t.id.toLowerCase(), t.name])),
    [tenants],
  );
  const packageNameById = useMemo(
    () => new Map(packages.map((p) => [p.id.toLowerCase(), p.packageName])),
    [packages],
  );
  const subscriptionById = useMemo(
    () => new Map(subscriptions.map((s) => [s.id, s])),
    [subscriptions],
  );

  const resolveTenantLabel = (tenantId: string, explicitName?: string | null) =>
    explicitName || tenantNameById.get(tenantId.toLowerCase()) || tenantId;

  const resolvePackageLabel = (packageId?: string | null, explicitName?: string | null) => {
    if (explicitName) return explicitName;
    if (packageId) return packageNameById.get(packageId.toLowerCase()) || packageId;
    return 'Default';
  };

  const submitSubscription = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await createSubscription.mutateAsync({
        applicationId,
        tenantId: subscriptionForm.tenantId,
        packageId: subscriptionForm.packageId,
        subscriptionStart: subscriptionForm.subscriptionStart ? new Date(subscriptionForm.subscriptionStart).toISOString() : new Date().toISOString(),
        subscriptionEnd: subscriptionForm.subscriptionEnd ? new Date(subscriptionForm.subscriptionEnd).toISOString() : null,
        licensedUserLimit: Number(subscriptionForm.licensedUserLimit),
        status: subscriptionForm.status,
        billingPeriod: subscriptionForm.billingPeriod,
        priceAgreed: Number(subscriptionForm.priceAgreed),
        currency: subscriptionForm.currency,
        externalBillingReference: subscriptionForm.externalBillingReference || undefined,
      });
      setSubscriptionDialog(false);
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to create subscription.'));
    }
  };

  const submitAllocation = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    if (!allocationForm.userId) {
      setError('Please select a user to allocate.');
      return;
    }
    const startDate = allocationForm.allocationStart ? new Date(allocationForm.allocationStart) : new Date();
    const endDate = allocationForm.allocationEnd ? new Date(allocationForm.allocationEnd) : null;
    if (endDate && endDate <= startDate) {
      setError('Allocation end date and time must be after allocation start date and time (or clear end date for no expiry).');
      return;
    }
    try {
      await createAllocation.mutateAsync({
        applicationId,
        subscriptionId: allocationForm.subscriptionId,
        tenantId: allocationForm.tenantId,
        userId: allocationForm.userId,
        roleId: allocationForm.roleId || undefined,
        allocationStart: startDate.toISOString(),
        allocationEnd: endDate ? endDate.toISOString() : null,
      });
      setAllocationDialog(false);
      const nowLocal = toLocalDateTimeInputValue();
      setAllocationForm({ subscriptionId: '', tenantId: '', userId: '', roleId: '', allocationStart: nowLocal, allocationEnd: nowLocal });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to allocate user.'));
    }
  };

  return (
    <Box>
      <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'stretch', sm: 'center' }, gap: 2, mb: 3 }}>
        <Box><Typography variant="h4" sx={{ fontWeight: 800 }}>Subscriptions</Typography><Typography color="text.secondary">Subscription and licensed-seat administration</Typography></Box>
        <TextField select label="Application" value={applicationId} onChange={(event) => setApplicationId(event.target.value)} size="small" sx={{ minWidth: 260 }}>
          {(applicationsQuery.data ?? []).map((application) => <MenuItem key={application.id} value={application.id}>{application.name}</MenuItem>)}
        </TextField>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      {subscriptionsQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load subscriptions.</Alert>}
      {allocationsQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load allocations.</Alert>}
      {!applicationId && <Alert severity="info" sx={{ mb: 2 }}>Select an application to view subscriptions and allocations.</Alert>}

      <Tabs value={tab} onChange={(_, value) => setTab(value)} sx={{ mb: 2 }}>
        <Tab label="Subscriptions" />
        <Tab label="Allocations" />
      </Tabs>

      {tab === 0 && (
        <Box>
          <Box sx={{ display: 'flex', justifyContent: 'flex-end', mb: 2 }}>
            <Button variant="contained" startIcon={<Add />} disabled={!applicationId} onClick={() => setSubscriptionDialog(true)}>New subscription</Button>
          </Box>
          <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
            {subscriptionsQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading subscriptions...</Typography> : subscriptions.length === 0 ? <Typography sx={{ p: 4 }} color="text.secondary">No subscriptions found</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>Tenant</th><th style={headerStyle}>Package</th><th style={headerStyle}>Seats</th><th style={headerStyle}>Status</th><th style={headerStyle}>Expiration</th></tr></thead>
                <tbody>{subscriptions.map((subscription) => {
                  const occupied = subscription.activeAllocationCount ?? subscription._count?.allocations ?? 0;
                  const remaining = subscription.licensedUserLimit - occupied;
                  const expiration = subscription.subscriptionEnd ? new Date(subscription.subscriptionEnd) : null;
                  const nearingExpiration = expiration ? (expiration.getTime() - today.getTime()) / Math.max(1, expiration.getTime() - new Date(subscription.subscriptionStart).getTime()) <= 0.20 : false;
                  const tenantLabel = resolveTenantLabel(subscription.tenantId, subscription.tenantName);
                  const packageLabel = resolvePackageLabel(
                    subscription.packageId,
                    subscription.packageName || subscription.package?.packageName,
                  );

                  return (
                    <tr key={subscription.id}>
                      <td style={cellStyle}>
                        <Tooltip title={`Tenant ID: ${subscription.tenantId}`} arrow placement="top-start">
                          <Typography component="span" variant="body2" sx={{ fontWeight: 600, cursor: 'help' }}>
                            {tenantLabel}
                          </Typography>
                        </Tooltip>
                      </td>
                      <td style={cellStyle}>
                        <Tooltip title={`Package ID: ${subscription.packageId}`} arrow placement="top-start">
                          <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                            {packageLabel}
                          </Typography>
                        </Tooltip>
                      </td>
                      <td style={cellStyle}>{subscription.licensedUserLimit} ({remaining >= 0 ? remaining : 0} remaining)</td>
                      <td style={cellStyle}><Chip size="small" label={subscription.status} /></td>
                      <td style={cellStyle}>{expiration ? <Chip size="small" color={nearingExpiration ? 'warning' : 'default'} label={expiration.toLocaleDateString()} /> : 'No end date'}</td>
                    </tr>
                  );
                })}</tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      {tab === 1 && (
        <Box>
          <Box sx={{ display: 'flex', justifyContent: 'flex-end', mb: 2 }}>
            <Button variant="contained" startIcon={<Add />} disabled={!applicationId || subscriptions.length === 0} onClick={openAllocationDialog}>Allocate user</Button>
          </Box>
          <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
            {allocationsQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading allocations...</Typography> : allocations.length === 0 ? <Typography sx={{ p: 4 }} color="text.secondary">No allocations found</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>User</th><th style={headerStyle}>Tenant</th><th style={headerStyle}>Package</th><th style={headerStyle}>Role</th><th style={headerStyle}>Approval</th><th style={headerStyle}>Status</th><th style={headerStyle}>Actions</th></tr></thead>
                <tbody>{allocations.map((allocation) => {
                  const sub = subscriptionById.get(allocation.subscriptionId);
                  const tenantLabel = resolveTenantLabel(allocation.tenantId, allocation.tenantName ?? sub?.tenantName);
                  const resolvedPackageId = allocation.packageId ?? sub?.packageId ?? null;
                  const packageLabel = resolvePackageLabel(
                    resolvedPackageId,
                    allocation.packageName ?? sub?.packageName ?? sub?.package?.packageName,
                  );
                  const userLabel = allocation.userDisplayName || allocation.userEmail || allocation.userId;

                  return (
                    <tr key={allocation.id}>
                      <td style={cellStyle}>
                        <Tooltip title={`User ID: ${allocation.userId}`} arrow placement="top-start">
                          <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                            {userLabel}
                          </Typography>
                        </Tooltip>
                      </td>
                      <td style={cellStyle}>
                        <Tooltip title={`Tenant ID: ${allocation.tenantId}`} arrow placement="top-start">
                          <Typography component="span" variant="body2" sx={{ fontWeight: 600, cursor: 'help' }}>
                            {tenantLabel}
                          </Typography>
                        </Tooltip>
                      </td>
                      <td style={cellStyle}>
                        <Tooltip
                          title={resolvedPackageId ? `Package ID: ${resolvedPackageId}` : 'Default package'}
                          arrow
                          placement="top-start"
                        >
                          <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                            {packageLabel}
                          </Typography>
                        </Tooltip>
                      </td>
                      <td style={cellStyle}>
                        {(() => {
                          const roleDisplay = resolveRoleDisplay(allocation.roleId);
                          return (
                            <Tooltip title={roleDisplay.tooltip} arrow placement="top-start">
                              <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                                {roleDisplay.label}
                              </Typography>
                            </Tooltip>
                          );
                        })()}
                      </td>
                      <td style={cellStyle}><Chip size="small" label={allocation.approvalStatus} /></td>
                      <td style={cellStyle}><Chip size="small" label={allocation.allocationStatus} /></td>
                      <td style={cellStyle}><Button size="small" color="error" startIcon={<Block />} disabled={allocation.allocationStatus === 'REVOKED'} onClick={() => revokeAllocation.mutate(allocation.id)}>Revoke</Button></td>
                    </tr>
                  );
                })}</tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      <Dialog open={subscriptionDialog} onClose={() => setSubscriptionDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitSubscription}>
          <DialogTitle>New subscription</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            {tenants.length > 0 ? (
              <Tooltip
                title={subscriptionForm.tenantId ? `Tenant ID: ${subscriptionForm.tenantId}` : ''}
                arrow
                placement="top-start"
              >
                <TextField
                  select
                  label="Tenant"
                  value={subscriptionForm.tenantId}
                  onChange={(event) => setSubscriptionForm({ ...subscriptionForm, tenantId: event.target.value })}
                  required
                >
                  {tenants.map((tenant) => (
                    <MenuItem key={tenant.id} value={tenant.id}>{tenant.name}</MenuItem>
                  ))}
                </TextField>
              </Tooltip>
            ) : (
              <TextField label="Tenant ID" value={subscriptionForm.tenantId} onChange={(event) => setSubscriptionForm({ ...subscriptionForm, tenantId: event.target.value })} required />
            )}
            <Tooltip
              title={subscriptionForm.packageId ? `Package ID: ${subscriptionForm.packageId}` : ''}
              arrow
              placement="top-start"
            >
              <TextField
                select
                label="Package"
                value={subscriptionForm.packageId}
                onChange={(event) => setSubscriptionForm({ ...subscriptionForm, packageId: event.target.value })}
                required
              >
                {packages.map((pkg) => <MenuItem key={pkg.id} value={pkg.id}>{pkg.packageName}</MenuItem>)}
              </TextField>
            </Tooltip>
            <TextField label="Subscription start" type="datetime-local" value={subscriptionForm.subscriptionStart} onChange={(event) => setSubscriptionForm({ ...subscriptionForm, subscriptionStart: event.target.value })} slotProps={{ inputLabel: { shrink: true } }} required />
            <TextField label="Subscription end" type="datetime-local" value={subscriptionForm.subscriptionEnd} onChange={(event) => setSubscriptionForm({ ...subscriptionForm, subscriptionEnd: event.target.value })} slotProps={{ inputLabel: { shrink: true } }} />
            <TextField label="Licensed user limit" type="number" value={subscriptionForm.licensedUserLimit} onChange={(event) => setSubscriptionForm({ ...subscriptionForm, licensedUserLimit: event.target.value })} helperText="0 means unlimited only if backend uses that convention" />
            <TextField select label="Billing period" value={subscriptionForm.billingPeriod} onChange={(event) => setSubscriptionForm({ ...subscriptionForm, billingPeriod: event.target.value })}><MenuItem value="MONTHLY">Monthly</MenuItem><MenuItem value="ANNUAL">Annual</MenuItem></TextField>
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setSubscriptionDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createSubscription.isPending}>Create</Button></DialogActions>
        </Box>
      </Dialog>

      <Dialog open={allocationDialog} onClose={() => setAllocationDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitAllocation}>
          <DialogTitle>Allocate user</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            {error && <Alert severity="error">{error}</Alert>}
            <TextField
              select
              label="Subscription"
              value={allocationForm.subscriptionId}
              onChange={(event) => {
                const subId = event.target.value;
                const matched = subscriptionById.get(subId);
                setAllocationForm({
                  ...allocationForm,
                  subscriptionId: subId,
                  tenantId: matched?.tenantId ?? allocationForm.tenantId,
                });
              }}
              required
            >
              {subscriptions.map((subscription) => {
                const tenantLabel = resolveTenantLabel(subscription.tenantId, subscription.tenantName);
                const packageLabel = resolvePackageLabel(
                  subscription.packageId,
                  subscription.packageName || subscription.package?.packageName,
                );
                return (
                  <MenuItem key={subscription.id} value={subscription.id}>
                    {tenantLabel} — {packageLabel}
                  </MenuItem>
                );
              })}
            </TextField>
            <Tooltip
              title={allocationForm.tenantId ? `Tenant ID: ${allocationForm.tenantId}` : 'Select a subscription to populate tenant'}
              arrow
              placement="top-start"
            >
              <TextField
                label="Tenant"
                value={
                  allocationForm.tenantId
                    ? resolveTenantLabel(
                        allocationForm.tenantId,
                        subscriptionById.get(allocationForm.subscriptionId)?.tenantName,
                      )
                    : ''
                }
                placeholder="Select a subscription first"
                slotProps={{ input: { readOnly: true } }}
                required
              />
            </Tooltip>
            <UserSelector
              mode="single"
              label="User"
              placeholder="Find user by name or email..."
              value={allocationForm.userId || null}
              onChange={(userId) => setAllocationForm({ ...allocationForm, userId: userId ?? '' })}
              allowEmptySearch
              required
            />
            <TextField
              select
              label="Role"
              value={allocationForm.roleId}
              onChange={(event) => setAllocationForm({ ...allocationForm, roleId: event.target.value })}
            >
              <MenuItem value="">Default (Standard User)</MenuItem>
              {roleChoices.map((role) => (
                <MenuItem key={role.id} value={role.value}>
                  {role.name}
                </MenuItem>
              ))}
            </TextField>
            <TextField label="Allocation start" type="datetime-local" value={allocationForm.allocationStart} onChange={(event) => setAllocationForm({ ...allocationForm, allocationStart: event.target.value })} slotProps={{ inputLabel: { shrink: true } }} required />
            <TextField label="Allocation end" type="datetime-local" value={allocationForm.allocationEnd} onChange={(event) => setAllocationForm({ ...allocationForm, allocationEnd: event.target.value })} slotProps={{ inputLabel: { shrink: true } }} />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setAllocationDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createAllocation.isPending}>Allocate</Button></DialogActions>
        </Box>
      </Dialog>
    </Box>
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

const headerStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e5e7eb', fontSize: 13 };
const cellStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e5e7eb' };
