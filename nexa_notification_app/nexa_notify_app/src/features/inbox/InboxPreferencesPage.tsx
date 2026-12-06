import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Checkbox, Chip, FormControlLabel, Paper, Stack, Tab, Tabs, TextField, Typography,
} from '@mui/material';
import { notifyContainer } from '../../core/di/container';
import { useNexaNotify } from '../../sdk';

export function InboxPreferencesPage() {
  const qc = useQueryClient();
  const { resyncNow } = useNexaNotify();
  const [tab, setTab] = useState(0);
  const [unreadOnly, setUnreadOnly] = useState(false);

  const inboxQuery = useQuery({
    queryKey: ['notify-inbox', unreadOnly],
    queryFn: () => notifyContainer.api.listInbox({ unreadOnly }),
  });

  const prefQuery = useQuery({
    queryKey: ['notify-preferences'],
    queryFn: () => notifyContainer.api.getPreferences(),
  });

  const [inAppEnabled, setInAppEnabled] = useState(true);
  const [emailEnabled, setEmailEnabled] = useState(true);
  const [toastEnabled, setToastEnabled] = useState(true);
  const [quietHoursEnabled, setQuietHoursEnabled] = useState(false);
  const [quietHoursStart, setQuietHoursStart] = useState('22:00');
  const [quietHoursEnd, setQuietHoursEnd] = useState('07:00');
  const [timeZoneId, setTimeZoneId] = useState('UTC');
  const [mutedCsv, setMutedCsv] = useState('');
  const [savedMsg, setSavedMsg] = useState<string | null>(null);

  useEffect(() => {
    if (!prefQuery.data) return;
    setInAppEnabled(prefQuery.data.inAppEnabled);
    setEmailEnabled(prefQuery.data.emailEnabled);
    setToastEnabled(prefQuery.data.toastEnabled);
    setQuietHoursEnabled(prefQuery.data.quietHoursEnabled);
    setQuietHoursStart(prefQuery.data.quietHoursStart ?? '22:00');
    setQuietHoursEnd(prefQuery.data.quietHoursEnd ?? '07:00');
    setTimeZoneId(prefQuery.data.timeZoneId || 'UTC');
    setMutedCsv((prefQuery.data.mutedCategories ?? []).join(', '));
  }, [prefQuery.data]);

  const markRead = useMutation({
    mutationFn: (id: string) => notifyContainer.api.markInboxRead(id),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['notify-inbox'] }),
  });
  const ack = useMutation({
    mutationFn: (id: string) => notifyContainer.api.acknowledgeInbox(id),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['notify-inbox'] }),
  });
  const markAll = useMutation({
    mutationFn: () => notifyContainer.api.markAllInboxRead(),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['notify-inbox'] }),
  });
  const savePrefs = useMutation({
    mutationFn: () => notifyContainer.api.updatePreferences({
      inAppEnabled,
      emailEnabled,
      toastEnabled,
      quietHoursEnabled,
      quietHoursStart,
      quietHoursEnd,
      timeZoneId,
      mutedCategories: mutedCsv.split(',').map((s) => s.trim()).filter(Boolean),
    }),
    onSuccess: () => {
      setSavedMsg('Notification preferences and quiet hours updated.');
      void qc.invalidateQueries({ queryKey: ['notify-preferences'] });
    },
  });

  const handleSavePrefs = (e: FormEvent) => {
    e.preventDefault();
    setSavedMsg(null);
    savePrefs.mutate();
  };

  const items = inboxQuery.data?.items ?? [];

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Inbox & Preferences</Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        Durable notification history with offline recovery, read/acknowledge states, channel opt-ins, and quiet hours
      </Typography>

      <Tabs value={tab} onChange={(_, v: number) => setTab(v)} sx={{ mb: 2 }}>
        <Tab label={`Notification Inbox (${inboxQuery.data?.unreadCount ?? 0} unread)`} />
        <Tab label="Channel Preferences & Quiet Hours" />
      </Tabs>

      {tab === 0 && (
        <Box>
          <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', mb: 2 }}>
            <FormControlLabel control={<Checkbox checked={unreadOnly} onChange={(e) => setUnreadOnly(e.target.checked)} />} label="Unread only" />
            <Button size="small" variant="outlined" onClick={() => { void resyncNow(); void inboxQuery.refetch(); }}>Sync Missed</Button>
            <Button size="small" variant="outlined" onClick={() => markAll.mutate()} disabled={markAll.isPending}>Mark All Read</Button>
          </Stack>
          <Stack spacing={1.5}>
            {items.length === 0 ? (
              <Paper variant="outlined" sx={{ p: 4 }}><Typography color="text.secondary">Your notification inbox is empty.</Typography></Paper>
            ) : items.map((n) => (
              <Paper key={n.id} variant="outlined" sx={{ p: 2, bgcolor: n.isRead ? '#fff' : '#eff6ff' }}>
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ justifyContent: 'space-between' }}>
                  <Box>
                    <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                      <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>{n.title}</Typography>
                      <Chip size="small" label={n.severity} color={n.severity === 'CRITICAL' ? 'error' : n.severity === 'WARNING' ? 'warning' : 'info'} />
                      <Chip size="small" label={n.category} variant="outlined" />
                    </Stack>
                    <Typography variant="body2" sx={{ mt: 0.5 }}>{n.body}</Typography>
                    <Typography variant="caption" color="text.secondary">
                      {n.eventType} · {new Date(n.createdAt).toLocaleString()} {n.acknowledgedAt ? '· Acknowledged' : ''}
                    </Typography>
                  </Box>
                  <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                    {!n.isRead && <Button size="small" onClick={() => markRead.mutate(n.id)}>Mark Read</Button>}
                    {!n.acknowledgedAt && <Button size="small" variant="outlined" onClick={() => ack.mutate(n.id)}>Acknowledge</Button>}
                  </Stack>
                </Stack>
              </Paper>
            ))}
          </Stack>
        </Box>
      )}

      {tab === 1 && (
        <Paper variant="outlined" sx={{ p: 3, maxWidth: 640 }}>
          {savedMsg && <Alert severity="success" sx={{ mb: 2 }}>{savedMsg}</Alert>}
          <Stack component="form" onSubmit={handleSavePrefs} spacing={2}>
            <FormControlLabel control={<Checkbox checked={inAppEnabled} onChange={(e) => setInAppEnabled(e.target.checked)} />} label="In-app durable inbox notifications" />
            <FormControlLabel control={<Checkbox checked={toastEnabled} onChange={(e) => setToastEnabled(e.target.checked)} />} label="Live toast alerts" />
            <FormControlLabel control={<Checkbox checked={emailEnabled} onChange={(e) => setEmailEnabled(e.target.checked)} />} label="Email notifications" />
            <FormControlLabel control={<Checkbox checked={quietHoursEnabled} onChange={(e) => setQuietHoursEnabled(e.target.checked)} />} label="Enable quiet hours (suppresses interruptive email & toast; inbox persists silently)" />
            <Stack direction="row" spacing={2}>
              <TextField size="small" label="Quiet Start (HH:mm)" value={quietHoursStart} onChange={(e) => setQuietHoursStart(e.target.value)} disabled={!quietHoursEnabled} />
              <TextField size="small" label="Quiet End (HH:mm)" value={quietHoursEnd} onChange={(e) => setQuietHoursEnd(e.target.value)} disabled={!quietHoursEnabled} />
              <TextField size="small" label="Timezone" value={timeZoneId} onChange={(e) => setTimeZoneId(e.target.value)} sx={{ flex: 1 }} />
            </Stack>
            <TextField size="small" label="Muted Categories (CSV)" value={mutedCsv} onChange={(e) => setMutedCsv(e.target.value)} placeholder="MARKETING, DIGEST" />
            <Box>
              <Button type="submit" variant="contained" disabled={savePrefs.isPending}>Save Preferences</Button>
            </Box>
          </Stack>
        </Paper>
      )}
    </Box>
  );
}
