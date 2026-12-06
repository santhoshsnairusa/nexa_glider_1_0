import { useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, Tab, Tabs, TextField, Typography,
} from '@mui/material';
import { Add, Delete } from '@mui/icons-material';
import { useAssignRole, useAudit, useRevokeRole, useRoles, useUserRoles } from './useRbac';
import type { AssignRoleRequest } from './rbacTypes';

export function RbacAuditPage() {
  const [tab, setTab] = useState(0);
  const [userId, setUserId] = useState('');
  const rolesQuery = useRoles();
  const userRolesQuery = useUserRoles(userId);
  const assignRole = useAssignRole(userId);
  const revokeRole = useRevokeRole(userId);

  const [assignDialog, setAssignDialog] = useState(false);
  const [roleId, setRoleId] = useState('');
  const [scopeType, setScopeType] = useState<'PLATFORM' | 'TENANT' | 'APPLICATION'>('APPLICATION');
  const [scopeId, setScopeId] = useState('');
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string>();

  const [auditFilters, setAuditFilters] = useState({ eventType: '', userId: '', applicationId: '', tenantId: '', outcome: '' });
  const auditQuery = useAudit({
    eventType: auditFilters.eventType || undefined,
    userId: auditFilters.userId || undefined,
    applicationId: auditFilters.applicationId || undefined,
    tenantId: auditFilters.tenantId || undefined,
    outcome: auditFilters.outcome || undefined,
    pageSize: 50,
  });

  const submitAssign = async (event: FormEvent) => {
    event.preventDefault();
    setError(undefined);
    try {
      const request: AssignRoleRequest = { roleId, scopeType, reason: reason || undefined };
      if (scopeType === 'APPLICATION') request.applicationId = scopeId || undefined;
      if (scopeType === 'TENANT') request.tenantId = scopeId || undefined;
      await assignRole.mutateAsync(request);
      setAssignDialog(false);
      setRoleId('');
      setScopeId('');
      setReason('');
    } catch (reasonError) {
      setError(getErrorMessage(reasonError, 'Unable to assign role.'));
    }
  };

  const roles = rolesQuery.data ?? [];
  const userRoles = userRolesQuery.data ?? [];
  const auditEntries = auditQuery.data ?? [];

  return (
    <Box>
      <Box sx={{ mb: 3 }}>
        <Typography variant="h4" sx={{ fontWeight: 800 }}>Roles and audit</Typography>
        <Typography color="text.secondary">Permission-based role administration and audit history</Typography>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}

      <Tabs value={tab} onChange={(_, value) => setTab(value)} sx={{ mb: 2 }}>
        <Tab label="Roles" />
        <Tab label="User assignments" />
        <Tab label="Audit history" />
      </Tabs>

      {tab === 0 && (
        <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
          {rolesQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading roles...</Typography> : roles.length === 0 ? <Typography sx={{ p: 4 }} color="text.secondary">No roles found</Typography> : (
            <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
              <thead><tr><th style={headerStyle}>Role</th><th style={headerStyle}>Code</th><th style={headerStyle}>Scope</th><th style={headerStyle}>Permissions</th><th style={headerStyle}>Status</th></tr></thead>
              <tbody>{roles.map((role) => (
                <tr key={role.id}>
                  <td style={cellStyle}><strong>{role.name}</strong><br /><Typography variant="caption">{role.description || '-'}</Typography></td>
                  <td style={cellStyle}>{role.code}</td>
                  <td style={cellStyle}>{role.scope}</td>
                  <td style={cellStyle}>{role.permissions.slice(0, 4).map((permission) => <Chip key={permission} size="small" label={permission} sx={{ mr: 0.5, mb: 0.5 }} />)}</td>
                  <td style={cellStyle}><Chip size="small" label={role.isActive ? 'ACTIVE' : 'INACTIVE'} /></td>
                </tr>
              ))}</tbody>
            </Box>
          )}
        </Paper>
      )}

      {tab === 1 && (
        <Box>
          <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, gap: 2, mb: 2 }}>
            <TextField label="User ID" value={userId} onChange={(event) => setUserId(event.target.value)} size="small" sx={{ width: { xs: '100%', sm: 360 } }} />
            <Button variant="contained" startIcon={<Add />} disabled={!userId} onClick={() => setAssignDialog(true)}>Assign role</Button>
          </Box>
          <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
            {!userId ? <Typography sx={{ p: 4 }} color="text.secondary">Enter a user ID</Typography> : userRolesQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading assignments...</Typography> : userRoles.length === 0 ? <Typography sx={{ p: 4 }} color="text.secondary">No role assignments</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>Role</th><th style={headerStyle}>Scope</th><th style={headerStyle}>Target</th><th style={headerStyle}>Status</th><th style={headerStyle}>Actions</th></tr></thead>
                <tbody>{userRoles.map((assignment) => (
                  <tr key={assignment.id}>
                    <td style={cellStyle}>{assignment.roleCode}</td>
                    <td style={cellStyle}>{assignment.scopeType}</td>
                    <td style={cellStyle}>{assignment.applicationId || assignment.tenantId || 'Platform'}</td>
                    <td style={cellStyle}><Chip size="small" label={assignment.status} /></td>
                    <td style={cellStyle}><Button size="small" color="error" startIcon={<Delete />} onClick={() => revokeRole.mutate({ assignmentId: assignment.id, reason: 'Revoked through Nexa Apps Manager' })}>Revoke</Button></td>
                  </tr>
                ))}</tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      {tab === 2 && (
        <Box>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, 1fr)', lg: 'repeat(5, 1fr)' }, gap: 1.5, mb: 2 }}>
            <TextField label="User ID" value={auditFilters.userId} onChange={(event) => setAuditFilters({ ...auditFilters, userId: event.target.value })} size="small" />
            <TextField label="Application ID" value={auditFilters.applicationId} onChange={(event) => setAuditFilters({ ...auditFilters, applicationId: event.target.value })} size="small" />
            <TextField label="Tenant ID" value={auditFilters.tenantId} onChange={(event) => setAuditFilters({ ...auditFilters, tenantId: event.target.value })} size="small" />
            <TextField label="Event type" value={auditFilters.eventType} onChange={(event) => setAuditFilters({ ...auditFilters, eventType: event.target.value })} size="small" />
            <TextField select label="Outcome" value={auditFilters.outcome} onChange={(event) => setAuditFilters({ ...auditFilters, outcome: event.target.value })} size="small"><MenuItem value="">All</MenuItem><MenuItem value="SUCCESS">Success</MenuItem><MenuItem value="FAILURE">Failure</MenuItem></TextField>
          </Box>
          <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
            {auditQuery.isLoading ? <Typography sx={{ p: 4 }}>Loading audit history...</Typography> : auditEntries.length === 0 ? <Typography sx={{ p: 4 }} color="text.secondary">No audit entries</Typography> : (
              <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                <thead><tr><th style={headerStyle}>Created</th><th style={headerStyle}>Event</th><th style={headerStyle}>Action</th><th style={headerStyle}>Actor</th><th style={headerStyle}>Target</th></tr></thead>
                <tbody>{auditEntries.map((entry) => (
                  <tr key={entry.id}>
                    <td style={cellStyle}>{new Date(entry.createdAt).toLocaleString()}</td>
                    <td style={cellStyle}>{entry.eventType}</td>
                    <td style={cellStyle}>{entry.action}</td>
                    <td style={cellStyle}>{entry.actorUserId || '-'}</td>
                    <td style={cellStyle}>{entry.applicationId || entry.tenantId || entry.userId || '-'}</td>
                  </tr>
                ))}</tbody>
              </Box>
            )}
          </Paper>
        </Box>
      )}

      <Dialog open={assignDialog} onClose={() => setAssignDialog(false)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitAssign}>
          <DialogTitle>Assign role</DialogTitle>
          <DialogContent><Stack spacing={2} sx={{ mt: 1 }}>
            <TextField select label="Role" value={roleId} onChange={(event) => setRoleId(event.target.value)} required>{roles.map((role) => <MenuItem key={role.id} value={role.id}>{role.name}</MenuItem>)}</TextField>
            <TextField select label="Scope" value={scopeType} onChange={(event) => setScopeType(event.target.value as 'PLATFORM' | 'TENANT' | 'APPLICATION')}><MenuItem value="PLATFORM">Platform</MenuItem><MenuItem value="TENANT">Tenant</MenuItem><MenuItem value="APPLICATION">Application</MenuItem></TextField>
            {scopeType !== 'PLATFORM' && <TextField label={scopeType === 'APPLICATION' ? 'Application ID' : 'Tenant ID'} value={scopeId} onChange={(event) => setScopeId(event.target.value)} required />}
            <TextField label="Reason" value={reason} onChange={(event) => setReason(event.target.value)} />
          </Stack></DialogContent>
          <DialogActions><Button onClick={() => setAssignDialog(false)}>Cancel</Button><Button type="submit" variant="contained" disabled={assignRole.isPending}>Assign</Button></DialogActions>
        </Box>
      </Dialog>
    </Box>
  );
}

function getErrorMessage(reason: unknown, fallback: string): string {
  if (reason && typeof reason === 'object' && 'response' in reason) {
    const data = (reason as { response?: { data?: { error?: { message?: string } | string } } }).response?.data;
    if (typeof data?.error === 'string') return data.error;
    if (data?.error?.message) return data.error.message;
  }
  return fallback;
}

const headerStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e5e7eb', fontSize: 13 };
const cellStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e5e7eb' };
