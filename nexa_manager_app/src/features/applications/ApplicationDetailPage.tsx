import { useMemo, useState, type FormEvent } from 'react';
import {
  Alert, Autocomplete, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, Tab, Tabs, TextField, Typography,
} from '@mui/material';
import { Add, ArrowBack, Publish, RestartAlt, Delete } from '@mui/icons-material';
import { useNavigate, useParams } from 'react-router-dom';
import { useApplications } from './hooks/useApplications';
import { useCreateRelease, usePublishRelease, useReleases, useRollbackRelease } from '../releases/useReleases';
import { buildPlannedReleaseDateIso } from '../releases/releaseDateUtils';
import { FEATURE_TYPES, generateFeatureCode, mergeFeatureSuggestions } from '../features/featureCodeUtils';
import {
  useCreateFeature,
  useCreateFeatureCategory,
  useFeatureSuggestions,
  useFeatures,
  useRetireFeature,
} from '../features/useFeatures';
import { PackagesPanel } from '../packages/PackagesPanel';

export function ApplicationDetailPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const applications = useApplications();
  const application = applications.data?.find((item) => item.id === id);
  const releasesQuery = useReleases(id);
  const featuresQuery = useFeatures(id);
  const createRelease = useCreateRelease(id);
  const publishRelease = usePublishRelease(id);
  const rollbackRelease = useRollbackRelease(id);
  const createFeature = useCreateFeature(id);
  const createCategory = useCreateFeatureCategory(id);
  const retireFeature = useRetireFeature(id);

  const [tab, setTab] = useState(0);
  const [releaseDialog, setReleaseDialog] = useState(false);
  const [featureDialog, setFeatureDialog] = useState(false);
  const [categoryDialog, setCategoryDialog] = useState(false);
  const [releaseForm, setReleaseForm] = useState({ version: '', plannedReleaseDate: '', plannedReleaseTime: '', description: '', releaseNotes: '' });
  const [featureForm, setFeatureForm] = useState({ featureName: '', description: '', category: 'CORE', categoryId: '', featureType: 'BOOLEAN', parentFeatureId: '', displayOrder: '1', status: 'ACTIVE', isPubliclyVisible: true, isAvailableForSubscription: true, isIndependentlySellable: false, isOptionalAddon: false, defaultUnit: '' });
  const [categoryForm, setCategoryForm] = useState({ categoryCode: '', categoryName: '', description: '', displayOrder: '1' });
  const [error, setError] = useState<string>();

  const generatedFeatureCode = useMemo(
    () => generateFeatureCode(featureForm.featureType, (featuresQuery.data?.features ?? []).map((feature) => feature.featureCode)),
    [featureForm.featureType, featuresQuery.data?.features],
  );
  const featureSuggestionsQuery = useFeatureSuggestions(id, featureForm.featureType, featureDialog);
  const featureSuggestions = useMemo(
    () => mergeFeatureSuggestions(featureSuggestionsQuery.data ?? [], featuresQuery.data?.features ?? [], featureForm.featureType),
    [featureSuggestionsQuery.data, featuresQuery.data?.features, featureForm.featureType],
  );

  const submitRelease = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await createRelease.mutateAsync({
        version: releaseForm.version.trim(),
        plannedReleaseDate: buildPlannedReleaseDateIso(releaseForm.plannedReleaseDate, releaseForm.plannedReleaseTime),
        description: releaseForm.description || undefined,
        releaseNotes: releaseForm.releaseNotes || undefined,
      });
      setReleaseDialog(false);
      setReleaseForm({ version: '', plannedReleaseDate: '', plannedReleaseTime: '', description: '', releaseNotes: '' });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to create release.'));
    }
  };

  const submitFeature = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await createFeature.mutateAsync({
        featureCode: generatedFeatureCode,
        featureName: featureForm.featureName.trim(),
        description: featureForm.description || undefined,
        category: featureForm.category,
        categoryId: featureForm.categoryId || undefined,
        featureType: featureForm.featureType,
        parentFeatureId: featureForm.parentFeatureId || undefined,
        displayOrder: Number(featureForm.displayOrder),
        status: featureForm.status as 'DRAFT' | 'ACTIVE' | 'INACTIVE',
        isPubliclyVisible: featureForm.isPubliclyVisible,
        isAvailableForSubscription: featureForm.isAvailableForSubscription,
        isIndependentlySellable: featureForm.isIndependentlySellable,
        isOptionalAddon: featureForm.isOptionalAddon,
        defaultUnit: featureForm.defaultUnit || undefined,
      });
      setFeatureDialog(false);
      setFeatureForm({ featureName: '', description: '', category: 'CORE', categoryId: '', featureType: 'BOOLEAN', parentFeatureId: '', displayOrder: '1', status: 'ACTIVE', isPubliclyVisible: true, isAvailableForSubscription: true, isIndependentlySellable: false, isOptionalAddon: false, defaultUnit: '' });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to create feature.'));
    }
  };

  const submitCategory = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      await createCategory.mutateAsync({
        categoryCode: categoryForm.categoryCode,
        categoryName: categoryForm.categoryName,
        description: categoryForm.description || undefined,
        displayOrder: Number(categoryForm.displayOrder),
      });
      setCategoryDialog(false);
      setCategoryForm({ categoryCode: '', categoryName: '', description: '', displayOrder: '1' });
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to create category.'));
    }
  };

  return (
    <Box>
      <Button startIcon={<ArrowBack />} onClick={() => navigate('/applications')} sx={{ mb: 2 }}>Applications</Button>
      <Box sx={{ mb: 3 }}>
        <Typography variant="h4" sx={{ fontWeight: 800 }}>{application?.name ?? 'Application'}</Typography>
        <Typography color="text.secondary">{application?.code ?? id}</Typography>
      </Box>
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      <Tabs value={tab} onChange={(_, value) => setTab(value)} sx={{ mb: 2 }}>
        <Tab label="Releases" />
        <Tab label="Features" />
        <Tab label="Packages" />
      </Tabs>

      {tab === 0 && (
        <Box>
          <Box sx={{ display: 'flex', justifyContent: 'flex-end', mb: 2 }}>
            <Button variant="contained" startIcon={<Add />} onClick={() => setReleaseDialog(true)}>New release</Button>
          </Box>
          <Paper variant="outlined">
            {releasesQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading releases...</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>Version</th><th style={headerStyle}>Status</th><th style={headerStyle}>Planned</th><th style={headerStyle}>Actions</th></tr></thead>
                <tbody>
                  {(releasesQuery.data ?? []).map((release) => (
                    <tr key={release.id}>
                      <td style={cellStyle}><strong>{release.version}</strong></td>
                      <td style={cellStyle}><Chip size="small" label={release.status} /></td>
                      <td style={cellStyle}>{release.plannedReleaseDate ? new Date(release.plannedReleaseDate).toLocaleDateString() : '-'}</td>
                      <td style={cellStyle}>
                        <Button size="small" startIcon={<Publish />} disabled={release.status === 'RELEASED'} onClick={() => publishRelease.mutate(release.id)}>Publish</Button>
                        <Button size="small" startIcon={<RestartAlt />} disabled={release.status === 'ROLLED_BACK'} onClick={() => rollbackRelease.mutate(release.id)}>Rollback</Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      {tab === 1 && (
        <Box>
          <Box sx={{ display: 'flex', justifyContent: 'flex-end', gap: 1, mb: 2 }}>
            <Button startIcon={<Add />} onClick={() => setCategoryDialog(true)}>New category</Button>
            <Button variant="contained" startIcon={<Add />} onClick={() => setFeatureDialog(true)}>New feature</Button>
          </Box>
          <Paper variant="outlined">
            {featuresQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading features...</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>Feature</th><th style={headerStyle}>Type</th><th style={headerStyle}>Category</th><th style={headerStyle}>Status</th><th style={headerStyle}>Actions</th></tr></thead>
                <tbody>
                  {(featuresQuery.data?.features ?? []).map((feature) => (
                    <tr key={feature.id}>
                      <td style={cellStyle}><strong>{feature.featureName}</strong><br/><Typography component="span" variant="caption">{feature.featureCode}</Typography></td>
                      <td style={cellStyle}>{feature.featureType}</td>
                      <td style={cellStyle}>{feature.category}</td>
                      <td style={cellStyle}><Chip size="small" label={feature.status} /></td>
                      <td style={cellStyle}><Button size="small" color="error" startIcon={<Delete />} onClick={() => retireFeature.mutate(feature.id)}>Retire</Button></td>
                    </tr>
                  ))}
                </tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      {tab === 2 && <PackagesPanel applicationId={id} applicationCode={application?.code} />}

      <Dialog open={releaseDialog} onClose={() => setReleaseDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitRelease}>
          <DialogTitle>New release</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            <TextField label="Semantic version" value={releaseForm.version} onChange={(event) => setReleaseForm({ ...releaseForm, version: event.target.value })} required helperText="Example: 1.0.0" />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField
                label="Planned release date"
                type="date"
                value={releaseForm.plannedReleaseDate}
                onChange={(event) => {
                  const nextDate = event.target.value;
                  setReleaseForm({
                    ...releaseForm,
                    plannedReleaseDate: nextDate,
                    plannedReleaseTime: nextDate ? releaseForm.plannedReleaseTime : '',
                  });
                }}
                slotProps={{ inputLabel: { shrink: true } }}
                fullWidth
              />
              <TextField
                label="Planned release time"
                type="time"
                value={releaseForm.plannedReleaseTime}
                onChange={(event) => setReleaseForm({ ...releaseForm, plannedReleaseTime: event.target.value })}
                disabled={!releaseForm.plannedReleaseDate}
                slotProps={{ inputLabel: { shrink: true }, htmlInput: { step: 1 } }}
                helperText="Optional (defaults to 00:00:00)"
                fullWidth
              />
            </Stack>
            <TextField label="Description" value={releaseForm.description} onChange={(event) => setReleaseForm({ ...releaseForm, description: event.target.value })} multiline minRows={2} />
            <TextField label="Release notes" value={releaseForm.releaseNotes} onChange={(event) => setReleaseForm({ ...releaseForm, releaseNotes: event.target.value })} multiline minRows={3} />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setReleaseDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createRelease.isPending}>Create</Button></DialogActions>
        </Box>
      </Dialog>

      <Dialog open={featureDialog} onClose={() => setFeatureDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitFeature}>
          <DialogTitle>New feature</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            <TextField
              select
              label="Feature type"
              value={featureForm.featureType}
              onChange={(event) => setFeatureForm((prev) => ({ ...prev, featureType: event.target.value }))}
            >
              {FEATURE_TYPES.map((value) => <MenuItem key={value} value={value}>{value}</MenuItem>)}
            </TextField>
            <TextField
              label="Feature code"
              value={generatedFeatureCode}
              slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
              helperText="Auto-generated from feature type"
            />
            <Autocomplete
              freeSolo
              openOnFocus
              forcePopupIcon={featureSuggestions.length > 0}
              options={featureSuggestions}
              loading={featureSuggestionsQuery.isFetching}
              value={featureForm.featureName}
              inputValue={featureForm.featureName}
              getOptionLabel={(option) => (typeof option === 'string' ? option : option.featureName)}
              isOptionEqualToValue={(option, value) => (
                typeof value === 'string' ? option.featureName === value : option.featureName === value.featureName
              )}
              onInputChange={(_, value) => setFeatureForm((prev) => ({ ...prev, featureName: value }))}
              onChange={(_, selected) => {
                if (typeof selected === 'string') {
                  setFeatureForm((prev) => ({ ...prev, featureName: selected }));
                } else if (selected) {
                  setFeatureForm((prev) => ({
                    ...prev,
                    featureName: selected.featureName,
                    description: prev.description.trim() ? prev.description : (selected.description ?? ''),
                    category: selected.category || prev.category,
                    defaultUnit: prev.defaultUnit.trim() ? prev.defaultUnit : (selected.defaultUnit ?? ''),
                  }));
                }
              }}
              renderInput={(params) => (
                <TextField
                  {...params}
                  label="Feature name"
                  required
                  helperText={
                    featureSuggestions.length > 0
                      ? `Select an existing ${featureForm.featureType} feature or type a new name`
                      : 'Type a feature name'
                  }
                />
              )}
            />
            <TextField label="Description" value={featureForm.description} onChange={(event) => setFeatureForm({ ...featureForm, description: event.target.value })} multiline minRows={2} />
            <TextField select label="Status" value={featureForm.status} onChange={(event) => setFeatureForm({ ...featureForm, status: event.target.value })}>{['DRAFT','ACTIVE','INACTIVE'].map((value) => <MenuItem key={value} value={value}>{value}</MenuItem>)}</TextField>
            <TextField label="Display order" type="number" value={featureForm.displayOrder} onChange={(event) => setFeatureForm({ ...featureForm, displayOrder: event.target.value })} />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setFeatureDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createFeature.isPending}>Create</Button></DialogActions>
        </Box>
      </Dialog>

      <Dialog open={categoryDialog} onClose={() => setCategoryDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitCategory}>
          <DialogTitle>New feature category</DialogTitle>
          <DialogContent sx={{ pt: 1 }}><Stack spacing={2}>
            <TextField label="Category code" value={categoryForm.categoryCode} onChange={(event) => setCategoryForm({ ...categoryForm, categoryCode: event.target.value.toUpperCase() })} required />
            <TextField label="Category name" value={categoryForm.categoryName} onChange={(event) => setCategoryForm({ ...categoryForm, categoryName: event.target.value })} required />
            <TextField label="Description" value={categoryForm.description} onChange={(event) => setCategoryForm({ ...categoryForm, description: event.target.value })} multiline minRows={2} />
            <TextField label="Display order" type="number" value={categoryForm.displayOrder} onChange={(event) => setCategoryForm({ ...categoryForm, displayOrder: event.target.value })} />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setCategoryDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={createCategory.isPending}>Create</Button></DialogActions>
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
