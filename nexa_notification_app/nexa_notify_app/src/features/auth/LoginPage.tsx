import { useState, type FormEvent } from 'react';
import { Alert, Box, Button, Chip, Paper, Stack, TextField, Typography } from '@mui/material';
import { notifyContainer } from '../../core/di/container';

interface LoginPageProps {
  onSignedIn: () => void;
}

export function LoginPage({ onSignedIn }: LoginPageProps) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [tenantId, setTenantId] = useState('default');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      notifyContainer.tokens.setTenantId(tenantId);
      await notifyContainer.api.signInWithNexaAuth(
        email.trim(),
        password,
        notifyContainer.settings.authApplicationCode,
      );
      onSignedIn();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to sign in with NexaAuth.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center', bgcolor: '#eef4fc', p: 2 }}>
      <Paper variant="outlined" sx={{ p: 4, width: '100%', maxWidth: 440 }}>
        <Stack spacing={2.5} component="form" onSubmit={handleSubmit}>
          <Box>
            <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: 0.5 }}>
              <Typography variant="h5" sx={{ fontWeight: 800, color: '#0d2144' }}>NexaNotify</Typography>
              <Chip size="small" label={notifyContainer.settings.runtimeEnv} variant="outlined" />
            </Stack>
            <Typography variant="body2" color="text.secondary">
              Sign in with your NexaAuth account. Access tokens are held in memory only.
            </Typography>
          </Box>

          {notifyContainer.settings.configErrors.length > 0 && (
            <Alert severity="error">
              {notifyContainer.settings.configErrors.join(' ')}
            </Alert>
          )}
          {error && <Alert severity="error">{error}</Alert>}

          <TextField
            label="Email"
            type="email"
            required
            fullWidth
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            autoComplete="username"
          />
          <TextField
            label="Password"
            type="password"
            required
            fullWidth
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
          />
          <TextField
            label="Tenant ID"
            fullWidth
            value={tenantId}
            onChange={(e) => setTenantId(e.target.value)}
            helperText="Target tenant scope validated by the backend."
          />

          <Button type="submit" variant="contained" size="large" disabled={loading || notifyContainer.settings.configErrors.length > 0}>
            {loading ? 'Signing in...' : 'Sign in with NexaAuth'}
          </Button>
          <Button
            component="a"
            href={notifyContainer.settings.resolver.setupGuideUrl()}
            target="_blank"
            rel="noopener noreferrer"
            variant="text"
            size="small"
          >
            View Configuration &amp; Setup Guide (help.html)
          </Button>
        </Stack>
      </Paper>
    </Box>
  );
}
