import { useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, TextField, Typography,
} from '@mui/material';
import { Add } from '@mui/icons-material';
import { useApplications } from '../applications/hooks/useApplications';
import {
  useAllocateApplication,
  useApplicationAllocations,
  useCreateTenant,
  useTenantMemberships,
  useTenants,
} from './useTenants';

export function TenantsPage() {
  const tenantsQuery = useTenants();
  const applicationsQuery = useApplications();
  const createTenant = useCreateTenant();

  const [selectedTenantId, setSelectedTenantId] = useState('');
  const [selectedUserId, setSelectedUserId] = useState('');
  const membershipsQuery = useTenantMemberships(selectedUserId);
  const allocationsQuery = useApplicationAllocations(selectedUserId);
  const allocateApplication = useAllocateApplication(selectedUserId);

  const [tenantDialog, setTenantDialog] = useState(false);
  const [allocationDialog, setAllocationDialog] = useState(false);
  const [tenantForm, setTenantForm] = useState({ name: '', code: '', status: 'ACTIVE' });
  const [allocationForm, setAllocationForm] = useState({ applicationId: '', roleIds: '' });
  const [error, setError] = useState<string>();

  const submitTenant = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await createTenant.mutateAsync({
        name: tenantForm.name,
        code: tenantForm.code || undefined,
        status: tenantForm.status,
      });
      setTenantDialog(false);
      setTenantForm({ name: '', code: '', status: 'ACTIVE' });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to create tenant.'));
    }
  };

  const submitAllocation = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await allocateApplication.mutateAsync({
        applicationId: allocationForm.applicationId,
        request: {
          roleIds: allocationForm.roleIds
            .split(',')
            .map((roleId) => roleId.trim())
            .filter(Boolean),
        },
      });
      setAllocationDialog(false);
      setAllocationForm({ applicationId: '', roleIds: '' });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to allocate application.'));
    }
  };

  const tenants = tenantsQuery.data ?? [];

  return (
    <Box>
      <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'stretch', sm: 'center' }, gap: 2, mb: 3 }}>
        <Box>
          <Typography variant="h4" sx={{ fontWeight: 800 }}>Tenants</Typography>
          <Typography color="text.secondary">Tenant memberships and application allocation</Typography>
        </Box>
        <Button variant="contained" startIcon={<Add />} onClick={() => setTenantDialog(true)}>New tenant</Button>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '320px 1fr' }, gap: 2 }}>
        <Paper variant="outlined" sx={{ p: 2 }}>
          <Typography variant="h6" sx={{ fontWeight: 800, mb: 2 }}>Tenant directory</Typography>
          {tenantsQuery.isLoading ? <Typography>Loading tenants...</Typography> : tenants.length === 0 ? <Typography color="text.secondary">No tenants found</Typography> : (
            <Stack spacing={1}>
              {tenants.map((tenant) => (
                <Button key={tenant.id} onClick={() => setSelectedTenantId(tenant.id)} variant={selectedTenantId === tenant.id ? 'contained' : 'text'} sx={{ justifyContent: 'space-between' }}>
                  <span>{tenant.name}</span><Chip size="small" label={tenant.status || 'ACTIVE'} />
                </Button>
              ))}
            </Stack>
          )}
        </Paper>

        <Paper variant="outlined" sx={{ p: 2 }}>
          <Typography variant="h6" sx={{ fontWeight: 800 }}>Tenant user</Typography>
          <TextField
            label="User ID"
            value={selectedUserId}
            onChange={(event) => setSelectedUserId(event.target.value)}
            size="small"
            sx={{ mt: 2, mb: 2, width: { xs: '100%', sm: 360 } }}
            placeholder="NexaAuth user UUID"
          />

          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2 }}>
            <Paper variant="outlined" sx={{ p: 2 }}>
              <Typography sx={{ fontWeight: 800, mb: 1 }}>Memberships</Typography>
              {!selectedUserId ? <Typography color="text.secondary">Enter a user ID</Typography> : membershipsQuery.isLoading ? <Typography>Loading memberships...</Typography> : (membershipsQuery.data ?? []).length === 0 ? <Typography color="text.secondary">No memberships</Typography> : (
                <Stack spacing={1}>{(membershipsQuery.data ?? []).map((membership) => <Chip key={membership.id} label={`${membership.tenantId} · ${membership.status}`} />)}</Stack>
              )}
            </Paper>

            <Paper variant="outlined" sx={{ p: 2 }}>
              <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 1 }}>
                <Typography sx={{ fontWeight: 800 }}>Application allocations</Typography>
                <Button size="small" startIcon={<Add />} disabled={!selectedUserId} onClick={() => setAllocationDialog(true)}>Allocate</Button>
              </Box>
              {!selectedUserId ? <Typography color="text.secondary">Enter a user ID</Typography> : allocationsQuery.isLoading ? <Typography>Loading allocations...</Typography> : (allocationsQuery.data ?? []).length === 0 ? <Typography color="text.secondary">No application allocations</Typography> : (
                <Stack spacing={1}>{(allocationsQuery.data ?? []).map((allocation) => <Chip key={allocation.applicationId} label={`${allocation.applicationId} · ${allocation.status}`} />)}</Stack>
              )}
            </Paper>
          </Box>
        </Paper>
      </Box>

      <Dialog open={tenantDialog} onClose={() => setTenantDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitTenant}>
          <DialogTitle>New tenant</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Tenant name" value={tenantForm.name} onChange={(event) => setTenantForm({ ...tenantForm, name: event.target.value })} required />
            <TextField label="Tenant code" value={tenantForm.code} onChange={(event) => setTenantForm({ ...tenantForm, code: event.target.value.toUpperCase() })} />
            <TextField select label="Status" value={tenantForm.status} onChange={(event) => setTenantForm({ ...tenantForm, status: event.target.value })}><MenuItem value="ACTIVE">Active</MenuItem><MenuItem value="SUSPENDED">Suspended</MenuItem></TextField>
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setTenantDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createTenant.isPending}>Create</Button></DialogActions>
        </Box>
      </Dialog>

      <Dialog open={allocationDialog} onClose={() => setAllocationDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitAllocation}>
          <DialogTitle>Allocate application</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            <TextField select label="Application" value={allocationForm.applicationId} onChange={(event) => setAllocationForm({ ...allocationForm, applicationId: event.target.value })} required>{(applicationsQuery.data ?? []).map((application) => <MenuItem key={application.id} value={application.id}>{application.name}</MenuItem>)}</TextField>
            <TextField label="Role IDs" value={allocationForm.roleIds} onChange={(event) => setAllocationForm({ ...allocationForm, roleIds: event.target.value })} placeholder="Comma-separated role IDs" />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setAllocationDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={allocateApplication.isPending}>Allocate</Button></DialogActions>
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
