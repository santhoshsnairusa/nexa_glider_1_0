import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';
import type { EventDefinition } from '../../core/types/notifyTypes';

const DEFAULT_SCHEMA = JSON.stringify({
  type: 'object',
  required: ['invoiceId', 'amount', 'recipientUserId'],
  properties: {
    invoiceId: { type: 'string' },
    amount: { type: 'number', minimum: 1 },
    recipientUserId: { type: 'string' },
    severity: { type: 'string', enum: ['INFO', 'WARNING', 'CRITICAL'] },
  },
}, null, 2);

const DEFAULT_SAMPLE = JSON.stringify({
  invoiceId: 'INV-2026-001',
  amount: 750,
  recipientUserId: 'demo-user-1',
  severity: 'WARNING',
}, null, 2);

export function EventsPage() {
  const qc = useQueryClient();
  const [applicationId, setApplicationId] = useState('');
  const [eventType, setEventType] = useState('invoice.overdue');
  const [version, setVersion] = useState('1.0');
  const [displayName, setDisplayName] = useState('Invoice Overdue');
  const [category, setCategory] = useState('BILLING');
  const [schemaText, setSchemaText] = useState(DEFAULT_SCHEMA);
  const [sampleText, setSampleText] = useState(DEFAULT_SAMPLE);
  const [feedback, setFeedback] = useState<{ severity: 'success' | 'error'; text: string } | null>(null);

  const appsQuery = useQuery({ queryKey: ['notify-apps'], queryFn: () => notifyContainer.api.listApplications() });
  const eventsQuery = useQuery({ queryKey: ['notify-events'], queryFn: () => notifyContainer.api.listEvents() });

  const createEvent = useMutation({
    mutationFn: () => notifyContainer.api.createEvent({
      applicationId,
      eventType,
      version,
      displayName,
      category,
      payloadSchema: JSON.parse(schemaText) as Record<string, unknown>,
      samplePayload: JSON.parse(sampleText) as Record<string, unknown>,
    }),
    onSuccess: () => {
      setFeedback({ severity: 'success', text: `Defined event ${eventType} v${version}.` });
      void qc.invalidateQueries({ queryKey: ['notify-events'] });
    },
    onError: (e) => setFeedback({ severity: 'error', text: e instanceof Error ? e.message : 'Failed to define event.' }),
  });

  const publishSample = useMutation({
    mutationFn: (evt: EventDefinition) => notifyContainer.api.publishEvent({
      applicationId: evt.applicationId,
      eventType: evt.eventType,
      version: evt.version,
      idempotencyKey: `sample-${evt.id}-${Date.now()}`,
      payload: evt.samplePayload,
    }),
    onSuccess: (res) => setFeedback({ severity: 'success', text: `Published sample event (ID: ${res.eventId}, deduplicated: ${res.deduplicated}).` }),
    onError: (e) => setFeedback({ severity: 'error', text: e instanceof Error ? e.message : 'Publish failed.' }),
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    createEvent.mutate();
  };

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Versioned Event Catalog</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Register event contracts with JSON payload schemas and test publishing sample payloads
      </Typography>

      {feedback && <Alert severity={feedback.severity} sx={{ mb: 2 }}>{feedback.text}</Alert>}

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>Define Event Schema</Typography>
        <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField select size="small" label="Application" required value={applicationId} onChange={(e) => setApplicationId(e.target.value)} sx={{ minWidth: 200 }}>
              {(appsQuery.data ?? []).map((app) => <MenuItem key={app.id} value={app.id}>{app.name} ({app.code})</MenuItem>)}
            </TextField>
            <TextField size="small" label="Event Type" required value={eventType} onChange={(e) => setEventType(e.target.value)} />
            <TextField size="small" label="Version" required value={version} onChange={(e) => setVersion(e.target.value)} sx={{ width: 110 }} />
            <TextField size="small" label="Display Name" required value={displayName} onChange={(e) => setDisplayName(e.target.value)} sx={{ flex: 1 }} />
            <TextField size="small" label="Category" value={category} onChange={(e) => setCategory(e.target.value)} sx={{ width: 140 }} />
          </Stack>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField label="JSON Payload Schema" multiline minRows={6} fullWidth value={schemaText} onChange={(e) => setSchemaText(e.target.value)} />
            <TextField label="Sample Payload (Dev / Test)" multiline minRows={6} fullWidth value={sampleText} onChange={(e) => setSampleText(e.target.value)} />
          </Stack>
          <Box>
            <Button type="submit" variant="contained" disabled={createEvent.isPending}>Save Event Schema</Button>
          </Box>
        </Stack>
      </Paper>

      <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
        <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
          <thead>
            <tr>
              <th style={thStyle}>Event Type</th>
              <th style={thStyle}>Version</th>
              <th style={thStyle}>Category</th>
              <th style={thStyle}>Status</th>
              <th style={thStyle}>Sample Test</th>
            </tr>
          </thead>
          <tbody>
            {(eventsQuery.data ?? []).map((evt) => (
              <tr key={evt.id}>
                <td style={tdStyle}>
                  <Typography variant="body2" sx={{ fontWeight: 700 }}>{evt.displayName}</Typography>
                  <code>{evt.eventType}</code>
                </td>
                <td style={tdStyle}><Chip size="small" label={`v${evt.version}`} /></td>
                <td style={tdStyle}>{evt.category}</td>
                <td style={tdStyle}><Chip size="small" label={evt.status} color="success" /></td>
                <td style={tdStyle}>
                  <Button size="small" variant="outlined" onClick={() => publishSample.mutate(evt)} disabled={publishSample.isPending}>
                    Publish Sample Event
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </Box>
      </Paper>
    </Box>
  );
}

const thStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e2e8f0', fontSize: 13 };
const tdStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e2e8f0' };
