import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle,
  Paper, Stack, TextField, Typography,
} from '@mui/material';
import { notifyContainer } from '../../core/di/container';
import type { IssuedApiCredential, NotifyApplication } from '../../core/types/notifyTypes';

export function ApplicationsPage() {
  const qc = useQueryClient();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [pagesCsv, setPagesCsv] = useState('dashboard,invoices');
  const [componentsCsv, setComponentsCsv] = useState('notification-badge,orders-grid');
  const [resourcesCsv, setResourcesCsv] = useState('invoice,subscription');
  const [error, setError] = useState<string | null>(null);

  const [credApp, setCredApp] = useState<NotifyApplication | null>(null);
  const [credName, setCredName] = useState('Producer Key');
  const [credScopes, setCredScopes] = useState('events:publish,events:read');
  const [issuedKey, setIssuedKey] = useState<IssuedApiCredential | null>(null);

  const appsQuery = useQuery({
    queryKey: ['notify-apps'],
    queryFn: () => notifyContainer.api.listApplications(),
  });

  const credsQuery = useQuery({
    queryKey: ['notify-creds', credApp?.id],
    queryFn: () => notifyContainer.api.listCredentials(credApp!.id),
    enabled: Boolean(credApp),
  });

  const createApp = useMutation({
    mutationFn: () => notifyContainer.api.createApplication({
      code,
      name,
      description: description || undefined,
      capabilities: {
        pages: pagesCsv.split(',').map((s) => s.trim()).filter(Boolean),
        components: componentsCsv.split(',').map((s) => s.trim()).filter(Boolean),
        resources: resourcesCsv.split(',').map((s) => s.trim()).filter(Boolean),
        supportedActions: ['INBOX', 'EMAIL', 'TOAST', 'BADGE_INVALIDATE', 'DATA_INVALIDATE', 'UPDATE_PROMPT', 'WEBHOOK'],
      },
    }),
    onSuccess: () => {
      setCode('');
      setName('');
      setDescription('');
      setError(null);
      void qc.invalidateQueries({ queryKey: ['notify-apps'] });
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed to create application.'),
  });

  const issueCred = useMutation({
    mutationFn: () => notifyContainer.api.issueCredential(credApp!.id, {
      name: credName,
      scopes: credScopes.split(',').map((s) => s.trim()).filter(Boolean),
    }),
    onSuccess: (res) => {
      setIssuedKey(res);
      void qc.invalidateQueries({ queryKey: ['notify-creds', credApp?.id] });
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed to issue credential.'),
  });

  const revokeCred = useMutation({
    mutationFn: (credId: string) => notifyContainer.api.revokeCredential(credApp!.id, credId),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['notify-creds', credApp?.id] }),
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    createApp.mutate();
  };

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Applications & Scoped Credentials</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Register producer/consumer applications, UI capabilities, and revocable scoped API keys
      </Typography>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>Register Application</Typography>
        <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Code" required value={code} onChange={(e) => setCode(e.target.value)} placeholder="BILLING-APP" />
            <TextField size="small" label="Name" required value={name} onChange={(e) => setName(e.target.value)} placeholder="Billing Portal" sx={{ flex: 1 }} />
            <TextField size="small" label="Description" value={description} onChange={(e) => setDescription(e.target.value)} sx={{ flex: 1 }} />
          </Stack>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Registered Pages (CSV)" value={pagesCsv} onChange={(e) => setPagesCsv(e.target.value)} fullWidth />
            <TextField size="small" label="Registered Components (CSV)" value={componentsCsv} onChange={(e) => setComponentsCsv(e.target.value)} fullWidth />
            <TextField size="small" label="Registered Resources (CSV)" value={resourcesCsv} onChange={(e) => setResourcesCsv(e.target.value)} fullWidth />
          </Stack>
          <Box>
            <Button type="submit" variant="contained" disabled={createApp.isPending}>Register Application</Button>
          </Box>
        </Stack>
      </Paper>

      <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
        <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
          <thead>
            <tr>
              <th style={thStyle}>Code</th>
              <th style={thStyle}>Name</th>
              <th style={thStyle}>Capabilities</th>
              <th style={thStyle}>Status</th>
              <th style={thStyle}>Actions</th>
            </tr>
          </thead>
          <tbody>
            {(appsQuery.data ?? []).map((app) => (
              <tr key={app.id}>
                <td style={tdStyle}><code>{app.code}</code></td>
                <td style={tdStyle}>
                  <Typography variant="body2" sx={{ fontWeight: 700 }}>{app.name}</Typography>
                  <Typography variant="caption" color="text.secondary">{app.description || '-'}</Typography>
                </td>
                <td style={tdStyle}>
                  <Stack direction="row" spacing={0.5} sx={{ flexWrap: 'wrap' }}>
                    {app.capabilities.pages.map((p) => <Chip key={`p-${p}`} size="small" label={`page:${p}`} variant="outlined" />)}
                    {app.capabilities.components.map((c) => <Chip key={`c-${c}`} size="small" label={`comp:${c}`} variant="outlined" />)}
                  </Stack>
                </td>
                <td style={tdStyle}><Chip size="small" label={app.status} color={app.status === 'ACTIVE' ? 'success' : 'default'} /></td>
                <td style={tdStyle}>
                  <Button size="small" variant="outlined" onClick={() => { setCredApp(app); setIssuedKey(null); }}>
                    API Keys
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </Box>
      </Paper>

      <Dialog open={Boolean(credApp)} onClose={() => setCredApp(null)} fullWidth maxWidth="md">
        <DialogTitle>Scoped API Credentials — {credApp?.name}</DialogTitle>
        <DialogContent dividers>
          <Stack spacing={2}>
            {issuedKey && (
              <Alert severity="warning">
                <strong>Copy this API key now — it will never be shown again:</strong>
                <Box component="pre" sx={{ mt: 1, p: 1, bgcolor: '#fff', borderRadius: 1, overflowX: 'auto' }}>
                  {issuedKey.plainTextApiKey}
                </Box>
              </Alert>
            )}
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
              <TextField size="small" label="Key Name" value={credName} onChange={(e) => setCredName(e.target.value)} />
              <TextField size="small" label="Scopes (CSV)" value={credScopes} onChange={(e) => setCredScopes(e.target.value)} sx={{ flex: 1 }} />
              <Button variant="contained" onClick={() => issueCred.mutate()} disabled={issueCred.isPending}>Issue Key</Button>
            </Stack>
            {(credsQuery.data ?? []).map((c) => (
              <Paper key={c.id} variant="outlined" sx={{ p: 1.5 }}>
                <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
                  <Box>
                    <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>{c.name} (<code>nnk_{c.keyPrefix}_...</code>)</Typography>
                    <Typography variant="caption" color="text.secondary">
                      Scopes: {c.scopes.join(', ')} · Status: {c.status}
                    </Typography>
                  </Box>
                  {c.status === 'ACTIVE' && (
                    <Button size="small" color="error" onClick={() => revokeCred.mutate(c.id)}>Revoke</Button>
                  )}
                </Stack>
              </Paper>
            ))}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setCredApp(null)}>Close</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}

const thStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e2e8f0', fontSize: 13 };
const tdStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e2e8f0' };
