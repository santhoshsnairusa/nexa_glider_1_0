import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';

export function TemplatesPage() {
  const qc = useQueryClient();
  const [code, setCode] = useState('INVOICE_OVERDUE');
  const [name, setName] = useState('Invoice Overdue Alert');
  const [channelType, setChannelType] = useState('IN_APP');
  const [subjectTemplate, setSubjectTemplate] = useState('Invoice {{invoiceId}} is overdue');
  const [titleTemplate, setTitleTemplate] = useState('Invoice {{invoiceId}} Overdue');
  const [bodyTemplate, setBodyTemplate] = useState('Hello, invoice {{invoiceId}} for ${{amount}} requires attention.');
  const [sampleJson, setSampleJson] = useState('{"invoiceId":"INV-2026-001","amount":750}');
  const [preview, setPreview] = useState<{ subject?: string | null; title?: string | null; body: string } | null>(null);
  const [error, setError] = useState<string | null>(null);

  const templatesQuery = useQuery({ queryKey: ['notify-templates'], queryFn: () => notifyContainer.api.listTemplates() });

  const saveTpl = useMutation({
    mutationFn: () => notifyContainer.api.createTemplate({
      code,
      name,
      channelType,
      subjectTemplate,
      titleTemplate,
      bodyTemplate,
      variables: ['invoiceId', 'amount'],
    }),
    onSuccess: () => {
      setError(null);
      void qc.invalidateQueries({ queryKey: ['notify-templates'] });
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed to save template.'),
  });

  const runPreview = useMutation({
    mutationFn: () => notifyContainer.api.previewTemplate({
      subjectTemplate,
      titleTemplate,
      bodyTemplate,
      channelType,
      samplePayload: JSON.parse(sampleJson) as Record<string, unknown>,
    }),
    onSuccess: (res) => {
      setError(null);
      setPreview(res);
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Preview failed.'),
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    saveTpl.mutate();
  };

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Notification Templates</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Manage reusable channel templates with live variable preview and safe HTML encoding for email
      </Typography>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Code" required value={code} onChange={(e) => setCode(e.target.value)} />
            <TextField size="small" label="Name" required value={name} onChange={(e) => setName(e.target.value)} sx={{ flex: 1 }} />
            <TextField select size="small" label="Channel" value={channelType} onChange={(e) => setChannelType(e.target.value)} sx={{ width: 170 }}>
              <MenuItem value="IN_APP">In-App / Inbox</MenuItem>
              <MenuItem value="SMTP_EMAIL">SMTP Email</MenuItem>
              <MenuItem value="WEBHOOK">Webhook</MenuItem>
            </TextField>
          </Stack>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Subject Template" value={subjectTemplate} onChange={(e) => setSubjectTemplate(e.target.value)} sx={{ flex: 1 }} />
            <TextField size="small" label="Title Template" value={titleTemplate} onChange={(e) => setTitleTemplate(e.target.value)} sx={{ flex: 1 }} />
          </Stack>
          <TextField label="Body Template ({{variable}})" multiline minRows={3} value={bodyTemplate} onChange={(e) => setBodyTemplate(e.target.value)} />
          <TextField label="Sample JSON for Preview" size="small" value={sampleJson} onChange={(e) => setSampleJson(e.target.value)} />
          <Stack direction="row" spacing={1.5}>
            <Button type="submit" variant="contained" disabled={saveTpl.isPending}>Save Template</Button>
            <Button variant="outlined" onClick={() => runPreview.mutate()} disabled={runPreview.isPending}>Preview Rendered Output</Button>
          </Stack>
          {preview && (
            <Alert severity="info">
              {preview.subject && <div><strong>Subject:</strong> {preview.subject}</div>}
              {preview.title && <div><strong>Title:</strong> {preview.title}</div>}
              <div><strong>Body:</strong> {preview.body}</div>
            </Alert>
          )}
        </Stack>
      </Paper>

      <Stack spacing={1.5}>
        {(templatesQuery.data ?? []).map((t) => (
          <Paper key={t.id} variant="outlined" sx={{ p: 2 }}>
            <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
              <Box>
                <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>{t.name} (<code>{t.code}</code>)</Typography>
                <Typography variant="body2" color="text.secondary">{t.bodyTemplate}</Typography>
              </Box>
              <Chip size="small" label={t.channelType} variant="outlined" />
            </Stack>
          </Paper>
        ))}
      </Stack>
    </Box>
  );
}
