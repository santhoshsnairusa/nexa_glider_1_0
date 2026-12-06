import { useState } from 'react';
import {
  Alert, AppBar, Avatar, Badge, Box, Button, Divider, Drawer, IconButton, List, ListItemButton,
  ListItemIcon, ListItemText, MenuItem, Snackbar, TextField, Toolbar, Typography,
} from '@mui/material';
import {
  Approval, Apps, History as Audit, Dashboard, Menu as MenuIcon, People,
  ReceiptLong, Settings, Storefront,
} from '@mui/icons-material';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { container } from '../../core/di/container';
import { useDashboardContext } from '../../core/auth/useDashboardContext';
import { resolveManagerHelpTarget } from '../../core/help/helpUrlBuilder';
import { useSalesRequestLiveNotifications } from '../../core/notifications/salesRequestLiveNotifications';
import type { DashboardScope } from '../../features/dashboard/dashboardContextTypes';
import { HelpLink } from '../common/HelpLink';

const drawerWidth = 256;

const SCOPE_LABELS: Record<DashboardScope, string> = {
  PLATFORM_ADMIN: 'Platform Admin',
  APPLICATION_ADMIN: 'Application Admin',
  TENANT_OWNER: 'Tenant / Subscriber',
  APPLICATION_USER: 'Application User',
};

const navigation = [
  { label: 'Overview', to: '/dashboard', icon: <Dashboard /> },
  { label: 'Registration', to: '/onboarding', icon: <Storefront /> },
  { label: 'Applications', to: '/applications', icon: <Apps /> },
  { label: 'Application lookups', to: '/application-lookups', icon: <Settings /> },
  { label: 'Subscriptions', to: '/subscriptions', icon: <ReceiptLong /> },
  { label: 'Tenants', to: '/tenants', icon: <Storefront /> },
  { label: 'Users', to: '/users', icon: <People /> },
  { label: 'Approval center', to: '/approvals', icon: <Approval /> },
  { label: 'Sales requests', to: '/sales-requests', icon: <Storefront /> },
  { label: 'Roles & permissions', to: '/permissions', icon: <Settings /> },
  { label: 'Audit history', to: '/audit', icon: <Audit /> },
];

export function DashboardLayout() {
  const [mobileOpen, setMobileOpen] = useState(false);
  const { context, activeScope, setActiveScope, isRouteAllowed } = useDashboardContext();
  const navigate = useNavigate();
  const location = useLocation();
  const helpTarget = resolveManagerHelpTarget(location.pathname);
  const canViewSalesRequests = isRouteAllowed('/sales-requests');
  const { latestToast, unreadCount, clearToast, resetUnread } = useSalesRequestLiveNotifications(canViewSalesRequests);

  const logout = async () => {
    await container.auth.logout();
    navigate('/login', { replace: true });
  };

  const visibleNavigation = navigation.filter((item) => {
    if (!isRouteAllowed(item.to)) {
      return false;
    }

    // Mirror active scope view while never granting unauthorized items
    if (activeScope === 'APPLICATION_USER') {
      return item.to === '/dashboard' || item.to === '/onboarding';
    }
    if (activeScope === 'TENANT_OWNER') {
      return ['/dashboard', '/onboarding', '/subscriptions', '/tenants', '/users'].includes(item.to);
    }
    if (activeScope === 'APPLICATION_ADMIN') {
      return ['/dashboard', '/onboarding', '/applications'].includes(item.to);
    }
    return true;
  });

  const drawer = (
    <Box sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      <Toolbar sx={{ px: 2 }}>
        <Avatar sx={{ width: 36, height: 36, mr: 1.5, bgcolor: 'primary.main' }}>
          {(context?.user.displayName || 'N').slice(0, 1).toUpperCase()}
        </Avatar>
        <Box sx={{ minWidth: 0 }}>
          <Typography variant="subtitle1" sx={{ lineHeight: 1.1, fontWeight: 800 }} noWrap>
            Nexa Apps
          </Typography>
          <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
            {SCOPE_LABELS[activeScope]}
          </Typography>
        </Box>
      </Toolbar>
      <Divider />
      <List sx={{ px: 1, py: 1.5 }}>
        {visibleNavigation.map((item) => (
          <ListItemButton
            component={NavLink}
            to={item.to}
            key={item.to}
            onClick={() => {
              setMobileOpen(false);
              if (item.to === '/sales-requests') resetUnread();
            }}
            sx={{
              borderRadius: 1.5,
              mb: 0.5,
              '&.active': {
                bgcolor: 'primary.main',
                color: 'white',
                '& .MuiListItemIcon-root': { color: 'white' },
              },
            }}
          >
            <ListItemIcon sx={{ minWidth: 40, color: 'text.secondary' }}>
              {item.to === '/sales-requests' && unreadCount > 0 ? (
                <Badge badgeContent={unreadCount} color="error">{item.icon}</Badge>
              ) : item.icon}
            </ListItemIcon>
            <ListItemText primary={item.label} />
          </ListItemButton>
        ))}
      </List>
      <Box sx={{ mt: 'auto', p: 2 }}>
        {context?.user && (
          <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mb: 1 }} noWrap>
            {context.user.email}
          </Typography>
        )}
        <Divider sx={{ mb: 1.5 }} />
        <ListItemButton onClick={logout} sx={{ borderRadius: 1.5 }}>
          <ListItemText primary="Sign out" />
        </ListItemButton>
      </Box>
    </Box>
  );

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar
        position="fixed"
        elevation={0}
        sx={{
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          bgcolor: 'background.paper',
          color: 'text.primary',
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <Toolbar sx={{ gap: 1.5 }}>
          <IconButton edge="start" onClick={() => setMobileOpen(true)} sx={{ mr: 1, display: { md: 'none' } }}>
            <MenuIcon />
          </IconButton>
          <Typography variant="h6" sx={{ fontWeight: 700, flexGrow: 1 }} noWrap>
            Nexa Application Manager
          </Typography>
          {context && context.availableScopes.length > 1 && (
            <TextField
              select
              size="small"
              label="View scope"
              aria-label="Switch administrative view scope"
              value={activeScope}
              onChange={(event) => {
                setActiveScope(event.target.value as DashboardScope);
                if (location.pathname !== '/dashboard') {
                  navigate('/dashboard');
                }
              }}
              sx={{ minWidth: 185 }}
            >
              {context.availableScopes.map((scope) => (
                <MenuItem key={scope} value={scope}>
                  {SCOPE_LABELS[scope]}
                </MenuItem>
              ))}
            </TextField>
          )}
          <HelpLink {...helpTarget} />
        </Toolbar>
      </AppBar>
      <Box component="nav" sx={{ width: { md: drawerWidth }, flexShrink: { md: 0 } }}>
        <Drawer
          variant="temporary"
          open={mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{ display: { xs: 'block', md: 'none' }, '& .MuiDrawer-paper': { width: drawerWidth } }}
        >
          {drawer}
        </Drawer>
        <Drawer
          variant="permanent"
          open
          sx={{ display: { xs: 'none', md: 'block' }, '& .MuiDrawer-paper': { width: drawerWidth, boxSizing: 'border-box', borderRight: 1, borderColor: 'divider' } }}
        >
          {drawer}
        </Drawer>
      </Box>
      <Box
        component="main"
        sx={{
          flexGrow: 1,
          p: { xs: 2, md: 3 },
          width: { md: `calc(100% - ${drawerWidth}px)` },
          ml: { md: `${drawerWidth}px` },
          pt: { xs: 10, md: 11 },
        }}
      >
        <Outlet />
      </Box>
      <Snackbar
        open={Boolean(latestToast)}
        autoHideDuration={8000}
        onClose={clearToast}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <Alert
          onClose={clearToast}
          severity={latestToast?.severity || 'info'}
          variant="filled"
          action={
            <Button
              color="inherit"
              size="small"
              onClick={() => {
                clearToast();
                resetUnread();
                navigate(latestToast?.actionUrl || '/sales-requests');
              }}
            >
              View
            </Button>
          }
        >
          <strong>{latestToast?.title}</strong> — {latestToast?.body}
        </Alert>
      </Snackbar>
    </Box>
  );
}
