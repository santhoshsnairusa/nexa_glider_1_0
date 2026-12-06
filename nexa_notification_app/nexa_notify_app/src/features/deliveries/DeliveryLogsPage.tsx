import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, MenuItem, Paper, Stack, Tab, Tabs, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';

export function DeliveryLogsPage() {
  const qc = useQueryClient();
  const [tab, setTab] = useState(0);
  const [statusFilter, setStatusFilter] = useState('');
  const [actionFilter, setActionFilter] = useState('');
  const [feedback, setFeedback] = useState<string | null>(null);

  const deliveriesQuery = useQuery({
    queryKey: ['notify-deliveries', statusFilter, actionFilter],
    queryFn: () => notifyContainer.api.listDeliveries({
      status: statusFilter || undefined,
      actionType: actionFilter || undefined,
    }),
  });

  const auditQuery = useQuery({
    queryKey: ['notify-audit'],
    queryFn: () => notifyContainer.api.listAudit(),
    enabled: tab === 1,
  });

  const retryJob = useMutation({
    mutationFn: (id: string) => notifyContainer.api.retryDelivery(id),
    onSuccess: () => {
      setFeedback('Delivery job queued for immediate retry.');
      void qc.invalidateQueries({ queryKey: ['notify-deliveries'] });
    },
  });

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Delivery Logs & Audit Trail</Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        Inspect durable delivery jobs, bounded retries, failed deliveries, and configuration audit history
      </Typography>

      {feedback && <Alert severity="success" sx={{ mb: 2 }} onClose={() => setFeedback(null)}>{feedback}</Alert>}

      <Tabs value={tab} onChange={(_, v: number) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label="Delivery History" />
        <Tab label="Audit Logs" />
      </Tabs>

      {tab === 0 && (
        <Box>
          <Stack direction="row" spacing={2} sx={{ mb: 2 }}>
            <TextField select size="small" label="Status" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)} sx={{ minWidth: 160 }}>
              <MenuItem value="">All</MenuItem>
              {['PENDING', 'PROCESSING', 'SUCCEEDED', 'RETRYING', 'FAILED', 'SUPPRESSED'].map((s) => <MenuItem key={s} value={s}>{s}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Action" value={actionFilter} onChange={(e) => setActionFilter(e.target.value)} sx={{ minWidth: 180 }}>
              <MenuItem value="">All</MenuItem>
              {['INBOX', 'EMAIL', 'TOAST', 'BADGE_INVALIDATE', 'DATA_INVALIDATE', 'UPDATE_PROMPT', 'WEBHOOK'].map((a) => <MenuItem key={a} value={a}>{a}</MenuItem>)}
            </TextField>
          </Stack>

          <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
            <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
              <thead>
                <tr>
                  <th style={thStyle}>Action</th>
                  <th style={thStyle}>Target</th>
                  <th style={thStyle}>Status</th>
                  <th style={thStyle}>Attempts</th>
                  <th style={thStyle}>HTTP / Error</th>
                  <th style={thStyle}>Created</th>
                  <th style={thStyle}>Retry</th>
                </tr>
              </thead>
              <tbody>
                {(deliveriesQuery.data ?? []).map((job) => (
                  <tr key={job.id}>
                    <td style={tdStyle}><Chip size="small" label={job.actionType} variant="outlined" /></td>
                    <td style={tdStyle}><code>{job.targetType}:{job.targetValue}</code></td>
                    <td style={tdStyle}>
                      <Chip size="small" label={job.status} color={job.status === 'SUCCEEDED' ? 'success' : job.status === 'FAILED' ? 'error' : job.status === 'RETRYING' ? 'warning' : 'default'} />
                    </td>
                    <td style={tdStyle}>{job.attemptCount} / {job.maxAttempts}</td>
                    <td style={tdStyle}>
                      {job.lastStatusCode ? `HTTP ${job.lastStatusCode} ` : ''}
                      {job.lastError || '-'}
                    </td>
                    <td style={tdStyle}>{new Date(job.createdAt).toLocaleString()}</td>
                    <td style={tdStyle}>
                      {(job.status === 'FAILED' || job.status === 'RETRYING') && (
                        <Button size="small" variant="outlined" onClick={() => retryJob.mutate(job.id)}>Retry</Button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </Box>
          </Paper>
        </Box>
      )}

      {tab === 1 && (
        <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
          <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
            <thead>
              <tr>
                <th style={thStyle}>Timestamp</th>
                <th style={thStyle}>Action</th>
                <th style={thStyle}>Entity</th>
                <th style={thStyle}>Actor</th>
                <th style={thStyle}>Details</th>
              </tr>
            </thead>
            <tbody>
              {(auditQuery.data ?? []).map((entry) => (
                <tr key={entry.id}>
                  <td style={tdStyle}>{new Date(entry.createdAt).toLocaleString()}</td>
                  <td style={tdStyle}><Chip size="small" label={entry.action} /></td>
                  <td style={tdStyle}>{entry.entityType} ({entry.entityId.slice(0, 8)})</td>
                  <td style={tdStyle}>{entry.actorId}</td>
                  <td style={tdStyle}><code>{JSON.stringify(entry.details)}</code></td>
                </tr>
              ))}
            </tbody>
          </Box>
        </Paper>
      )}
    </Box>
  );
}

const thStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e2e8f0', fontSize: 13 };
const tdStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e2e8f0' };
