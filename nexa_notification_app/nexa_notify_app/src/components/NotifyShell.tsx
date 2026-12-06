import { type ReactNode } from 'react';
import {
  Alert,
  AppBar,
  Badge,
  Box,
  Button,
  Chip,
  Divider,
  Drawer,
  List,
  ListItemButton,
  ListItemText,
  Stack,
  Toolbar,
  Typography,
} from '@mui/material';
import NotificationsActive from '@mui/icons-material/NotificationsActive';
import InfoOutlined from '@mui/icons-material/InfoOutlined';
import Logout from '@mui/icons-material/Logout';
import { Link as RouterLink, useLocation } from 'react-router-dom';
import { notifyContainer } from '../core/di/container';
import type { NotifySessionUser } from '../core/auth/tokenStore';
import { useNexaNotify } from '../sdk';

const DRAWER_WIDTH = 240;

interface NavItem {
  label: string;
  path: string;
  adminOnly?: boolean;
}

const NAV_ITEMS: NavItem[] = [
  { label: 'Overview', path: '/overview' },
  { label: 'Applications', path: '/applications', adminOnly: true },
  { label: 'Events', path: '/events', adminOnly: true },
  { label: 'Connections', path: '/connections', adminOnly: true },
  { label: 'Rules', path: '/rules', adminOnly: true },
  { label: 'Templates', path: '/templates', adminOnly: true },
  { label: 'Inbox & Preferences', path: '/inbox' },
  { label: 'Delivery Logs', path: '/deliveries', adminOnly: true },
  { label: 'Usage', path: '/usage' },
];

interface NotifyShellProps {
  user: NotifySessionUser;
  onSignOut: () => void;
  children: ReactNode;
}

export function NotifyShell({ user, onSignOut, children }: NotifyShellProps) {
  const location = useLocation();
  const { status, unreadCount, updatePrompt, dismissUpdatePrompt } = useNexaNotify();

  const visibleNav = NAV_ITEMS.filter((item) => !item.adminOnly || user.isAdmin);
  const setupGuideHref = notifyContainer.settings.resolver.setupGuideUrl();
  const helpHref = notifyContainer.settings.resolver.helpUrl('nexa-notify');

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: '#f8fafc' }}>
      <Drawer
        variant="permanent"
        sx={{
          width: DRAWER_WIDTH,
          flexShrink: 0,
          '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box', bgcolor: '#0d2144', color: '#fff' },
        }}
      >
        <Box sx={{ p: 2.5 }}>
          <Typography variant="h6" sx={{ fontWeight: 800, letterSpacing: '-0.02em' }}>NexaNotify</Typography>
          <Typography variant="caption" sx={{ color: 'rgba(255,255,255,0.72)', display: 'block' }}>
            Tenant: {user.tenantId}
          </Typography>
        </Box>
        <Divider sx={{ borderColor: 'rgba(255,255,255,0.12)' }} />
        <List sx={{ px: 1, py: 1 }}>
          {visibleNav.map((item) => {
            const active = location.pathname === item.path;
            return (
              <ListItemButton
                key={item.path}
                component={RouterLink}
                to={item.path}
                selected={active}
                sx={{
                  borderRadius: 1.5,
                  mb: 0.5,
                  color: '#fff',
                  '&.Mui-selected': { bgcolor: 'rgba(255,255,255,0.16)' },
                  '&:hover': { bgcolor: 'rgba(255,255,255,0.08)' },
                }}
              >
                <ListItemText primary={item.label} />
              </ListItemButton>
            );
          })}
        </List>
      </Drawer>

      <Box sx={{ flex: 1, display: 'flex', flexDirection: 'column', minWidth: 0 }}>
        <AppBar position="static" color="inherit" elevation={0} sx={{ borderBottom: '1px solid #e2e8f0', bgcolor: '#fff' }}>
          <Toolbar sx={{ justifyContent: 'space-between' }}>
            <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
              <Chip
                size="small"
                color={status === 'connected' ? 'success' : status === 'reconnecting' ? 'warning' : 'default'}
                label={`SignalR: ${status}`}
              />
              {notifyContainer.settings.isDevelopment && (
                <Chip size="small" color="info" variant="outlined" label="Development Mode" />
              )}
            </Stack>

            <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
              <Button component={RouterLink} to="/inbox" size="small" color="inherit" startIcon={
                <Badge badgeContent={unreadCount} color="error">
                  <NotificationsActive fontSize="small" />
                </Badge>
              }>
                Inbox
              </Button>
              <Button component="a" href={setupGuideHref} target="_blank" rel="noopener noreferrer" size="small" color="inherit" startIcon={<InfoOutlined fontSize="small" />}>
                Setup Guide
              </Button>
              <Button component="a" href={helpHref} target="_blank" rel="noopener noreferrer" size="small" color="inherit">
                Help Portal
              </Button>
              <Button size="small" color="inherit" startIcon={<Logout fontSize="small" />} onClick={onSignOut}>
                Sign out
              </Button>
            </Stack>
          </Toolbar>
        </AppBar>

        {updatePrompt && (
          <Alert
            severity="info"
            action={
              <Stack direction="row" spacing={1}>
                <Button size="small" onClick={() => window.location.reload()}>Refresh</Button>
                <Button size="small" onClick={dismissUpdatePrompt}>Dismiss</Button>
              </Stack>
            }
          >
            <strong>{updatePrompt.title}:</strong> {updatePrompt.body}
          </Alert>
        )}

        <Box component="main" sx={{ p: 3, flex: 1, overflowX: 'auto' }}>
          {children}
        </Box>
      </Box>
    </Box>
  );
}
