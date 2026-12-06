import { useState, type FormEvent } from 'react';
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent,
  DialogTitle, MenuItem, Paper, Stack, Tab, Tabs, TextField, Tooltip, Typography,
} from '@mui/material';
import { Cancel, CheckCircle, Visibility } from '@mui/icons-material';
import {
  useDecideApplicationRequest,
  useDecideSubscriber,
  useDecideTenant,
  usePendingApprovals,
} from '../onboarding/useOnboarding';
import type {
  OnboardingTenantRecord,
  PendingApplicationRequestRecord,
  SubscriberRecord,
} from '../onboarding/onboardingTypes';

type DecisionTarget =
  | { kind: 'subscriber'; action: 'approve' | 'reject'; record: SubscriberRecord }
  | { kind: 'tenant'; action: 'approve' | 'reject'; record: OnboardingTenantRecord }
  | { kind: 'application'; action: 'approve' | 'reject'; record: PendingApplicationRequestRecord };

type ViewTarget =
  | { kind: 'subscriber'; record: SubscriberRecord }
  | { kind: 'tenant'; record: OnboardingTenantRecord }
  | { kind: 'application'; record: PendingApplicationRequestRecord };

export function ApprovalCenterPage() {
  const [status, setStatus] = useState('PENDING');
  const [tab, setTab] = useState(0);
  const approvalsQuery = usePendingApprovals(status);
  const decideSubscriber = useDecideSubscriber();
  const decideTenant = useDecideTenant();
  const decideAppRequest = useDecideApplicationRequest();

  const [decision, setDecision] = useState<DecisionTarget | null>(null);
  const [viewing, setViewing] = useState<ViewTarget | null>(null);
  const [comments, setComments] = useState('');
  const [error, setError] = useState<string>();
  const [success, setSuccess] = useState<string>();

  const summary = approvalsQuery.data;
  const subscribers = summary?.subscribers ?? [];
  const tenants = summary?.tenants ?? [];
  const appRequests = summary?.applicationRequests ?? [];
  const history = summary?.history ?? [];

  const submitDecision = async (event: FormEvent) => {
    event.preventDefault();
    if (!decision) return;
    setError(undefined);
    setSuccess(undefined);
    const trimmedComments = comments.trim() || undefined;
    try {
      if (decision.kind === 'subscriber') {
        await decideSubscriber.mutateAsync({
          subscriberId: decision.record.id,
          action: decision.action,
          comments: trimmedComments,
        });
      } else if (decision.kind === 'tenant') {
        await decideTenant.mutateAsync({
          tenantId: decision.record.id,
          action: decision.action,
          comments: trimmedComments,
        });
      } else {
        await decideAppRequest.mutateAsync({
          requestId: decision.record.id,
          action: decision.action,
          comments: trimmedComments,
        });
      }
      setSuccess(`Request ${decision.action === 'approve' ? 'approved' : 'rejected'} successfully.`);
      setDecision(null);
      setComments('');
    } catch (reason) {
      setError(getErrorMessage(reason, 'Unable to process approval decision.'));
    }
  };

  const isBusy = decideSubscriber.isPending || decideTenant.isPending || decideAppRequest.isPending;

  return (
    <Box>
      <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'stretch', sm: 'center' }, gap: 2, mb: 3 }}>
        <Box>
          <Typography variant="h4" sx={{ fontWeight: 800 }}>Pending Approvals</Typography>
          <Typography color="text.secondary">
            Review subscriber registrations, tenant activations, and individual application access requests
          </Typography>
        </Box>
        <TextField
          select
          size="small"
          label="Status"
          value={status}
          onChange={(event) => setStatus(event.target.value)}
          sx={{ minWidth: 180 }}
        >
          {['PENDING', 'ACTIVE', 'APPROVED', 'REJECTED', 'CLOSED'].map((value) => (
            <MenuItem key={value} value={value}>{value}</MenuItem>
          ))}
        </TextField>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      {success && <Alert severity="success" sx={{ mb: 2 }}>{success}</Alert>}

      <Tabs value={tab} onChange={(_, value: number) => setTab(value)} sx={{ mb: 2 }} variant="scrollable" scrollButtons="auto">
        <Tab label={`Subscribers (${subscribers.length})`} />
        <Tab label={`Tenants (${tenants.length})`} />
        <Tab label={`Application requests (${appRequests.length})`} />
        <Tab label={`Approval history (${history.length})`} />
      </Tabs>

      {approvalsQuery.isLoading ? (
        <Paper variant="outlined" sx={{ p: 4 }}>
          <Typography>Loading pending approvals...</Typography>
        </Paper>
      ) : approvalsQuery.isError ? (
        <Alert severity="error">Unable to load approval requests. Verify administrator permissions.</Alert>
      ) : (
        <>
          {tab === 0 && (
            <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
              {subscribers.length === 0 ? (
                <Typography sx={{ p: 4 }} color="text.secondary">No {status.toLowerCase()} subscriber requests found.</Typography>
              ) : (
                <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                  <thead>
                    <tr>
                      <th style={headerStyle}>Subscriber</th>
                      <th style={headerStyle}>Type</th>
                      <th style={headerStyle}>Owner</th>
                      <th style={headerStyle}>Submitted</th>
                      <th style={headerStyle}>Status</th>
                      <th style={headerStyle}>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {subscribers.map((item) => (
                      <tr key={item.id}>
                        <td style={cellStyle}>
                          <strong>{item.displayName}</strong>
                          {item.organizationName && <Typography variant="caption" sx={{ display: 'block' }} color="text.secondary">{item.organizationName}</Typography>}
                        </td>
                        <td style={cellStyle}>{item.subscriberType}</td>
                        <td style={cellStyle}>{item.ownerDisplayName || item.ownerEmail || item.contactEmail}</td>
                        <td style={cellStyle}>{new Date(item.createdAt).toLocaleString()}</td>
                        <td style={cellStyle}><Chip size="small" label={item.status} /></td>
                        <td style={cellStyle}>
                          <Stack direction="row" spacing={1}>
                            <Button size="small" startIcon={<Visibility />} onClick={() => setViewing({ kind: 'subscriber', record: item })}>View</Button>
                            {item.status === 'PENDING' && (
                              <>
                                <Button size="small" color="success" startIcon={<CheckCircle />} onClick={() => { setDecision({ kind: 'subscriber', action: 'approve', record: item }); setComments(''); }}>Approve</Button>
                                <Button size="small" color="error" startIcon={<Cancel />} onClick={() => { setDecision({ kind: 'subscriber', action: 'reject', record: item }); setComments(''); }}>Reject</Button>
                              </>
                            )}
                          </Stack>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </Box>
              )}
            </Paper>
          )}

          {tab === 1 && (
            <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
              {tenants.length === 0 ? (
                <Typography sx={{ p: 4 }} color="text.secondary">No {status.toLowerCase()} tenant requests found.</Typography>
              ) : (
                <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                  <thead>
                    <tr>
                      <th style={headerStyle}>Tenant</th>
                      <th style={headerStyle}>Code</th>
                      <th style={headerStyle}>Owner</th>
                      <th style={headerStyle}>Submitted</th>
                      <th style={headerStyle}>Status</th>
                      <th style={headerStyle}>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {tenants.map((item) => (
                      <tr key={item.id}>
                        <td style={cellStyle}><strong>{item.name}</strong></td>
                        <td style={cellStyle}>{item.code}</td>
                        <td style={cellStyle}>{item.ownerDisplayName || item.ownerEmail || item.ownerUserId || '-'}</td>
                        <td style={cellStyle}>{new Date(item.createdAt).toLocaleString()}</td>
                        <td style={cellStyle}><Chip size="small" label={item.status} /></td>
                        <td style={cellStyle}>
                          <Stack direction="row" spacing={1}>
                            <Button size="small" startIcon={<Visibility />} onClick={() => setViewing({ kind: 'tenant', record: item })}>View</Button>
                            {item.status === 'PENDING' && (
                              <>
                                <Button size="small" color="success" startIcon={<CheckCircle />} onClick={() => { setDecision({ kind: 'tenant', action: 'approve', record: item }); setComments(''); }}>Approve</Button>
                                <Button size="small" color="error" startIcon={<Cancel />} onClick={() => { setDecision({ kind: 'tenant', action: 'reject', record: item }); setComments(''); }}>Reject</Button>
                              </>
                            )}
                          </Stack>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </Box>
              )}
            </Paper>
          )}

          {tab === 2 && (
            <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
              {appRequests.length === 0 ? (
                <Typography sx={{ p: 4 }} color="text.secondary">No {status.toLowerCase()} application access requests found.</Typography>
              ) : (
                <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                  <thead>
                    <tr>
                      <th style={headerStyle}>Application</th>
                      <th style={headerStyle}>Tenant</th>
                      <th style={headerStyle}>User</th>
                      <th style={headerStyle}>Email</th>
                      <th style={headerStyle}>Package</th>
                      <th style={headerStyle}>Request Message</th>
                      <th style={headerStyle}>Requested</th>
                      <th style={headerStyle}>Status</th>
                      <th style={headerStyle}>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {appRequests.map((item) => (
                      <tr key={item.id}>
                        <td style={cellStyle}>
                          <strong>{item.applicationName || item.applicationId}</strong>
                          {item.applicationCode && <Typography variant="caption" sx={{ display: 'block' }} color="text.secondary">{item.applicationCode}</Typography>}
                        </td>
                        <td style={cellStyle}>
                          <Tooltip title={`Tenant ID: ${item.tenantId}`} arrow placement="top-start">
                            <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                              {item.tenantName || item.tenantId}
                            </Typography>
                          </Tooltip>
                        </td>
                        <td style={cellStyle}>
                          <Tooltip title={`User ID: ${item.userId}`} arrow placement="top-start">
                            <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                              {item.userDisplayName || item.userEmail || item.userId}
                            </Typography>
                          </Tooltip>
                        </td>
                        <td style={cellStyle}>
                          <Typography variant="body2" color={item.userEmail ? 'text.primary' : 'text.secondary'}>
                            {item.userEmail || '-'}
                          </Typography>
                        </td>
                        <td style={cellStyle}>
                          <Tooltip title={item.packageId ? `Package ID: ${item.packageId}` : 'Default package'} arrow placement="top-start">
                            <Typography component="span" variant="body2" sx={{ cursor: 'help' }}>
                              {item.packageName || 'Default'}
                            </Typography>
                          </Tooltip>
                        </td>
                        <td style={cellStyle}>
                          {item.requestMessage ? (
                            <Tooltip title={item.requestMessage} arrow placement="top-start">
                              <Typography
                                variant="body2"
                                sx={{
                                  maxWidth: 240,
                                  overflow: 'hidden',
                                  textOverflow: 'ellipsis',
                                  whiteSpace: 'nowrap',
                                  cursor: 'help',
                                }}
                              >
                                {item.requestMessage}
                              </Typography>
                            </Tooltip>
                          ) : (
                            <Typography variant="body2" color="text.secondary">-</Typography>
                          )}
                        </td>
                        <td style={cellStyle}>{new Date(item.requestedAt).toLocaleString()}</td>
                        <td style={cellStyle}><Chip size="small" label={item.status} /></td>
                        <td style={cellStyle}>
                          <Stack direction="row" spacing={1}>
                            <Button size="small" startIcon={<Visibility />} onClick={() => setViewing({ kind: 'application', record: item })}>View</Button>
                            {item.status === 'PENDING' && (
                              <>
                                <Button size="small" color="success" startIcon={<CheckCircle />} onClick={() => { setDecision({ kind: 'application', action: 'approve', record: item }); setComments(''); }}>Approve</Button>
                                <Button size="small" color="error" startIcon={<Cancel />} onClick={() => { setDecision({ kind: 'application', action: 'reject', record: item }); setComments(''); }}>Reject</Button>
                              </>
                            )}
                          </Stack>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </Box>
              )}
            </Paper>
          )}

          {tab === 3 && (
            <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
              {history.length === 0 ? (
                <Typography sx={{ p: 4 }} color="text.secondary">No approval history recorded yet.</Typography>
              ) : (
                <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
                  <thead>
                    <tr>
                      <th style={headerStyle}>Timestamp</th>
                      <th style={headerStyle}>Entity</th>
                      <th style={headerStyle}>Action</th>
                      <th style={headerStyle}>Transition</th>
                      <th style={headerStyle}>Actor</th>
                      <th style={headerStyle}>Comments</th>
                    </tr>
                  </thead>
                  <tbody>
                    {history.map((entry) => (
                      <tr key={entry.id}>
                        <td style={cellStyle}>{new Date(entry.createdAt).toLocaleString()}</td>
                        <td style={cellStyle}>{entry.entityType}</td>
                        <td style={cellStyle}><Chip size="small" label={entry.action} /></td>
                        <td style={cellStyle}>{entry.previousStatus ? `${entry.previousStatus} → ${entry.newStatus}` : entry.newStatus}</td>
                        <td style={cellStyle}>{entry.actorDisplayName || entry.actorUserId}</td>
                        <td style={cellStyle}>{entry.comments || '-'}</td>
                      </tr>
                    ))}
                  </tbody>
                </Box>
              )}
            </Paper>
          )}
        </>
      )}

      <Dialog open={Boolean(decision)} onClose={() => setDecision(null)} fullWidth maxWidth="sm">
        <Box component="form" onSubmit={submitDecision}>
          <DialogTitle>
            {decision?.action === 'approve' ? 'Approve request' : 'Reject request'}
          </DialogTitle>
          <DialogContent>
            <TextField
              sx={{ mt: 1 }}
              label="Comments"
              value={comments}
              onChange={(event) => setComments(event.target.value)}
              fullWidth
              multiline
              minRows={3}
              required={decision?.action === 'reject'}
            />
          </DialogContent>
          <DialogActions>
            <Button onClick={() => setDecision(null)}>Cancel</Button>
            <Button
              type="submit"
              color={decision?.action === 'approve' ? 'success' : 'error'}
              variant="contained"
              disabled={isBusy}
            >
              {decision?.action === 'approve' ? 'Confirm approval' : 'Confirm rejection'}
            </Button>
          </DialogActions>
        </Box>
      </Dialog>

      <Dialog open={Boolean(viewing)} onClose={() => setViewing(null)} fullWidth maxWidth="sm">
        <DialogTitle>Request details</DialogTitle>
        <DialogContent>
          {viewing?.kind === 'subscriber' && (
            <Stack spacing={1} sx={{ mt: 1 }}>
              <Typography><strong>Subscriber:</strong> {viewing.record.displayName}</Typography>
              <Typography><strong>Type:</strong> {viewing.record.subscriberType}</Typography>
              {viewing.record.organizationName && <Typography><strong>Organization:</strong> {viewing.record.organizationName}</Typography>}
              <Typography><strong>Contact email:</strong> {viewing.record.contactEmail}</Typography>
              <Typography><strong>Owner:</strong> {viewing.record.ownerDisplayName || viewing.record.ownerEmail || viewing.record.ownerUserId}</Typography>
              <Typography><strong>Status:</strong> {viewing.record.status}</Typography>
              {viewing.record.reviewNotes && <Typography><strong>Comments:</strong> {viewing.record.reviewNotes}</Typography>}
            </Stack>
          )}
          {viewing?.kind === 'tenant' && (
            <Stack spacing={1} sx={{ mt: 1 }}>
              <Typography><strong>Tenant:</strong> {viewing.record.name}</Typography>
              <Typography><strong>Code:</strong> {viewing.record.code}</Typography>
              <Typography><strong>Owner:</strong> {viewing.record.ownerDisplayName || viewing.record.ownerEmail || viewing.record.ownerUserId || '-'}</Typography>
              <Typography><strong>Status:</strong> {viewing.record.status}</Typography>
              {viewing.record.reviewNotes && <Typography><strong>Comments:</strong> {viewing.record.reviewNotes}</Typography>}
            </Stack>
          )}
          {viewing?.kind === 'application' && (
            <Stack spacing={1} sx={{ mt: 1 }}>
              <Typography><strong>Application:</strong> {viewing.record.applicationName || viewing.record.applicationId}</Typography>
              <Typography>
                <strong>Tenant:</strong>{' '}
                <Tooltip title={`Tenant ID: ${viewing.record.tenantId}`} arrow>
                  <Box component="span" sx={{ cursor: 'help' }}>
                    {viewing.record.tenantName || viewing.record.tenantId}
                  </Box>
                </Tooltip>
              </Typography>
              <Typography>
                <strong>User:</strong>{' '}
                <Tooltip title={`User ID: ${viewing.record.userId}`} arrow>
                  <Box component="span" sx={{ cursor: 'help' }}>
                    {viewing.record.userDisplayName || viewing.record.userEmail || viewing.record.userId}
                  </Box>
                </Tooltip>
              </Typography>
              <Typography><strong>Email:</strong> {viewing.record.userEmail || '-'}</Typography>
              <Typography>
                <strong>Package:</strong>{' '}
                <Tooltip title={viewing.record.packageId ? `Package ID: ${viewing.record.packageId}` : 'Default package'} arrow>
                  <Box component="span" sx={{ cursor: 'help' }}>
                    {viewing.record.packageName || 'Default'}
                  </Box>
                </Tooltip>
              </Typography>
              <Typography><strong>Requested role:</strong> {viewing.record.requestedRole || 'STANDARD_USER'}</Typography>
              <Typography><strong>Status:</strong> {viewing.record.status}</Typography>
              {viewing.record.requestMessage && (
                <Typography sx={{ whiteSpace: 'pre-wrap' }}>
                  <strong>Request message:</strong> {viewing.record.requestMessage}
                </Typography>
              )}
              {viewing.record.reviewNotes && <Typography><strong>Review comments:</strong> {viewing.record.reviewNotes}</Typography>}
            </Stack>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setViewing(null)}>Close</Button>
        </DialogActions>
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
