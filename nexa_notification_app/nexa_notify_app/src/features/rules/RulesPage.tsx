import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Box, Button, Chip, Divider, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';
import type { NotificationRule, RuleTestPreview } from '../../core/types/notifyTypes';

function extractSchemaFields(schema: Record<string, unknown> | undefined): string[] {
  if (!schema || typeof schema !== 'object') return [];
  const props = schema.properties as Record<string, unknown> | undefined;
  if (!props || typeof props !== 'object') return [];
  return Object.keys(props);
}

export function RulesPage() {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [applicationId, setApplicationId] = useState('');
  const [eventDefinitionId, setEventDefinitionId] = useState('');
  const [status, setStatus] = useState<'DRAFT' | 'ACTIVE' | 'PAUSED'>('DRAFT');
  const [condField, setCondField] = useState('');
  const [condOp, setCondOp] = useState('gte');
  const [condValue, setCondValue] = useState('');
  const [targetType, setTargetType] = useState('USER');
  const [targetValue, setTargetValue] = useState('{{recipientUserId}}');
  const [actionType, setActionType] = useState('INBOX');
  const [connectionId, setConnectionId] = useState('');
  const [titleTemplate, setTitleTemplate] = useState('{{invoiceId}} notification');
  const [bodyTemplate, setBodyTemplate] = useState('Event triggered for {{invoiceId}}.');
  const [feedback, setFeedback] = useState<{ severity: 'success' | 'error'; text: string } | null>(null);
  const [testPreview, setTestPreview] = useState<{ ruleName: string; result: RuleTestPreview } | null>(null);

  const appsQuery = useQuery({ queryKey: ['notify-apps'], queryFn: () => notifyContainer.api.listApplications() });
  const eventsQuery = useQuery({ queryKey: ['notify-events', applicationId], queryFn: () => notifyContainer.api.listEvents(applicationId || undefined) });
  const connQuery = useQuery({ queryKey: ['notify-connections'], queryFn: () => notifyContainer.api.listConnections() });
  const rulesQuery = useQuery({ queryKey: ['notify-rules'], queryFn: () => notifyContainer.api.listRules() });

  const selectedApp = useMemo(() => (appsQuery.data ?? []).find((a) => a.id === applicationId), [appsQuery.data, applicationId]);
  const selectedEvent = useMemo(() => (eventsQuery.data ?? []).find((e) => e.id === eventDefinitionId), [eventsQuery.data, eventDefinitionId]);
  const schemaFields = useMemo(() => extractSchemaFields(selectedEvent?.payloadSchema), [selectedEvent]);

  const capabilitySuggestions = useMemo(() => {
    if (!selectedApp) return [];
    if (targetType === 'PAGE') return selectedApp.capabilities.pages;
    if (targetType === 'COMPONENT') return selectedApp.capabilities.components;
    if (targetType === 'RESOURCE') return selectedApp.capabilities.resources;
    return [];
  }, [selectedApp, targetType]);

  const createRule = useMutation({
    mutationFn: () => {
      let parsedCondVal: unknown = condValue;
      if (condValue && !Number.isNaN(Number(condValue))) parsedCondVal = Number(condValue);
      return notifyContainer.api.createRule({
        applicationId,
        eventDefinitionId,
        name,
        description: null,
        status,
        priority: 100,
        conditions: condField ? [{ field: condField, operator: condOp, value: parsedCondVal }] : [],
        targets: [{ targetType, value: targetValue }],
        actions: [{
          actionType,
          connectionId: connectionId || null,
          titleTemplate: titleTemplate || null,
          bodyTemplate: bodyTemplate || null,
          severity: 'INFO',
        }],
      });
    },
    onSuccess: () => {
      setName('');
      setFeedback({ severity: 'success', text: 'Rule created.' });
      void qc.invalidateQueries({ queryKey: ['notify-rules'] });
    },
    onError: (e) => setFeedback({ severity: 'error', text: e instanceof Error ? e.message : 'Failed to create rule.' }),
  });

  const changeStatus = useMutation({
    mutationFn: ({ id, next }: { id: string; next: 'DRAFT' | 'ACTIVE' | 'PAUSED' }) =>
      notifyContainer.api.updateRuleStatus(id, next),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['notify-rules'] }),
  });

  const testRule = useMutation({
    mutationFn: async (rule: NotificationRule) => {
      const evt = (eventsQuery.data ?? []).find((e) => e.id === rule.eventDefinitionId);
      const sample = evt?.samplePayload ?? {};
      const result = await notifyContainer.api.testRule(rule.id, sample);
      return { ruleName: rule.name, result };
    },
    onSuccess: (res) => setTestPreview(res),
    onError: (e) => setFeedback({ severity: 'error', text: e instanceof Error ? e.message : 'Rule test failed.' }),
  });

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    createRule.mutate();
  };

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Notification Rules</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Declarative rules: Event → Conditions → Targets → Actions (schema & capability driven; zero arbitrary JavaScript)
      </Typography>

      {feedback && <Alert severity={feedback.severity} sx={{ mb: 2 }}>{feedback.text}</Alert>}

      <Paper variant="outlined" sx={{ p: 2.5, mb: 3 }}>
        <Typography variant="h6" sx={{ fontWeight: 700, mb: 2 }}>Create Rule</Typography>
        <Stack component="form" onSubmit={handleSubmit} spacing={2}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Rule Name" required value={name} onChange={(e) => setName(e.target.value)} sx={{ flex: 1 }} />
            <TextField select size="small" label="Application" required value={applicationId} onChange={(e) => { setApplicationId(e.target.value); setEventDefinitionId(''); }} sx={{ minWidth: 180 }}>
              {(appsQuery.data ?? []).map((app) => <MenuItem key={app.id} value={app.id}>{app.name}</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Event" required value={eventDefinitionId} onChange={(e) => setEventDefinitionId(e.target.value)} sx={{ minWidth: 200 }}>
              {(eventsQuery.data ?? []).map((evt) => <MenuItem key={evt.id} value={evt.id}>{evt.eventType} (v{evt.version})</MenuItem>)}
            </TextField>
            <TextField select size="small" label="Initial State" value={status} onChange={(e) => setStatus(e.target.value as 'DRAFT' | 'ACTIVE' | 'PAUSED')} sx={{ width: 130 }}>
              <MenuItem value="DRAFT">DRAFT</MenuItem>
              <MenuItem value="ACTIVE">ACTIVE</MenuItem>
              <MenuItem value="PAUSED">PAUSED</MenuItem>
            </TextField>
          </Stack>

          <Divider />
          <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>Condition (Generated from Event Schema)</Typography>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            {schemaFields.length > 0 ? (
              <TextField select size="small" label="Payload Field" value={condField} onChange={(e) => setCondField(e.target.value)} sx={{ minWidth: 200 }}>
                <MenuItem value="">(Match all events)</MenuItem>
                {schemaFields.map((f) => <MenuItem key={f} value={f}>{f}</MenuItem>)}
              </TextField>
            ) : (
              <TextField size="small" label="Payload Field (dot path)" value={condField} onChange={(e) => setCondField(e.target.value)} sx={{ minWidth: 200 }} />
            )}
            <TextField select size="small" label="Operator" value={condOp} onChange={(e) => setCondOp(e.target.value)} sx={{ width: 150 }}>
              {['eq', 'neq', 'gt', 'gte', 'lt', 'lte', 'contains', 'startsWith', 'in', 'exists'].map((op) => <MenuItem key={op} value={op}>{op}</MenuItem>)}
            </TextField>
            <TextField size="small" label="Expected Value" value={condValue} onChange={(e) => setCondValue(e.target.value)} sx={{ flex: 1 }} />
          </Stack>

          <Divider />
          <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>Target & Action (Generated from App Capabilities)</Typography>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField select size="small" label="Target Type" value={targetType} onChange={(e) => setTargetType(e.target.value)} sx={{ width: 170 }}>
              {['USER', 'ROLE', 'PAGE', 'COMPONENT', 'RESOURCE', 'INTEGRATION'].map((t) => <MenuItem key={t} value={t}>{t}</MenuItem>)}
            </TextField>
            {capabilitySuggestions.length > 0 ? (
              <TextField select size="small" label="Target Capability" value={targetValue} onChange={(e) => setTargetValue(e.target.value)} sx={{ flex: 1 }}>
                {capabilitySuggestions.map((cap) => <MenuItem key={cap} value={cap}>{cap}</MenuItem>)}
              </TextField>
            ) : (
              <TextField size="small" label="Target Value / Template" required value={targetValue} onChange={(e) => setTargetValue(e.target.value)} sx={{ flex: 1 }} />
            )}
            <TextField select size="small" label="Action Type" value={actionType} onChange={(e) => setActionType(e.target.value)} sx={{ width: 200 }}>
              {['INBOX', 'EMAIL', 'TOAST', 'BADGE_INVALIDATE', 'DATA_INVALIDATE', 'UPDATE_PROMPT', 'WEBHOOK'].map((a) => <MenuItem key={a} value={a}>{a}</MenuItem>)}
            </TextField>
            {(actionType === 'WEBHOOK' || actionType === 'EMAIL') && (
              <TextField select size="small" label="Connection" value={connectionId} onChange={(e) => setConnectionId(e.target.value)} sx={{ minWidth: 190 }}>
                <MenuItem value="">Default</MenuItem>
                {(connQuery.data?.connections ?? []).map((c) => <MenuItem key={c.id} value={c.id}>{c.name} ({c.channelType})</MenuItem>)}
              </TextField>
            )}
          </Stack>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField size="small" label="Title Template" value={titleTemplate} onChange={(e) => setTitleTemplate(e.target.value)} sx={{ flex: 1 }} />
            <TextField size="small" label="Body Template" value={bodyTemplate} onChange={(e) => setBodyTemplate(e.target.value)} sx={{ flex: 2 }} />
          </Stack>
          <Box>
            <Button type="submit" variant="contained" disabled={createRule.isPending}>Save Rule</Button>
          </Box>
        </Stack>
      </Paper>

      {testPreview && (
        <Alert severity={testPreview.result.matched ? 'success' : 'warning'} sx={{ mb: 2 }} onClose={() => setTestPreview(null)}>
          <strong>Rule Dry-Run Preview ({testPreview.ruleName}):</strong>{' '}
          {testPreview.result.matched
            ? `Matched! Planned ${testPreview.result.plannedDeliveries.length} delivery action(s).`
            : `Did not match. ${testPreview.result.schemaErrors.join(' ')}`}
          {testPreview.result.plannedDeliveries.map((d, idx) => (
            <Typography key={idx} variant="body2" sx={{ mt: 0.5 }}>
              • [{d.actionType}] → {d.targetType}:{d.targetValue} — <em>{d.renderedTitle}</em>: {d.renderedBody}
            </Typography>
          ))}
        </Alert>
      )}

      <Stack spacing={1.5}>
        {(rulesQuery.data ?? []).map((rule) => (
          <Paper key={rule.id} variant="outlined" sx={{ p: 2 }}>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' } }}>
              <Box>
                <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                  <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>{rule.name}</Typography>
                  <Chip size="small" label={rule.status} color={rule.status === 'ACTIVE' ? 'success' : rule.status === 'PAUSED' ? 'warning' : 'default'} />
                </Stack>
                <Typography variant="caption" color="text.secondary">
                  Conditions: {rule.conditions.length} · Targets: {rule.targets.map((t) => `${t.targetType}:${t.value}`).join(', ')} · Actions: {rule.actions.map((a) => a.actionType).join(', ')}
                </Typography>
              </Box>
              <Stack direction="row" spacing={1}>
                <Button size="small" variant="outlined" onClick={() => testRule.mutate(rule)}>Test with Sample</Button>
                {rule.status !== 'ACTIVE' && (
                  <Button size="small" color="success" variant="contained" onClick={() => changeStatus.mutate({ id: rule.id, next: 'ACTIVE' })}>Activate</Button>
                )}
                {rule.status === 'ACTIVE' && (
                  <Button size="small" color="warning" variant="outlined" onClick={() => changeStatus.mutate({ id: rule.id, next: 'PAUSED' })}>Pause</Button>
                )}
              </Stack>
            </Stack>
          </Paper>
        ))}
      </Stack>
    </Box>
  );
}
