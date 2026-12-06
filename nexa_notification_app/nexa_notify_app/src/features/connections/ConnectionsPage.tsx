import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Chip, Grid, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';

export function ConnectionsPage() {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [channelType, setChannelType] = useState<'WEBHOOK' | 'SMTP_EMAIL'>('WEBHOOK');
  const [endpointUrl, setEndpointUrl] = useState('');
  const [secret, setSecret] = useState('');
  const [smtpHost, setSmtpHost] = useState('');
  const [smtpPort, setSmtpPort] = useState('587');
  const [smtpFrom, setSmtpFrom] = useState('');
  const [feedback, setFeedback] = useState<{ severity: 'success' | 'error'; text: string } | null>(null);

  const query = useQuery({
    queryKey: ['notify-connections'],
    queryFn: () => notifyContainer.api.listConnections(),
  });

  const createConn = useMutation({
    mutationFn: () => notifyContainer.api.createConnection({
      name,
      channelType,
      endpointUrl: channelType === 'WEBHOOK' ? endpointUrl : undefined,
      secret: secret || undefined,
      config: channelType === 'SMTP_EMAIL'
        ? { host: smtpHost, port: Number(smtpPort) || 587, from: smtpFrom, enableSsl: true }
        : {},
      isApproved: true,
    }),
    onSuccess: () => {
      setName('');
      setEndpointUrl('');
      setSecret('');
      setFeedback({ severity: 'success', text: 'Connection saved with server-side encrypted secret.' });
      void qc.invalidateQueries({ queryKey: ['notify-connections'] });
    },
    onError: (e) => setFeedback({ severity: 'error', text: e instanceof Error ? e.message : 'Failed to create connection.' }),
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    createConn.mutate();
  };

  const connections = query.data?.connections ?? [];
  const comingSoon = (query.data?.catalog ?? []).filter((c) => c.availability === 'COMING_SOON');

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Connections & Integrations</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Configure approved signed webhooks and SMTP email connectors. Secrets are encrypted server-side and never returned in responses.
      </Typography>

      {feedback && <Alert severity={feedback.severity} sx={{ mb: 2 }}>{feedback.text}</Alert>}

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>Add Available Connection</Typography>
        <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Name" required value={name} onChange={(e) => setName(e.target.value)} sx={{ flex: 1 }} />
            <TextField select size="small" label="Channel" value={channelType} onChange={(e) => setChannelType(e.target.value as 'WEBHOOK' | 'SMTP_EMAIL')} sx={{ minWidth: 180 }}>
              <MenuItem value="WEBHOOK">Signed Webhook</MenuItem>
              <MenuItem value="SMTP_EMAIL">SMTP Email</MenuItem>
            </TextField>
          </Stack>

          {channelType === 'WEBHOOK' ? (
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
              <TextField size="small" label="HTTPS Endpoint URL" required value={endpointUrl} onChange={(e) => setEndpointUrl(e.target.value)} placeholder="https://hooks.partner.example.com/notify" sx={{ flex: 2 }} />
              <TextField size="small" type="password" label="HMAC Signing Secret (min 16 chars)" required value={secret} onChange={(e) => setSecret(e.target.value)} sx={{ flex: 1 }} />
            </Stack>
          ) : (
            <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
              <TextField size="small" label="SMTP Host" required value={smtpHost} onChange={(e) => setSmtpHost(e.target.value)} />
              <TextField size="small" label="Port" value={smtpPort} onChange={(e) => setSmtpPort(e.target.value)} sx={{ width: 100 }} />
              <TextField size="small" label="From Address" required value={smtpFrom} onChange={(e) => setSmtpFrom(e.target.value)} sx={{ flex: 1 }} />
              <TextField size="small" type="password" label="SMTP Password" value={secret} onChange={(e) => setSecret(e.target.value)} sx={{ flex: 1 }} />
            </Stack>
          )}

          <Box>
            <Button type="submit" variant="contained" disabled={createConn.isPending}>Create Connection</Button>
          </Box>
        </Stack>
      </Paper>

      <Typography variant="h6" sx={{ fontWeight: 700, mb: 1.5 }}>Active Tenant Connections</Typography>
      <Paper variant="outlined" sx={{ p: 2, mb: 3 }}>
        {connections.length === 0 ? (
          <Typography color="text.secondary">No connections configured yet.</Typography>
        ) : (
          <Stack spacing={1.5}>
            {connections.map((c) => (
              <Paper key={c.id} variant="outlined" sx={{ p: 1.5 }}>
                <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
                  <Box>
                    <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>{c.name}</Typography>
                    <Typography variant="caption" color="text.secondary">
                      {c.channelType} · {c.endpointUrl || 'SMTP Config'} · Secret: {c.hasSecret ? 'Configured (encrypted)' : 'None'}
                    </Typography>
                  </Box>
                  <Stack direction="row" spacing={1}>
                    <Chip size="small" label={c.isApproved ? 'Approved' : 'Unapproved'} color={c.isApproved ? 'success' : 'warning'} />
                    <Chip size="small" label={c.status} />
                  </Stack>
                </Stack>
              </Paper>
            ))}
          </Stack>
        )}
      </Paper>

      <Typography variant="h6" sx={{ fontWeight: 700, mb: 1.5 }}>Future Integrations (Coming Soon)</Typography>
      <Grid container spacing={2}>
        {comingSoon.map((item) => (
          <Grid key={item.channelType} size={{ xs: 12, sm: 6, md: 4 }}>
            <Card variant="outlined" sx={{ height: '100%', bgcolor: '#f8fafc' }}>
              <CardContent>
                <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center', mb: 1 }}>
                  <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>{item.displayName}</Typography>
                  <Chip size="small" label="Coming Soon" color="default" />
                </Stack>
                <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>{item.description}</Typography>
                {item.isPaidChannel && <Chip size="small" label="Paid Channel · Billing Deferred" variant="outlined" />}
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>
    </Box>
  );
}
