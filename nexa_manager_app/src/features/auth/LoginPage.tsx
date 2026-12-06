import { useState, type FormEvent } from 'react';
import { Alert, Box, Button, Card, CardContent, CircularProgress, TextField, Typography } from '@mui/material';
import { ShieldOutlined } from '@mui/icons-material';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { container } from '../../core/di/container';
import { runtimeConfig } from '../../core/config/runtimeConfig';
import { isReturnPathAuthorized, validateReturnPath } from '../../core/routing/returnPathValidator';
import { joinUrl } from '../../core/publicProducts/urlResolver';

export function LoginPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string>();
  const [loading, setLoading] = useState(false);

  const rawReturnTo = searchParams.get('returnTo') ?? searchParams.get('redirect');
  const validatedReturnPath = validateReturnPath(rawReturnTo, runtimeConfig.appManagerUrl);
  const rejectedReturnTo = Boolean(rawReturnTo && !validatedReturnPath);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setLoading(true);
    setError(undefined);
    try {
      await container.auth.login({ email, password, applicationCode: runtimeConfig.authApplicationCode });

      // Read trusted identity, roles, memberships, and entitlements from backend services
      const userContext = await container.dashboardContext.getContext();

      const canManageUsers =
        userContext.isPlatformAdmin || userContext.tenants.some((t) => t.canManageUsers);
      const canManageSubscriptions =
        userContext.isPlatformAdmin ||
        userContext.canManageBilling ||
        userContext.tenants.some((t) => t.canManageSubscriptions);

      if (
        validatedReturnPath &&
        isReturnPathAuthorized(validatedReturnPath, {
          isPlatformAdmin: userContext.isPlatformAdmin,
          isApplicationAdmin: userContext.isApplicationAdmin,
          administeredApplicationIds: userContext.administeredApplicationIds,
          canManageSubscriptions,
          canManageUsers,
          effectivePermissions: userContext.effectivePermissions,
        })
      ) {
        if (validatedReturnPath.startsWith('/products')) {
          const base =
            runtimeConfig.appManagerUrl && /^https?:/.test(runtimeConfig.appManagerUrl)
              ? runtimeConfig.appManagerUrl
              : window.location.origin;
          window.location.assign(joinUrl(base, validatedReturnPath));
          return;
        }
        navigate(validatedReturnPath, { replace: true });
        return;
      }

      navigate('/dashboard', { replace: true });
    } catch (reason) {
      const message = reason && typeof reason === 'object' && 'response' in reason
        ? (reason as { response?: { data?: { error?: { message?: string } } } }).response?.data?.error?.message
        : undefined;
      setError(message || 'Unable to sign in.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', px: 2, bgcolor: 'background.default' }}>
      <Card sx={{ width: '100%', maxWidth: 420, borderRadius: 2 }}>
        <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, mb: 3 }}>
            <ShieldOutlined color="primary" sx={{ fontSize: 34 }} />
            <Box>
              <Typography variant="overline" color="text.secondary">NexaAware</Typography>
              <Typography variant="h5" sx={{ fontWeight: 800 }}>Apps Manager</Typography>
            </Box>
          </Box>
          {rejectedReturnTo && (
            <Alert severity="warning" sx={{ mb: 2 }}>
              The requested return destination is external or invalid and was ignored for security.
            </Alert>
          )}
          {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
          <Box component="form" onSubmit={submit} sx={{ display: 'grid', gap: 2 }}>
            <TextField
              label="Email address"
              type="email"
              placeholder="name@company.com"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
              fullWidth
            />
            <TextField
              label="Password"
              type="password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              required
              fullWidth
            />
            <Button type="submit" variant="contained" size="large" disabled={loading} sx={{ py: 1.25 }}>
              {loading ? <CircularProgress size={22} color="inherit" /> : 'Sign in'}
            </Button>
          </Box>
        </CardContent>
      </Card>
    </Box>
  );
}
