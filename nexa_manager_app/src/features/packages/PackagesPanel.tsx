import { useMemo, useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, TextField, Typography,
} from '@mui/material';
import { Add, Publish } from '@mui/icons-material';
import { useLookup } from '../lookups/useLookups';
import { useCreatePackage, usePackages, usePublicPricing, usePublishPackages, useUpdatePackage } from './usePackages';
import { PACKAGE_TYPE_LOOKUP_CATEGORY, previewNextPackageCode } from './packageCodeUtils';
import type { PackageRecord } from './packageTypes';

const statuses = ['DRAFT', 'ACTIVE', 'INACTIVE', 'ARCHIVED'];
const publicationStatuses = ['DRAFT', 'IN_REVIEW', 'PUBLISHED', 'UNPUBLISHED', 'ARCHIVED'];

export function PackagesPanel({ applicationId, applicationCode }: { applicationId: string; applicationCode?: string }) {
  const packagesQuery = usePackages(applicationId);
  const pricingQuery = usePublicPricing(applicationId);
  const packageTypeLookup = useLookup(PACKAGE_TYPE_LOOKUP_CATEGORY);
  const createPackage = useCreatePackage(applicationId);
  const updatePackage = useUpdatePackage(applicationId);
  const publishPackages = usePublishPackages(applicationId);

  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<PackageRecord | null>(null);
  const [error, setError] = useState<string>();
  const [form, setForm] = useState({
    packageName: '', tier: 'BASIC', description: '', shortDescription: '',
    displayOrder: '1', isHighlighted: false, minimumUsers: '1', maximumUsers: '0', trialDays: '0',
    status: 'ACTIVE', publicationStatus: 'DRAFT', monthlyPrice: '0', annualPrice: '0',
    currency: 'USD', billingCycle: 'MONTHLY', pricingModel: 'FLAT_RATE',
  });

  const packages = useMemo(() => packagesQuery.data ?? [], [packagesQuery.data]);
  const packageTypeOptions = useMemo(() => {
    const activeValues = (packageTypeLookup.data?.values ?? []).filter((value) => value.isActive);
    const options = activeValues.map((value) => ({ code: value.code, label: value.displayName }));
    if (editing?.tier && !options.some((item) => item.code === editing.tier)) {
      options.push({ code: editing.tier, label: editing.tier });
    }
    return options;
  }, [packageTypeLookup.data?.values, editing]);

  const defaultTier = packageTypeOptions[0]?.code ?? 'BASIC';
  const selectedTier = packageTypeOptions.some((option) => option.code === form.tier) ? form.tier : defaultTier;

  const displayedPackageCode = useMemo(
    () => (editing
      ? editing.packageCode
      : previewNextPackageCode(applicationCode, selectedTier, packages.map((pkg) => pkg.packageCode))),
    [editing, applicationCode, selectedTier, packages],
  );

  const openCreate = () => {
    setEditing(null);
    setError(undefined);
    setForm({ packageName: '', tier: defaultTier, description: '', shortDescription: '', displayOrder: '1', isHighlighted: false, minimumUsers: '1', maximumUsers: '0', trialDays: '0', status: 'ACTIVE', publicationStatus: 'DRAFT', monthlyPrice: '0', annualPrice: '0', currency: 'USD', billingCycle: 'MONTHLY', pricingModel: 'FLAT_RATE' });
    setDialogOpen(true);
  };

  const openEdit = (pkg: PackageRecord) => {
    setEditing(pkg);
    setError(undefined);
    setForm({
      packageName: pkg.packageName,
      tier: pkg.tier,
      description: pkg.description ?? '',
      shortDescription: pkg.shortDescription ?? '',
      displayOrder: String(pkg.displayOrder ?? 1),
      isHighlighted: pkg.isHighlighted,
      minimumUsers: String(pkg.minimumUsers ?? 1),
      maximumUsers: String(pkg.maximumUsers ?? 0),
      trialDays: String(pkg.trialDays ?? 0),
      status: pkg.status,
      publicationStatus: pkg.publicationStatus,
      monthlyPrice: String(pkg.monthlyPrice ?? 0),
      annualPrice: String(pkg.annualPrice ?? 0),
      currency: pkg.currency ?? 'USD',
      billingCycle: pkg.billingCycle,
      pricingModel: pkg.pricingModel,
    });
    setDialogOpen(true);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      if (editing) {
        await updatePackage.mutateAsync({ packageId: editing.id, request: {
          packageName: form.packageName,
          tier: selectedTier,
          description: form.description || undefined,
          shortDescription: form.shortDescription || undefined,
          displayOrder: Number(form.displayOrder),
          isHighlighted: form.isHighlighted,
          minimumUsers: Number(form.minimumUsers),
          maximumUsers: Number(form.maximumUsers),
          trialDays: Number(form.trialDays),
          status: form.status,
          publicationStatus: form.publicationStatus,
          monthlyPrice: Number(form.monthlyPrice),
          annualPrice: Number(form.annualPrice),
          currency: form.currency,
          billingCycle: form.billingCycle,
          pricingModel: form.pricingModel,
        } });
      } else {
        await createPackage.mutateAsync({
          packageName: form.packageName,
          tier: selectedTier,
          description: form.description || undefined,
          shortDescription: form.shortDescription || undefined,
          displayOrder: Number(form.displayOrder),
          isHighlighted: form.isHighlighted,
          minimumUsers: Number(form.minimumUsers),
          maximumUsers: Number(form.maximumUsers),
          trialDays: Number(form.trialDays),
          status: form.status,
          publicationStatus: form.publicationStatus,
          monthlyPrice: Number(form.monthlyPrice),
          annualPrice: Number(form.annualPrice),
          currency: form.currency,
          billingCycle: form.billingCycle,
          pricingModel: form.pricingModel,
        });
      }
      setDialogOpen(false);
    } catch (reason) {
      let message = 'Unable to save package.';
      if (reason && typeof reason === 'object' && 'response' in reason) {
        const responseError = (reason as { response?: { data?: { error?: { message?: string } | string } } }).response?.data?.error;
        if (typeof responseError === 'string') message = responseError;
        else if (responseError?.message) message = responseError.message;
      }
      setError(message);
    }
  };

  return (
    <Box>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 2 }}>
        <Typography variant="h6" sx={{ fontWeight: 800 }}>Packages</Typography>
        <Box sx={{ display: 'flex', gap: 1 }}>
          <Button startIcon={<Publish />} disabled={publishPackages.isPending} onClick={() => publishPackages.mutate('Published from Nexa Apps Manager')}>Publish snapshot</Button>
          <Button variant="contained" startIcon={<Add />} onClick={openCreate}>New package</Button>
        </Box>
      </Box>

      {publishPackages.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to publish package snapshot.</Alert>}
      {packagesQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load packages.</Alert>}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(2, 1fr)', xl: 'repeat(3, 1fr)' }, gap: 2 }}>
        {packages.map((pkg) => (
          <Paper key={pkg.id} variant="outlined" sx={{ p: 2 }}>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', gap: 1 }}>
              <Box><Typography sx={{ fontWeight: 800 }}>{pkg.packageName}</Typography><Typography variant="caption" color="text.secondary">{pkg.packageCode}</Typography></Box>
              <Chip size="small" label={pkg.tier} />
            </Box>
            <Typography variant="body2" sx={{ mt: 1 }}>{pkg.description || 'No description'}</Typography>
            <Typography variant="h6" sx={{ mt: 2 }}>{pkg.currency || 'USD'} {Number(pkg.monthlyPrice ?? 0).toLocaleString()} / month</Typography>
            <Box sx={{ display: 'flex', gap: 1, mt: 2 }}><Chip size="small" label={pkg.status} /><Chip size="small" variant="outlined" label={pkg.publicationStatus} /></Box>
            <Button size="small" sx={{ mt: 2 }} onClick={() => openEdit(pkg)}>Edit package</Button>
          </Paper>
        ))}
      </Box>

      {pricingQuery.data && <Alert severity="info" sx={{ mt: 3 }}>Public pricing snapshot: {pricingQuery.data.publication ? `version ${pricingQuery.data.publication.version}` : 'not published'}</Alert>}

      <Dialog open={dialogOpen} onClose={() => setDialogOpen(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submit}>
          <DialogTitle>{editing ? 'Edit package' : 'New package'}</DialogTitle>
          <DialogContent>
            {error && <Alert severity="error" sx={{ mt: 1, mb: 2 }}>{error}</Alert>}
            <Stack spacing={2} sx={{ mt: 1 }}>
              <TextField
                select
                label="Package type"
                value={packageTypeOptions.length > 0 ? selectedTier : ''}
                onChange={(event) => setForm({ ...form, tier: event.target.value })}
                disabled={packageTypeOptions.length === 0}
                helperText={packageTypeLookup.isError ? 'Unable to load package types from lookup service.' : undefined}
                required
              >
                {packageTypeOptions.map((option) => (
                  <MenuItem key={option.code} value={option.code}>{option.label}</MenuItem>
                ))}
              </TextField>
              <TextField
                label="Package code"
                value={displayedPackageCode}
                slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                helperText={editing ? 'Package code is immutable' : 'Auto-generated by the server on save'}
              />
              <TextField label="Package name" value={form.packageName} onChange={(event) => setForm({ ...form, packageName: event.target.value })} required />
              <TextField label="Description" value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} multiline minRows={2} />
              <Box sx={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 2 }}>
                <TextField label="Monthly price" type="number" value={form.monthlyPrice} onChange={(event) => setForm({ ...form, monthlyPrice: event.target.value })} />
                <TextField label="Annual price" type="number" value={form.annualPrice} onChange={(event) => setForm({ ...form, annualPrice: event.target.value })} />
                <TextField label="Minimum users" type="number" value={form.minimumUsers} onChange={(event) => setForm({ ...form, minimumUsers: event.target.value })} />
                <TextField label="Maximum users" type="number" value={form.maximumUsers} onChange={(event) => setForm({ ...form, maximumUsers: event.target.value })} />
              </Box>
              <TextField select label="Status" value={form.status} onChange={(event) => setForm({ ...form, status: event.target.value })}>{statuses.map((status) => <MenuItem key={status} value={status}>{status}</MenuItem>)}</TextField>
              <TextField select label="Publication status" value={form.publicationStatus} onChange={(event) => setForm({ ...form, publicationStatus: event.target.value })}>{publicationStatuses.map((status) => <MenuItem key={status} value={status}>{status}</MenuItem>)}</TextField>
            </Stack>
          </DialogContent>
          <DialogActions><Button onClick={() => setDialogOpen(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createPackage.isPending || updatePackage.isPending}>Save</Button></DialogActions>
        </Box>
      </Dialog>
    </Box>
  );
}
