import { Card, CardContent, Typography } from '@mui/material';

export function PlaceholderPage({ title }: { title: string }) {
  return (
    <Card variant="outlined">
      <CardContent>
        <Typography variant="h5" sx={{ fontWeight: 800 }}>{title}</Typography>
        <Typography color="text.secondary" sx={{ mt: 1 }}>This module will be implemented in a later UI task.</Typography>
      </CardContent>
    </Card>
  );
}
