import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Card, CardContent, Chip, Grid, Paper, Stack, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';
import { useNexaNotify } from '../../sdk';

export function OverviewPage() {
  const { status, unreadCount, liveMessages } = useNexaNotify();
  const usageQuery = useQuery({
    queryKey: ['notify-usage'],
    queryFn: () => notifyContainer.api.getUsage(),
  });

  const usage = usageQuery.data;

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>NexaNotify Overview</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        Multi-tenant event catalog, declarative rule engine, durable inbox, SignalR push, SMTP email, and signed webhook delivery
      </Typography>

      {usageQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load platform overview metrics.</Alert>}

      <Grid container spacing={2} sx={{ mb: 3 }}>
        {[
          { label: 'Registered Apps', value: usage?.registeredApplications ?? 0 },
          { label: 'Event Schemas', value: usage?.eventDefinitions ?? 0 },
          { label: 'Active Rules', value: usage?.activeRules ?? 0 },
          { label: 'Events (30d)', value: usage?.publishedEventsLast30Days ?? 0 },
          { label: 'Succeeded Deliveries', value: usage?.deliveriesSucceeded ?? 0 },
          { label: 'Failed / Pending', value: `${usage?.deliveriesFailed ?? 0} / ${usage?.deliveriesPending ?? 0}` },
        ].map((card) => (
          <Grid key={card.label} size={{ xs: 12, sm: 6, md: 4, lg: 2 }}>
            <Card variant="outlined">
              <CardContent>
                <Typography variant="caption" color="text.secondary">{card.label}</Typography>
                <Typography variant="h5" sx={{ fontWeight: 800, mt: 0.5 }}>{card.value}</Typography>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>

      <Paper variant="outlined" sx={{ p: 2.5 }}>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', mb: 1.5 }}>
          <Typography variant="h6" sx={{ fontWeight: 700 }}>Live Session Stream</Typography>
          <Chip size="small" label={`SignalR: ${status}`} color={status === 'connected' ? 'success' : 'default'} />
          <Chip size="small" label={`Unread Inbox: ${unreadCount}`} variant="outlined" />
        </Stack>
        {liveMessages.length === 0 ? (
          <Typography variant="body2" color="text.secondary">
            No live events received during this session yet. Publish a sample event from the Events page to test end-to-end delivery.
          </Typography>
        ) : (
          <Stack spacing={1}>
            {liveMessages.slice(0, 8).map((msg) => (
              <Paper key={msg.deliveryJobId} variant="outlined" sx={{ p: 1.5, bgcolor: '#f8fafc' }}>
                <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                  <Chip size="small" label={msg.actionType} color="primary" />
                  <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>{msg.title}</Typography>
                  <Typography variant="caption" color="text.secondary">({msg.eventType})</Typography>
                </Stack>
                <Typography variant="body2" sx={{ mt: 0.5 }}>{msg.body}</Typography>
              </Paper>
            ))}
          </Stack>
        )}
      </Paper>
    </Box>
  );
}
