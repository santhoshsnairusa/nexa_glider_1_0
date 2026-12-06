import { Card, CardContent, Chip, Grid, Typography } from '@mui/material';

export interface DashboardMetric {
  label: string;
  value: string;
  detail: string;
  color?: 'primary' | 'secondary' | 'success' | 'warning' | 'error';
}

export function DashboardMetrics({ metrics }: { metrics: DashboardMetric[] }) {
  return (
    <Grid container spacing={2}>
      {metrics.map((metric) => (
        <Grid size={{ xs: 12, sm: 6, lg: 3 }} key={metric.label}>
          <Card variant="outlined">
            <CardContent>
              <Typography variant="body2" color="text.secondary">{metric.label}</Typography>
              <Typography variant="h5" sx={{ mt: 1, fontWeight: 800 }}>{metric.value}</Typography>
              <Chip size="small" color={metric.color ?? 'default'} label={metric.detail} sx={{ mt: 1.5 }} />
            </CardContent>
          </Card>
        </Grid>
      ))}
    </Grid>
  );
}
