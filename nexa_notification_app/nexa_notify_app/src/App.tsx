import { useCallback, useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { CssBaseline, ThemeProvider, createTheme } from '@mui/material';
import { notifyContainer } from './core/di/container';
import { NexaNotifyProvider } from './sdk';
import { NotifyShell } from './components/NotifyShell';
import { LoginPage } from './features/auth/LoginPage';
import { OverviewPage } from './features/overview/OverviewPage';
import { ApplicationsPage } from './features/applications/ApplicationsPage';
import { EventsPage } from './features/events/EventsPage';
import { ConnectionsPage } from './features/connections/ConnectionsPage';
import { RulesPage } from './features/rules/RulesPage';
import { TemplatesPage } from './features/templates/TemplatesPage';
import { InboxPreferencesPage } from './features/inbox/InboxPreferencesPage';
import { DeliveryLogsPage } from './features/deliveries/DeliveryLogsPage';
import { UsagePage } from './features/usage/UsagePage';

const queryClient = new QueryClient();
const theme = createTheme({
  palette: {
    primary: { main: '#0d47a1' },
    background: { default: '#f8fafc' },
  },
});

export function App() {
  const [tokenVersion, setTokenVersion] = useState(0);

  useEffect(() => notifyContainer.tokens.subscribe(() => setTokenVersion((v) => v + 1)), []);

  const accessToken = notifyContainer.tokens.getAccessToken();
  const user = notifyContainer.tokens.getUser();
  const syncInbox = useCallback((since?: string) => notifyContainer.api.syncInbox(since), []);
  const basename = notifyContainer.settings.urls.appBasePath === '/'
    ? undefined
    : notifyContainer.settings.urls.appBasePath.replace(/\/+$/, '');

  void tokenVersion;

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <QueryClientProvider client={queryClient}>
        <BrowserRouter basename={basename}>
          {!user || !accessToken ? (
            <LoginPage onSignedIn={() => setTokenVersion((v) => v + 1)} />
          ) : (
            <NexaNotifyProvider
              hubUrl={notifyContainer.settings.urls.signalrHubUrl}
              accessToken={accessToken}
              tenantId={user.tenantId}
              syncInbox={syncInbox}
            >
              <NotifyShell user={user} onSignOut={() => notifyContainer.tokens.clear()}>
                <Routes>
                  <Route path="/overview" element={<OverviewPage />} />
                  <Route path="/inbox" element={<InboxPreferencesPage />} />
                  <Route path="/usage" element={<UsagePage />} />
                  {user.isAdmin && (
                    <>
                      <Route path="/applications" element={<ApplicationsPage />} />
                      <Route path="/events" element={<EventsPage />} />
                      <Route path="/connections" element={<ConnectionsPage />} />
                      <Route path="/rules" element={<RulesPage />} />
                      <Route path="/templates" element={<TemplatesPage />} />
                      <Route path="/deliveries" element={<DeliveryLogsPage />} />
                    </>
                  )}
                  <Route path="*" element={<Navigate to="/overview" replace />} />
                </Routes>
              </NotifyShell>
            </NexaNotifyProvider>
          )}
        </BrowserRouter>
      </QueryClientProvider>
    </ThemeProvider>
  );
}

export default App;
