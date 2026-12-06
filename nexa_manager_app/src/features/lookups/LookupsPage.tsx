import { useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle,
  FormControlLabel, IconButton, Paper, Snackbar, Stack, Switch, Tab, Table, TableBody,
  TableCell, TableHead, TableRow, Tabs, TextField, Tooltip, Typography,
} from '@mui/material';
import { Add, Edit } from '@mui/icons-material';
import { isAxiosError } from 'axios';
import { useManagedLookup, useSaveLookup } from './useLookups';
import type { LookupValue } from './lookupService';

const categories = [
  { code: 'APPLICATION_CATEGORY', label: 'Application categories' },
  { code: 'APPLICATION_TYPE', label: 'Application types' },
  { code: 'INITIATIVE_TYPE', label: 'Initiative types' },
  { code: 'APPLICATION_STATUS', label: 'Application statuses' },
] as const;

export function LookupsPage() {
  const [categoryCode, setCategoryCode] = useState<string>(categories[0].code);
  const [editing, setEditing] = useState<LookupValue | null>(null);
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [sortOrder, setSortOrder] = useState('0');
  const [isActive, setIsActive] = useState(true);
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');
  const lookup = useManagedLookup(categoryCode);
  const save = useSaveLookup(categoryCode);

  const openForm = (value: LookupValue | null) => {
    setEditing(value);
    setCode(value?.code ?? '');
    setName(value?.displayName ?? '');
    setSortOrder(String(value?.sortOrder ?? 0));
    setIsActive(value?.isActive ?? true);
    setError('');
    setOpen(true);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    const order = Number(sortOrder);
    if (!name.trim() || !Number.isSafeInteger(order) || order < 0 || (!editing && !/^[A-Z][A-Z0-9_]{0,63}$/.test(code.trim()))) {
      setError('Enter a valid code, name, and non-negative display order.');
      return;
    }
    setError('');
    try {
      await save.mutateAsync({ id: editing?.id, code: code.trim(), value: { displayName: name.trim(), sortOrder: order, isActive } });
      setOpen(false);
      setSuccess(`${name.trim()} saved.`);
    } catch (reason) {
      const message = isAxiosError(reason) ? reason.response?.data?.error?.message : undefined;
      setError(typeof message === 'string' ? message : 'Unable to save lookup value.');
    }
  };

  return (
    <Box>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 2, flexWrap: 'wrap', mb: 2 }}>
        <Typography variant="h4" sx={{ fontWeight: 800 }}>Application lookups</Typography>
        <Button variant="contained" startIcon={<Add />} onClick={() => openForm(null)} disabled={lookup.isLoading || lookup.isError}>Add value</Button>
      </Box>
      <Tabs value={categoryCode} onChange={(_, value: string) => setCategoryCode(value)} variant="scrollable" scrollButtons="auto" aria-label="Lookup categories">
        {categories.map((category) => <Tab key={category.code} value={category.code} label={category.label} />)}
      </Tabs>
      {lookup.isError && <Alert severity="error" sx={{ my: 2 }} action={<Button color="inherit" size="small" onClick={() => void lookup.refetch()}>Retry</Button>}>Unable to load lookup values. Check your permissions and connection.</Alert>}
      <Paper variant="outlined" sx={{ mt: 2, overflowX: 'auto' }}>
        {lookup.isLoading ? <Box sx={{ display: 'grid', placeItems: 'center', py: 6 }}><CircularProgress /></Box> : (
          <Table size="small">
            <TableHead><TableRow><TableCell>Name</TableCell><TableCell>Code</TableCell><TableCell>Order</TableCell><TableCell>Status</TableCell><TableCell align="right">Actions</TableCell></TableRow></TableHead>
            <TableBody>
              {(lookup.data?.values ?? []).map((value) => (
                <TableRow key={value.id}>
                  <TableCell>{value.displayName}</TableCell><TableCell>{value.code}</TableCell><TableCell>{value.sortOrder}</TableCell>
                  <TableCell><Chip size="small" label={value.isActive ? 'Active' : 'Inactive'} color={value.isActive ? 'success' : 'default'} /></TableCell>
                  <TableCell align="right"><Tooltip title="Edit value"><IconButton aria-label={`Edit ${value.displayName}`} onClick={() => openForm(value)}><Edit /></IconButton></Tooltip></TableCell>
                </TableRow>
              ))}
              {!lookup.isError && !lookup.data?.values.length && <TableRow><TableCell colSpan={5}>No values found.</TableCell></TableRow>}
            </TableBody>
          </Table>
        )}
      </Paper>
      <Dialog open={open} onClose={() => !save.isPending && setOpen(false)} fullWidth maxWidth="xs">
        <Box component="form" onSubmit={submit}>
          <DialogTitle>{editing ? 'Edit value' : 'Add value'}</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            {error && <Alert severity="error">{error}</Alert>}
            <TextField label="Code" value={code} onChange={(event) => setCode(event.target.value.toUpperCase())} disabled={Boolean(editing)} required slotProps={{ htmlInput: { maxLength: 64 } }} />
            <TextField label="Name" value={name} onChange={(event) => setName(event.target.value)} required slotProps={{ htmlInput: { maxLength: 200 } }} />
            <TextField label="Display order" type="number" value={sortOrder} onChange={(event) => setSortOrder(event.target.value)} required slotProps={{ htmlInput: { min: 0, step: 1 } }} />
            <FormControlLabel control={<Switch checked={isActive} disabled={Boolean(editing?.isSystem && editing.isActive)} onChange={(event) => setIsActive(event.target.checked)} />} label="Active" />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setOpen(false)} disabled={save.isPending}>Cancel</Button><Button type="submit" variant="contained" disabled={save.isPending}>{save.isPending ? 'Saving...' : 'Save'}</Button></DialogActions>
        </Box>
      </Dialog>
      <Snackbar open={Boolean(success)} autoHideDuration={6000} onClose={() => setSuccess('')} message={success} />
    </Box>
  );
}