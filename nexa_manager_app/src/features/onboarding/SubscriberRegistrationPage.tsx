import { useMemo, useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, MenuItem, Paper, Stack, Tab, Tabs, TextField, Typography,
} from '@mui/material';
import { getSessionClaims } from '../../core/auth/sessionClaims';
import { useLookup } from '../lookups/useLookups';
import {
  useEligibleApplications,
  useMySubscribers,
  useMyTenants,
  useRegisterAdditionalTenant,
  useRegisterSubscriber,
} from './useOnboarding';
import {
  SUBSCRIBER_TYPE_LOOKUP_CATEGORY,
  type ApplicationSelectionInput,
} from './onboardingTypes';
import { EligibleApplicationMultiSelector } from './EligibleApplicationMultiSelector';

export function SubscriberRegistrationPage() {
  const claims = getSessionClaims();
  const subscriberTypeLookup = useLookup(SUBSCRIBER_TYPE_LOOKUP_CATEGORY);
  const eligibleAppsQuery = useEligibleApplications();
  const mySubscribersQuery = useMySubscribers();
  const myTenantsQuery = useMyTenants();
  const registerSubscriber = useRegisterSubscriber();
  const registerTenant = useRegisterAdditionalTenant();

  const [tab, setTab] = useState(0);
  const [error, setError] = useState<string>();
  const [success, setSuccess] = useState<string>();

  const subscriberTypes = useMemo(
    () => (subscriberTypeLookup.data?.values ?? []).filter((value) => value.isActive),
    [subscriberTypeLookup.data?.values],
  );
  const defaultSubscriberType = subscriberTypes[0]?.code ?? '';

  const [subscriberForm, setSubscriberForm] = useState({
    subscriberType: '',
    displayName: '',
    organizationName: '',
    contactEmail: '',
    initialTenantName: '',
    initialTenantCode: '',
  });
  const [subscriberApps, setSubscriberApps] = useState<ApplicationSelectionInput[]>([]);

  const [tenantForm, setTenantForm] = useState({
    subscriberId: '',
    name: '',
    code: '',
  });
  const [tenantApps, setTenantApps] = useState<ApplicationSelectionInput[]>([]);

  const activeSubscriberType = subscriberForm.subscriberType || defaultSubscriberType;
  const isOrganization = activeSubscriberType === 'ORGANIZATION';
  const subscribers = useMemo(() => mySubscribersQuery.data ?? [], [mySubscribersQuery.data]);
  const selectedSubscriberId = tenantForm.subscriberId || subscribers[0]?.id || '';

  const submitSubscriber = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    setSuccess(undefined);
    try {
      const result = await registerSubscriber.mutateAsync({
        subscriberType: activeSubscriberType,
        displayName: subscriberForm.displayName.trim(),
        organizationName: isOrganization ? subscriberForm.organizationName.trim() : undefined,
        contactEmail: subscriberForm.contactEmail.trim(),
        initialTenantName: subscriberForm.initialTenantName.trim() || undefined,
        initialTenantCode: subscriberForm.initialTenantCode.trim() || undefined,
        applications: subscriberApps,
      });
      setSuccess(
        `Registration submitted with PENDING status (${result.applicationRequests.length} application request(s) created).`,
      );
      setSubscriberForm({
        subscriberType: activeSubscriberType,
        displayName: '',
        organizationName: '',
        contactEmail: '',
        initialTenantName: '',
        initialTenantCode: '',
      });
      setSubscriberApps([]);
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to submit subscriber registration.'));
    }
  };

  const submitAdditionalTenant = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    setSuccess(undefined);
    try {
      const result = await registerTenant.mutateAsync({
        subscriberId: selectedSubscriberId,
        name: tenantForm.name.trim(),
        code: tenantForm.code.trim() || undefined,
        applications: tenantApps,
      });
      setSuccess(
        `Tenant "${result.tenant?.name ?? tenantForm.name}" submitted with PENDING status (${result.applicationRequests.length} application request(s)).`,
      );
      setTenantForm({ subscriberId: selectedSubscriberId, name: '', code: '' });
      setTenantApps([]);
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to submit additional tenant registration.'));
    }
  };

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Subscriber & Tenant Registration</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Register an individual or organization subscriber, create tenants, and request application access for administrator approval.
      </Typography>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      {success && <Alert severity="success" sx={{ mb: 2 }}>{success}</Alert>}

      <Tabs value={tab} onChange={(_, next: number) => setTab(next)} sx={{ mb: 2 }}>
        <Tab label="Register subscriber" />
        <Tab label="Create additional tenant" />
      </Tabs>

      {tab === 0 && (
        <Paper variant="outlined" sx={{ p: 3, maxWidth: 820 }}>
          <Box component="form" onSubmit={submitSubscriber}>
            <Stack spacing={2}>
              <TextField
                select
                label="Subscriber type"
                value={subscriberTypes.length > 0 ? activeSubscriberType : ''}
                onChange={(event) => setSubscriberForm({ ...subscriberForm, subscriberType: event.target.value })}
                disabled={subscriberTypes.length === 0}
                helperText={subscriberTypeLookup.isError ? 'Unable to load subscriber types from lookup service.' : undefined}
                required
              >
                {subscriberTypes.map((type) => (
                  <MenuItem key={type.code} value={type.code}>{type.displayName}</MenuItem>
                ))}
              </TextField>

              <TextField
                label="Subscriber display name"
                value={subscriberForm.displayName}
                onChange={(event) => setSubscriberForm({ ...subscriberForm, displayName: event.target.value })}
                required
              />

              {isOrganization && (
                <TextField
                  label="Organization name"
                  value={subscriberForm.organizationName}
                  onChange={(event) => setSubscriberForm({ ...subscriberForm, organizationName: event.target.value })}
                  required
                />
              )}

              <TextField
                label="Contact email"
                type="email"
                value={subscriberForm.contactEmail}
                onChange={(event) => setSubscriberForm({ ...subscriberForm, contactEmail: event.target.value })}
                required
              />

              <TextField
                label="Tenant owner"
                value={claims.userId ? `Authenticated user (${claims.userId})` : 'Authenticated user'}
                slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                helperText="Defaults to the authenticated user"
              />

              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '2fr 1fr' }, gap: 2 }}>
                <TextField
                  label="Tenant name"
                  value={subscriberForm.initialTenantName}
                  onChange={(event) => setSubscriberForm({ ...subscriberForm, initialTenantName: event.target.value })}
                  required
                />
                <TextField
                  label="Tenant code (optional)"
                  value={subscriberForm.initialTenantCode}
                  onChange={(event) => setSubscriberForm({ ...subscriberForm, initialTenantCode: event.target.value.toUpperCase() })}
                />
              </Box>

              <Box>
                <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>
                  Eligible applications
                </Typography>
                <EligibleApplicationMultiSelector
                  applications={eligibleAppsQuery.data ?? []}
                  selected={subscriberApps}
                  onChange={setSubscriberApps}
                  isLoading={eligibleAppsQuery.isLoading}
                />
              </Box>

              <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                <Button type="submit" variant="contained" disabled={registerSubscriber.isPending || subscriberTypes.length === 0}>
                  {registerSubscriber.isPending ? 'Submitting...' : 'Submit registration'}
                </Button>
              </Box>
            </Stack>
          </Box>
        </Paper>
      )}

      {tab === 1 && (
        <Paper variant="outlined" sx={{ p: 3, maxWidth: 820 }}>
          {subscribers.length === 0 ? (
            <Alert severity="info">Register a subscriber profile first before creating additional tenants.</Alert>
          ) : (
            <Box component="form" onSubmit={submitAdditionalTenant}>
              <Stack spacing={2}>
                <TextField
                  select
                  label="Existing subscriber"
                  value={selectedSubscriberId}
                  onChange={(event) => setTenantForm({ ...tenantForm, subscriberId: event.target.value })}
                  required
                >
                  {subscribers.map((sub) => (
                    <MenuItem key={sub.id} value={sub.id}>
                      {sub.displayName} ({sub.subscriberType} · {sub.status})
                    </MenuItem>
                  ))}
                </TextField>

                <TextField
                  label="Tenant owner"
                  value={claims.userId ? `Authenticated user (${claims.userId})` : 'Authenticated user'}
                  slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                />

                <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '2fr 1fr' }, gap: 2 }}>
                  <TextField
                    label="Tenant name"
                    value={tenantForm.name}
                    onChange={(event) => setTenantForm({ ...tenantForm, name: event.target.value })}
                    required
                  />
                  <TextField
                    label="Tenant code (optional)"
                    value={tenantForm.code}
                    onChange={(event) => setTenantForm({ ...tenantForm, code: event.target.value.toUpperCase() })}
                  />
                </Box>

                <Box>
                  <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>
                    Request applications
                  </Typography>
                  <EligibleApplicationMultiSelector
                    applications={eligibleAppsQuery.data ?? []}
                    selected={tenantApps}
                    onChange={setTenantApps}
                    isLoading={eligibleAppsQuery.isLoading}
                  />
                </Box>

                <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                  <Button type="submit" variant="contained" disabled={registerTenant.isPending || !selectedSubscriberId}>
                    {registerTenant.isPending ? 'Submitting...' : 'Create tenant'}
                  </Button>
                </Box>
              </Stack>
            </Box>
          )}
        </Paper>
      )}

      {(subscribers.length > 0 || (myTenantsQuery.data ?? []).length > 0) && (
        <Box sx={{ mt: 3, display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2 }}>
          <Paper variant="outlined" sx={{ p: 2 }}>
            <Typography variant="h6" sx={{ fontWeight: 700, mb: 1 }}>My subscribers</Typography>
            <Stack spacing={1}>
              {subscribers.map((sub) => (
                <Box key={sub.id} sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <Box>
                    <Typography sx={{ fontWeight: 600 }}>{sub.displayName}</Typography>
                    <Typography variant="caption" color="text.secondary">{sub.subscriberType} · {sub.contactEmail}</Typography>
                  </Box>
                  <Chip size="small" label={sub.status} color={sub.status === 'ACTIVE' ? 'success' : sub.status === 'REJECTED' ? 'error' : 'warning'} />
                </Box>
              ))}
            </Stack>
          </Paper>

          <Paper variant="outlined" sx={{ p: 2 }}>
            <Typography variant="h6" sx={{ fontWeight: 700, mb: 1 }}>My tenants</Typography>
            <Stack spacing={1}>
              {(myTenantsQuery.data ?? []).map((tenant) => (
                <Box key={tenant.id} sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <Box>
                    <Typography sx={{ fontWeight: 600 }}>{tenant.name}</Typography>
                    <Typography variant="caption" color="text.secondary">{tenant.code}</Typography>
                  </Box>
                  <Chip size="small" label={tenant.status} color={tenant.status === 'ACTIVE' ? 'success' : tenant.status === 'PENDING' ? 'warning' : 'default'} />
                </Box>
              ))}
            </Stack>
          </Paper>
        </Box>
      )}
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
