import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Card, CardContent, Chip, Grid, LinearProgress, Paper, Stack, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';

export function UsagePage() {
  const query = useQuery({
    queryKey: ['notify-usage'],
    queryFn: () => notifyContainer.api.getUsage(),
  });

  const usage = query.data;
  const pct = usage && usage.quota.monthlyEventLimit > 0
    ? Math.min(100, Math.round((usage.quota.monthlyEventsUsed / usage.quota.monthlyEventLimit) * 100))
    : 0;

  return (
    <Box>
      <Typography variant="h4" sx={{ fontWeight: 800, mb: 0.5 }}>Usage, Quotas & Commercial Readiness</Typography>
      <Typography color="text.secondary" sx={{ mb: 3 }}>
        30-day delivery metrics, tenant event quota telemetry, and reserved interfaces for future paid-channel billing
      </Typography>

      {query.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load usage summary.</Alert>}

      <Grid container spacing={2.5} sx={{ mb: 3 }}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Card variant="outlined">
            <CardContent>
              <Typography variant="h6" sx={{ fontWeight: 700, mb: 1 }}>Monthly Event Quota</Typography>
              <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>
                {usage?.quota.monthlyEventsUsed ?? 0} / {usage?.quota.monthlyEventLimit ?? 100000} events ({pct}%)
              </Typography>
              <LinearProgress variant="determinate" value={pct} sx={{ height: 8, borderRadius: 4, mb: 1.5 }} />
              <Typography variant="caption" color="text.secondary">{usage?.quota.note}</Typography>
            </CardContent>
          </Card>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Card variant="outlined" sx={{ bgcolor: '#f8fafc' }}>
            <CardContent>
              <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center', mb: 1 }}>
                <Typography variant="h6" sx={{ fontWeight: 700 }}>Paid Channels & Credits</Typography>
                <Chip size="small" label={usage?.billing.status ?? 'DEFERRED'} />
              </Stack>
              <Typography variant="body2" sx={{ mb: 1 }}>
                Credit Balance: <strong>${usage?.billing.creditBalance.toFixed(2) ?? '0.00'}</strong> · Spending Limit: <strong>${usage?.billing.monthlySpendingLimit.toFixed(2) ?? '0.00'}</strong>
              </Typography>
              <Typography variant="caption" color="text.secondary">{usage?.billing.note}</Typography>
            </CardContent>
          </Card>
        </Grid>
      </Grid>

      <Paper variant="outlined" sx={{ p: 2.5 }}>
        <Typography variant="h6" sx={{ fontWeight: 700, mb: 1.5 }}>Deliveries by Action Type (30d)</Typography>
        <Stack direction="row" spacing={1.5} sx={{ flexWrap: 'wrap' }}>
          {Object.entries(usage?.deliveriesByAction ?? {}).map(([action, count]) => (
            <Chip key={action} label={`${action}: ${count}`} variant="outlined" />
          ))}
          {Object.keys(usage?.deliveriesByAction ?? {}).length === 0 && (
            <Typography variant="body2" color="text.secondary">No deliveries recorded in the last 30 days.</Typography>
          )}
        </Stack>
      </Paper>
    </Box>
  );
}
