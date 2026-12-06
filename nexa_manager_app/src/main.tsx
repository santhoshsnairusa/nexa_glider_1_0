import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import { CssBaseline, ThemeProvider, createTheme } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import App from './App';
import { UnauthorizedHandler } from './core/auth/UnauthorizedHandler';

const theme = createTheme({
  palette: { primary: { main: '#176b5b' }, background: { default: '#f4f7f6', paper: '#ffffff' } },
  shape: { borderRadius: 8 },
  typography: { fontFamily: 'IBM Plex Sans, Segoe UI, sans-serif' },
});

const queryClient = new QueryClient({ defaultOptions: { queries: { retry: 1, refetchOnWindowFocus: false } } });

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <ThemeProvider theme={theme}>
        <CssBaseline />
        <BrowserRouter>
          <UnauthorizedHandler />
          <App />
        </BrowserRouter>
      </ThemeProvider>
    </QueryClientProvider>
  </StrictMode>,
);
