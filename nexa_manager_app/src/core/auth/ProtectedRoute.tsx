import { Alert, Box, Button, CircularProgress, Paper, Typography } from '@mui/material';
import { Link, Navigate, Outlet, useLocation } from 'react-router-dom';
import { container } from '../di/container';
import { DashboardContextProvider } from './DashboardContextProvider';
import { useDashboardContext } from './useDashboardContext';

function ScopedOutletGuard() {
  const location = useLocation();
  const { context, isLoading, error, isRouteAllowed } = useDashboardContext();

  if (isLoading) {
    return (
      <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center' }}>
        <CircularProgress />
      </Box>
    );
  }

  if (error || !context) {
    return (
      <Box sx={{ p: 4, maxWidth: 640, mx: 'auto' }}>
        <Alert severity="error" sx={{ mb: 2 }}>
          Unable to verify your authorized roles and permissions from the backend service.
        </Alert>
        <Button component={Link} to="/login" variant="contained">
          Return to Sign In
        </Button>
      </Box>
    );
  }

  if (!isRouteAllowed(location.pathname)) {
    return (
      <Box sx={{ p: 4, maxWidth: 640, mx: 'auto' }}>
        <Paper variant="outlined" sx={{ p: 4, textAlign: 'center' }}>
          <Typography variant="h5" sx={{ fontWeight: 800, mb: 1 }}>
            Access Restricted
          </Typography>
          <Typography color="text.secondary" sx={{ mb: 3 }}>
            Your current account scope does not authorize access to <code>{location.pathname}</code>.
          </Typography>
          <Button component={Link} to="/dashboard" variant="contained">
            Go to My Dashboard
          </Button>
        </Paper>
      </Box>
    );
  }

  return <Outlet />;
}

export function ProtectedRoute() {
  const location = useLocation();

  if (!container.tokens.isAuthenticated()) {
    const returnTo = `${location.pathname}${location.search}`;
    const loginTarget = returnTo && returnTo !== '/login'
      ? `/login?returnTo=${encodeURIComponent(returnTo)}`
      : '/login';
    return <Navigate to={loginTarget} replace />;
  }

  return (
    <DashboardContextProvider>
      <ScopedOutletGuard />
    </DashboardContextProvider>
  );
}
