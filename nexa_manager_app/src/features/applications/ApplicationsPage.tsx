import { useMemo, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Alert, Box, Button, Checkbox, CircularProgress, Dialog, DialogActions, DialogContent,
  DialogTitle, FormControlLabel, MenuItem, Paper, Snackbar, Stack, TextField, Typography,
} from '@mui/material';
import { Add } from '@mui/icons-material';
import {
  useApplications,
  useApplicationUsers,
  useApplicationUserSearch,
  useCreateApplication,
  useUpdateApplication,
} from './hooks/useApplications';
import type { ApplicationRecord, CreateApplicationRequest, UpdateApplicationRequest } from './applicationTypes';
import {
  APPLICATION_STATUS,
  APPLICATION_STATUS_LOOKUP_CATEGORY,
  canManagePublicationStatus,
  getEditableStatusOptions,
  resolveCreateStatus,
} from './applicationStatusWorkflow';
import { ApplicationsTable } from './ApplicationsTable';
import { useLookup } from '../lookups/useLookups';
import { UserSelector } from '../users/UserSelector';
import type { UserOption } from '../users/userDirectoryService';

const publicationStatuses = ['DRAFT', 'IN_REVIEW', 'PUBLISHED', 'UNPUBLISHED', 'ARCHIVED'] as const;

interface FormState {
  name: string;
  type: string;
  category: string;
  applicationCategoryId: string;
  applicationTypeId: string;
  initiativeTypeId: string;
  description: string;
  shortDescription: string;
  url: string;
  logo: string;
  ownerId: string;
  isActive: boolean;
  status: string;
  publicationStatus: typeof publicationStatuses[number];
  isPubliclyVisible: boolean;
}

const emptyForm: FormState = {
  name: '', type: 'PROJECT', category: '', applicationCategoryId: '', applicationTypeId: '', initiativeTypeId: '', description: '', shortDescription: '',
  url: '', logo: '', ownerId: '', isActive: false, status: APPLICATION_STATUS.DRAFT, publicationStatus: 'DRAFT', isPubliclyVisible: false,
};

function isValidHttpUrl(value: string): boolean {
  try {
    const parsed = new URL(value);
    return (parsed.protocol === 'http:' || parsed.protocol === 'https:') && parsed.hostname.length > 0;
  } catch {
    return false;
  }
}

export function ApplicationsPage() {
  const navigate = useNavigate();
  const [search, setSearch] = useState('');
  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState<ApplicationRecord | null>(null);
  const [form, setForm] = useState<FormState>(emptyForm);
  const [formError, setFormError] = useState<string>();
  const [successMessage, setSuccessMessage] = useState<string>();
  const [userDraft, setUserDraft] = useState<{ applicationId: string; selected: string[] } | null>(null);

  const applicationsQuery = useApplications(search);
  const applicationUsers = useApplicationUsers(editing?.id ?? '', dialogOpen && Boolean(editing));
  const searchEligibleUsers = useApplicationUserSearch(editing?.id ?? '');
  const categoryLookup = useLookup('APPLICATION_CATEGORY');
  const applicationTypeLookup = useLookup('APPLICATION_TYPE');
  const initiativeTypeLookup = useLookup('INITIATIVE_TYPE');
  const statusLookup = useLookup(APPLICATION_STATUS_LOOKUP_CATEGORY);
  const createMutation = useCreateApplication();
  const updateMutation = useUpdateApplication(editing?.id ?? '');
  const applications = useMemo(() => applicationsQuery.data ?? [], [applicationsQuery.data]);
  const editableStatusOptions = useMemo(
    () => (editing ? getEditableStatusOptions(editing.status, statusLookup.data?.values) : []),
    [editing, statusLookup.data?.values],
  );

  const initialApplicationUsers = useMemo<UserOption[]>(() => (
    (applicationUsers.data ?? []).map((item) => ({
      id: item.nexaAuthUserId,
      email: item.email ?? '',
      displayName: item.displayName ?? null,
      firstName: item.firstName ?? null,
      lastName: item.lastName ?? null,
      userNumber: item.userNumber ?? undefined,
    }))
  ), [applicationUsers.data]);

  const initialOwnerUsers = useMemo<UserOption[]>(() => {
    if (!editing?.ownerId) return [];
    return [{
      id: editing.ownerId,
      email: editing.ownerEmail ?? '',
      displayName: editing.ownerDisplayName ?? null,
      firstName: editing.ownerFirstName ?? null,
      lastName: editing.ownerLastName ?? null,
    }];
  }, [editing]);

  const publicationEnabled = canManagePublicationStatus(form.status);

  const initialUserIds = useMemo(
    () => (applicationUsers.data ?? []).map((item) => item.nexaAuthUserId),
    [applicationUsers.data],
  );

  const selectedUserIds = editing && userDraft?.applicationId === editing.id
    ? userDraft.selected
    : initialUserIds;

  const usersReady = Boolean(editing && !applicationUsers.isLoading && !applicationUsers.isError && applicationUsers.data);

  const closeDialog = () => {
    setDialogOpen(false);
    setUserDraft(null);
  };

  const openCreate = () => {
    setEditing(null);
    setUserDraft(null);
    setForm(emptyForm);
    setFormError(undefined);
    setDialogOpen(true);
  };

  const openEdit = (application: ApplicationRecord) => {
    setEditing(application);
    setUserDraft(null);
    setForm({
      name: application.name,
      type: application.type ?? 'PROJECT',
      category: application.category ?? '',
      applicationCategoryId: application.applicationCategoryId ?? '',
      applicationTypeId: application.applicationTypeId ?? '',
      initiativeTypeId: application.initiativeTypeId ?? '',
      description: application.description ?? '',
      shortDescription: application.shortDescription ?? '',
      url: application.url ?? '',
      logo: application.logo ?? '',
      ownerId: application.ownerId,
      isActive: application.status.trim().toUpperCase() === APPLICATION_STATUS.ACTIVE,
      status: application.status.trim().toUpperCase() || APPLICATION_STATUS.DRAFT,
      publicationStatus: publicationStatuses.find((value) => value === application.publicationStatus) ?? 'DRAFT',
      isPubliclyVisible: application.isPubliclyVisible ?? false,
    });
    setFormError(undefined);
    setDialogOpen(true);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setFormError(undefined);

    const trimmedUrl = form.url.trim();
    const trimmedLogo = form.logo.trim();

    if (!form.name.trim()) {
      setFormError('Application name is required.');
      return;
    }
    if (form.description.length > 4000) {
      setFormError('Description must not exceed 4000 characters.');
      return;
    }
    if (trimmedUrl && !isValidHttpUrl(trimmedUrl)) {
      setFormError('Application URL must be a valid http:// or https:// URL (for example, https://app.example.com).');
      return;
    }
    if (trimmedLogo && (trimmedLogo.length > 2048 || !isValidHttpUrl(trimmedLogo))) {
      setFormError('Logo URL must be a valid http:// or https:// URL (max 2048 characters).');
      return;
    }

    if (editing && !form.ownerId.trim()) {
      setFormError('Application owner is required.');
      return;
    }

    try {
      if (editing) {
        const allowPublication = canManagePublicationStatus(form.status);
        const trimmedOwnerId = form.ownerId.trim();
        const updateRequest: UpdateApplicationRequest = {
          name: form.name.trim(),
          type: form.type.trim() || undefined,
          category: form.category.trim(),
          applicationCategoryId: form.applicationCategoryId,
          applicationTypeId: form.applicationTypeId,
          initiativeTypeId: form.initiativeTypeId,
          shortDescription: form.shortDescription.trim(),
          description: form.description.trim(),
          url: form.url.trim(),
          logo: form.logo.trim(),
          ownerId: trimmedOwnerId !== editing.ownerId ? trimmedOwnerId : undefined,
          status: form.status,
          publicationStatus: allowPublication ? form.publicationStatus : undefined,
          isPubliclyVisible: allowPublication ? form.isPubliclyVisible : undefined,
          userIds: usersReady ? selectedUserIds : undefined,
        };
        const updated = await updateMutation.mutateAsync(updateRequest);
        setSuccessMessage(`Application "${updated.name}" updated successfully.`);
      } else {
        const createRequest: CreateApplicationRequest = {
          name: form.name.trim(),
          type: form.type.trim() || 'PROJECT',
          category: form.category.trim() || undefined,
          applicationCategoryId: form.applicationCategoryId || undefined,
          applicationTypeId: form.applicationTypeId || undefined,
          initiativeTypeId: form.initiativeTypeId || undefined,
          description: form.description.trim() || undefined,
          shortDescription: form.shortDescription.trim() || undefined,
          url: form.url.trim() || undefined,
          logo: form.logo.trim() || undefined,
          status: resolveCreateStatus(form.isActive),
        };
        const created = await createMutation.mutateAsync(createRequest);
        setSuccessMessage(`Application "${created.name}" saved successfully (${created.code || created.id}).`);
      }
      closeDialog();
    } catch (reason) {
      const response = reason && typeof reason === 'object' && 'response' in reason
        ? (reason as { response?: { data?: { error?: { message?: string } | string } } }).response?.data
        : undefined;
      const message = typeof response?.error === 'string'
        ? response.error
        : response?.error?.message;
      setFormError(message || 'Unable to save application.');
    }
  };

  const busy = createMutation.isPending || updateMutation.isPending;

  return (
    <Box>
      <Snackbar
        open={Boolean(successMessage)}
        autoHideDuration={6000}
        onClose={() => setSuccessMessage(undefined)}
        message={successMessage ?? ''}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      />
      <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'stretch', sm: 'center' }, gap: 2, mb: 3 }}>
        <Box>
          <Typography variant="h4" sx={{ fontWeight: 800 }}>Applications</Typography>
          <Typography color="text.secondary">Register and manage Nexa applications</Typography>
        </Box>
        <Button variant="contained" startIcon={<Add />} onClick={openCreate}>New application</Button>
      </Box>

      <TextField
        label="Search applications"
        value={search}
        onChange={(event) => setSearch(event.target.value)}
        size="small"
        sx={{ mb: 2, width: { xs: '100%', sm: 320 } }}
      />

      {applicationsQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load applications.</Alert>}

      <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
        {applicationsQuery.isLoading ? (
          <Box sx={{ display: 'grid', placeItems: 'center', py: 8 }}><CircularProgress /></Box>
        ) : applications.length === 0 ? (
          <Box sx={{ py: 8, textAlign: 'center' }}><Typography color="text.secondary">No applications found</Typography></Box>
        ) : (
          <ApplicationsTable applications={applications} onEdit={openEdit} onManage={(application) => navigate(`/applications/${application.id}`)} />
        )}
      </Paper>

      <Dialog open={dialogOpen} onClose={closeDialog} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submit}>
          <DialogTitle>{editing ? 'Edit application' : 'New application'}</DialogTitle>
          <DialogContent>
            <Stack spacing={2} sx={{ mt: 1 }}>
              {formError && <Alert severity="error">{formError}</Alert>}
              {(categoryLookup.isError || applicationTypeLookup.isError || initiativeTypeLookup.isError || statusLookup.isError) && (
                <Alert severity="error">Unable to load application lookup values. Check your session and database setup.</Alert>
              )}
              <TextField label="Application name" value={form.name} onChange={(event) => setForm({ ...form, name: event.target.value })} required />
              <TextField select label="Application category" value={form.applicationCategoryId} onChange={(event) => {
                const value = event.target.value;
                const selected = categoryLookup.data?.values.find((item) => item.id === value);
                setForm({ ...form, applicationCategoryId: value, category: selected?.displayName ?? '' });
              }}>
                {(categoryLookup.data?.values ?? []).map((item) => <MenuItem key={item.id} value={item.id}>{item.displayName}</MenuItem>)}
              </TextField>
              <TextField select label="Application type" value={form.applicationTypeId} onChange={(event) => setForm({ ...form, applicationTypeId: event.target.value })}>
                {(applicationTypeLookup.data?.values ?? []).map((item) => <MenuItem key={item.id} value={item.id}>{item.displayName}</MenuItem>)}
              </TextField>
              <TextField select label="Initiative type" value={form.initiativeTypeId} onChange={(event) => {
                const value = event.target.value;
                const selected = initiativeTypeLookup.data?.values.find((item) => item.id === value);
                setForm({ ...form, initiativeTypeId: value, type: selected?.code ?? 'PROJECT' });
              }}>
                {(initiativeTypeLookup.data?.values ?? []).map((item) => <MenuItem key={item.id} value={item.id}>{item.displayName}</MenuItem>)}
              </TextField>
              <TextField label="Short description" value={form.shortDescription} onChange={(event) => setForm({ ...form, shortDescription: event.target.value })} />
              <TextField label="Description" value={form.description} onChange={(event) => setForm({ ...form, description: event.target.value })} multiline minRows={3} />
              <TextField
                label="Application URL"
                placeholder="https://app.example.com"
                value={form.url}
                error={Boolean(form.url.trim()) && !isValidHttpUrl(form.url.trim())}
                helperText={Boolean(form.url.trim()) && !isValidHttpUrl(form.url.trim()) ? 'Enter a full URL starting with http:// or https://' : undefined}
                onChange={(event) => setForm({ ...form, url: event.target.value })}
              />
              <TextField
                label="Logo URL"
                placeholder="https://cdn.example.com/logo.png"
                value={form.logo}
                error={Boolean(form.logo.trim()) && (form.logo.trim().length > 2048 || !isValidHttpUrl(form.logo.trim()))}
                helperText={Boolean(form.logo.trim()) && (form.logo.trim().length > 2048 || !isValidHttpUrl(form.logo.trim())) ? 'Enter a full URL starting with http:// or https://' : undefined}
                onChange={(event) => setForm({ ...form, logo: event.target.value })}
              />
              {editing ? (
                <UserSelector
                  key={`owner:${editing.id}`}
                  mode="single"
                  label="Owner"
                  value={form.ownerId || null}
                  onChange={(ownerId) => setForm((previous) => ({ ...previous, ownerId: ownerId ?? '' }))}
                  searchUsers={searchEligibleUsers}
                  searchScopeKey={`application:${editing.id}`}
                  initialUsers={initialOwnerUsers}
                  resolveMissingUsers={false}
                  allowEmptySearch
                />
              ) : (
                <UserSelector mode="single" label="Owner" value={form.ownerId || null} onChange={(ownerId) => setForm((previous) => ({ ...previous, ownerId: ownerId ?? '' }))} defaultCurrentUser disabled />
              )}
              {editing && (
                <>
                  {applicationUsers.isError && <Alert severity="error">Unable to load application users.</Alert>}
                  <UserSelector
                    key={editing.id}
                    mode="multiple"
                    label="Application users"
                    value={selectedUserIds}
                    onChange={(selected) => setUserDraft({ applicationId: editing.id, selected })}
                    disabled={!usersReady}
                    searchUsers={searchEligibleUsers}
                    searchScopeKey={`application:${editing.id}`}
                    initialUsers={initialApplicationUsers}
                    resolveMissingUsers={false}
                    allowEmptySearch
                  />
                </>
              )}
              {editing ? (
                <>
                  <TextField select label="Status" value={form.status} onChange={(event) => setForm({ ...form, status: event.target.value })}>
                    {editableStatusOptions.map((option) => (
                      <MenuItem key={option.code} value={option.code}>{option.label}</MenuItem>
                    ))}
                  </TextField>
                  {publicationEnabled && (
                    <>
                      <TextField select label="Publication status" value={form.publicationStatus} onChange={(event) => setForm({ ...form, publicationStatus: event.target.value as typeof form.publicationStatus })}>
                        {publicationStatuses.map((status) => <MenuItem key={status} value={status}>{status}</MenuItem>)}
                      </TextField>
                      <TextField select label="Public visibility" value={form.isPubliclyVisible ? 'PUBLIC' : 'PRIVATE'} onChange={(event) => setForm({ ...form, isPubliclyVisible: event.target.value === 'PUBLIC' })}>
                        <MenuItem value="PRIVATE">Private</MenuItem>
                        <MenuItem value="PUBLIC">Public</MenuItem>
                      </TextField>
                    </>
                  )}
                </>
              ) : (
                <Box>
                  <FormControlLabel
                    control={
                      <Checkbox
                        checked={form.isActive}
                        onChange={(event) => setForm({ ...form, isActive: event.target.checked })}
                      />
                    }
                    label="Active"
                  />
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', ml: 4, mt: -0.5 }}>
                    {form.isActive ? 'Will be saved with status Active.' : 'Saved as Draft by default. Select Active to save as Active.'}
                  </Typography>
                </Box>
              )}
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 3, pb: 3 }}>
            <Button onClick={closeDialog}>Cancel</Button>
            <Button type="submit" variant="contained" disabled={busy || (Boolean(editing) && applicationUsers.isLoading)}>
              {busy ? 'Saving...' : editing ? 'Save changes' : 'Save'}
            </Button>
          </DialogActions>
        </Box>
      </Dialog>
    </Box>
  );
}
