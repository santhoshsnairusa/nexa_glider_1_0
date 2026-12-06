import { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  FormControlLabel,
  MenuItem,
  Pagination,
  Paper,
  Stack,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material';
import Visibility from '@mui/icons-material/Visibility';
import { useApplications } from '../applications/hooks/useApplications';
import { UserSelector } from '../users/UserSelector';
import { useSalesRequestDetail, useSalesRequestMutations, useSalesRequests } from './useSalesRequests';

const STATUS_OPTIONS = ['NEW', 'IN_REVIEW', 'NEEDS_INFORMATION', 'QUALIFIED', 'CONVERTED', 'REJECTED', 'CLOSED'] as const;
const RELATIONSHIP_OPTIONS = ['UNKNOWN', 'PROSPECT', 'EXISTING_CUSTOMER'] as const;

function statusColor(status: string): 'default' | 'primary' | 'secondary' | 'success' | 'warning' | 'error' {
  switch (status) {
    case 'NEW': return 'primary';
    case 'IN_REVIEW': return 'secondary';
    case 'NEEDS_INFORMATION': return 'warning';
    case 'QUALIFIED': return 'success';
    case 'CONVERTED': return 'success';
    case 'REJECTED': return 'error';
    default: return 'default';
  }
}

function getErrorMessage(reason: unknown, fallback: string): string {
  if (reason && typeof reason === 'object' && 'response' in reason) {
    const data = (reason as { response?: { data?: { error?: { message?: string } | string } } }).response?.data;
    if (typeof data?.error === 'string') return data.error;
    if (data?.error?.message) return data.error.message;
  }
  return fallback;
}

export function SalesRequestsPage() {
  const applicationsQuery = useApplications();
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [relationshipFilter, setRelationshipFilter] = useState('');
  const [accountTypeFilter, setAccountTypeFilter] = useState('');
  const [applicationFilter, setApplicationFilter] = useState('');
  const [page, setPage] = useState(1);

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [actionSuccess, setActionSuccess] = useState<string | null>(null);

  // Detail action states
  const [assigneeId, setAssigneeId] = useState<string | null>(null);
  const [noteText, setNoteText] = useState('');
  const [contactSummary, setContactSummary] = useState('');
  const [nextFollowUp, setNextFollowUp] = useState('');
  const [rejectionReason, setRejectionReason] = useState('');
  const [linkSubscriberId, setLinkSubscriberId] = useState('');
  const [linkTenantId, setLinkTenantId] = useState('');
  const [onboardingTenantName, setOnboardingTenantName] = useState('');
  const [createPendingAccess, setCreatePendingAccess] = useState(true);

  const listQuery = useSalesRequests({
    q: search || undefined,
    status: statusFilter || undefined,
    relationship: relationshipFilter || undefined,
    accountType: accountTypeFilter || undefined,
    applicationId: applicationFilter || undefined,
    page,
    pageSize: 15,
  });
  const detailQuery = useSalesRequestDetail(selectedId);
  const mutations = useSalesRequestMutations(selectedId);

  const items = listQuery.data?.items ?? [];
  const totalPages = listQuery.data?.totalPages ?? 1;
  const detail = detailQuery.data?.request ?? null;
  const auditHistory = detailQuery.data?.auditHistory ?? [];

  const openDetail = (id: string, currentAssignee?: string | null) => {
    setSelectedId(id);
    setAssigneeId(currentAssignee ?? null);
    setActionError(null);
    setActionSuccess(null);
    setNoteText('');
    setContactSummary('');
    setNextFollowUp('');
    setRejectionReason('');
    setLinkSubscriberId('');
    setLinkTenantId('');
    setOnboardingTenantName('');
  };

  const runAction = async (fn: () => Promise<unknown>, successMessage: string) => {
    setActionError(null);
    setActionSuccess(null);
    try {
      await fn();
      setActionSuccess(successMessage);
    } catch (reason) {
      setActionError(getErrorMessage(reason, 'Action failed.'));
    }
  };

  const hasDownstreamLink = Boolean(
    detail && (detail.convertedSubscriberId || detail.verifiedSubscriberId || detail.convertedTenantId || detail.verifiedTenantId),
  );

  return (
    <Box>
      <Box sx={{ mb: 3 }}>
        <Typography variant="h4" sx={{ fontWeight: 800 }}>Sales Requests</Typography>
        <Typography color="text.secondary">
          Review public product requests, qualify leads, link or onboard customers, and track conversion audit history
        </Typography>
      </Box>

      {/* Search & Filters */}
      <Paper variant="outlined" sx={{ p: 2, mb: 2.5 }}>
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={1.5}>
          <TextField
            size="small"
            label="Search number, business, contact, email"
            value={search}
            onChange={(e) => { setSearch(e.target.value); setPage(1); }}
            sx={{ flex: 2 }}
          />
          <TextField
            select
            size="small"
            label="Status"
            value={statusFilter}
            onChange={(e) => { setStatusFilter(e.target.value); setPage(1); }}
            sx={{ minWidth: 150 }}
          >
            <MenuItem value="">All statuses</MenuItem>
            {STATUS_OPTIONS.map((st) => <MenuItem key={st} value={st}>{st}</MenuItem>)}
          </TextField>
          <TextField
            select
            size="small"
            label="Relationship"
            value={relationshipFilter}
            onChange={(e) => { setRelationshipFilter(e.target.value); setPage(1); }}
            sx={{ minWidth: 165 }}
          >
            <MenuItem value="">All relationships</MenuItem>
            {RELATIONSHIP_OPTIONS.map((rel) => <MenuItem key={rel} value={rel}>{rel}</MenuItem>)}
          </TextField>
          <TextField
            select
            size="small"
            label="Account Type"
            value={accountTypeFilter}
            onChange={(e) => { setAccountTypeFilter(e.target.value); setPage(1); }}
            sx={{ minWidth: 140 }}
          >
            <MenuItem value="">All types</MenuItem>
            <MenuItem value="BUSINESS">Business</MenuItem>
            <MenuItem value="INDIVIDUAL">Individual</MenuItem>
          </TextField>
          <TextField
            select
            size="small"
            label="Product"
            value={applicationFilter}
            onChange={(e) => { setApplicationFilter(e.target.value); setPage(1); }}
            sx={{ minWidth: 170 }}
          >
            <MenuItem value="">All products</MenuItem>
            {(applicationsQuery.data ?? []).map((app) => (
              <MenuItem key={app.id} value={app.id}>{app.name}</MenuItem>
            ))}
          </TextField>
        </Stack>
      </Paper>

      {listQuery.isError && <Alert severity="error" sx={{ mb: 2 }}>Unable to load sales requests.</Alert>}

      <Paper variant="outlined" sx={{ overflowX: 'auto' }}>
        {listQuery.isLoading ? (
          <Typography sx={{ p: 4 }}>Loading sales requests...</Typography>
        ) : items.length === 0 ? (
          <Typography sx={{ p: 4 }} color="text.secondary">No sales requests matched your filter criteria.</Typography>
        ) : (
          <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse' }}>
            <thead>
              <tr>
                <th style={headerStyle}>Request #</th>
                <th style={headerStyle}>Requester</th>
                <th style={headerStyle}>Email</th>
                <th style={headerStyle}>Product / Package</th>
                <th style={headerStyle}>Request Message</th>
                <th style={headerStyle}>Relationship</th>
                <th style={headerStyle}>Status</th>
                <th style={headerStyle}>Assignee</th>
                <th style={headerStyle}>Created</th>
                <th style={headerStyle}>Actions</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.id}>
                  <td style={cellStyle}>
                    <Typography variant="body2" sx={{ fontFamily: 'monospace', fontWeight: 700 }}>
                      {item.requestNumber}
                    </Typography>
                    <Typography variant="caption" color="text.secondary">{item.source}</Typography>
                  </td>
                  <td style={cellStyle}>
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>
                      {item.businessName || item.contactName || item.contactEmail}
                    </Typography>
                    <Typography variant="caption" color="text.secondary" sx={{ display: 'block' }}>
                      {item.contactName && item.businessName ? `${item.contactName} · ` : ''}{item.accountType}
                    </Typography>
                  </td>
                  <td style={cellStyle}>
                    <Typography variant="body2">{item.contactEmail}</Typography>
                  </td>
                  <td style={cellStyle}>
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>{item.applicationName}</Typography>
                    <Tooltip title={`Package ID: ${item.packageId}`} arrow>
                      <Typography component="span" variant="caption" color="text.secondary" sx={{ cursor: 'help' }}>
                        {item.packageName} ({item.billingCycle}, {item.requestedSeats} seat{item.requestedSeats === 1 ? '' : 's'})
                      </Typography>
                    </Tooltip>
                  </td>
                  <td style={cellStyle}>
                    {item.notes ? (
                      <Tooltip title={item.notes} arrow placement="top-start">
                        <Typography
                          variant="body2"
                          sx={{
                            maxWidth: 220,
                            overflow: 'hidden',
                            textOverflow: 'ellipsis',
                            whiteSpace: 'nowrap',
                            cursor: 'help',
                          }}
                        >
                          {item.notes}
                        </Typography>
                      </Tooltip>
                    ) : (
                      <Typography variant="body2" color="text.secondary">-</Typography>
                    )}
                  </td>
                  <td style={cellStyle}>
                    <Chip size="small" label={item.customerRelationship} variant="outlined" />
                  </td>
                  <td style={cellStyle}>
                    <Chip size="small" label={item.status} color={statusColor(item.status)} />
                  </td>
                  <td style={cellStyle}>
                    {item.assignedToDisplayName || item.assignedToUserId || 'Unassigned'}
                  </td>
                  <td style={cellStyle}>{new Date(item.createdAt).toLocaleString()}</td>
                  <td style={cellStyle}>
                    <Button
                      size="small"
                      startIcon={<Visibility />}
                      onClick={() => openDetail(item.id, item.assignedToUserId)}
                    >
                      Review
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </Box>
        )}
      </Paper>

      {totalPages > 1 && (
        <Box sx={{ display: 'flex', justifyContent: 'center', mt: 2 }}>
          <Pagination count={totalPages} page={page} onChange={(_, next) => setPage(next)} color="primary" />
        </Box>
      )}

      {/* Sales Request Detail & Workflow Dialog */}
      <Dialog open={Boolean(selectedId)} onClose={() => setSelectedId(null)} fullWidth maxWidth="md">
        <DialogTitle sx={{ fontWeight: 800 }}>
          {detail ? `Sales Request ${detail.requestNumber}` : 'Sales Request Details'}
        </DialogTitle>
        <DialogContent dividers>
          {detailQuery.isLoading || !detail ? (
            <Typography sx={{ py: 3 }}>Loading request details...</Typography>
          ) : (
            <Stack spacing={2.5}>
              {actionError && <Alert severity="error">{actionError}</Alert>}
              {actionSuccess && <Alert severity="success">{actionSuccess}</Alert>}

              {/* Core Summary */}
              <Paper variant="outlined" sx={{ p: 2, bgcolor: '#f8fafc' }}>
                <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap', mb: 1 }}>
                  <Chip size="small" label={detail.status} color={statusColor(detail.status)} />
                  <Chip size="small" label={detail.customerRelationship} variant="outlined" />
                  <Chip size="small" label={detail.accountType} variant="outlined" />
                  <Chip size="small" label={detail.source} variant="outlined" />
                </Stack>
                <Typography variant="body2">
                  <strong>Product / Package:</strong> {detail.applicationName} — {detail.packageName} ({detail.billingCycle}, {detail.requestedSeats} seat(s), {detail.quotedPrice !== null && detail.quotedPrice !== undefined ? `${detail.currency} ${detail.quotedPrice}` : 'Custom quote'})
                </Typography>
                {detail.businessName && (
                  <Typography variant="body2"><strong>Business:</strong> {detail.businessName}</Typography>
                )}
                <Typography variant="body2">
                  <strong>Contact:</strong> {detail.contactName || '-'}{detail.contactPhone ? ` · ${detail.contactPhone}` : ''}
                </Typography>
                <Typography variant="body2">
                  <strong>Email:</strong> {detail.contactEmail}
                </Typography>
                {detail.contactDetails && (
                  <Typography variant="body2"><strong>Contact Details:</strong> {detail.contactDetails}</Typography>
                )}
                {detail.notes && (
                  <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap' }}>
                    <strong>Request Message:</strong> {detail.notes}
                  </Typography>
                )}
                {detail.rejectionReason && (
                  <Alert severity="error" sx={{ mt: 1 }}>
                    <strong>Rejection Reason:</strong> {detail.rejectionReason}
                  </Alert>
                )}
                {detail.suggestedSubscriberId && !detail.verifiedSubscriberId && (
                  <Alert severity="info" sx={{ mt: 1 }}>
                    Internal review suggestion: matching subscriber email found (Subscriber ID: <code>{detail.suggestedSubscriberId}</code>). Verify before linking.
                  </Alert>
                )}
                {(detail.verifiedSubscriberId || detail.verifiedTenantId || detail.convertedAccessRequestId) && (
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1 }}>
                    Linked Records — Subscriber: {detail.convertedSubscriberId || detail.verifiedSubscriberId || '-'} · Tenant: {detail.verifiedTenantName || detail.convertedTenantId || detail.verifiedTenantId || '-'} · Onboarding Request: {detail.convertedAccessRequestId || '-'}
                  </Typography>
                )}
              </Paper>

              {/* Assignment */}
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ alignItems: { sm: 'center' } }}>
                <Box sx={{ flex: 1 }}>
                  <UserSelector
                    mode="single"
                    label="Assign to Admin"
                    value={assigneeId}
                    onChange={setAssigneeId}
                    allowEmptySearch
                  />
                </Box>
                <Button
                  variant="outlined"
                  disabled={mutations.assign.isPending}
                  onClick={() => runAction(() => mutations.assign.mutateAsync({ id: detail.id, assignedToUserId: assigneeId }), 'Assignee updated.')}
                >
                  Save Assignee
                </Button>
              </Stack>

              {/* Lifecycle Transitions */}
              <Paper variant="outlined" sx={{ p: 2 }}>
                <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>Workflow Lifecycle</Typography>
                <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap', mb: 1.5 }}>
                  {detail.status === 'NEW' && (
                    <Button size="small" variant="contained" onClick={() => runAction(() => mutations.updateStatus.mutateAsync({ id: detail.id, status: 'IN_REVIEW' }), 'Moved to In Review.')}>
                      Start Review
                    </Button>
                  )}
                  {(detail.status === 'IN_REVIEW' || detail.status === 'QUALIFIED') && (
                    <Button size="small" variant="outlined" color="warning" onClick={() => runAction(() => mutations.updateStatus.mutateAsync({ id: detail.id, status: 'NEEDS_INFORMATION' }), 'Marked Needs Information.')}>
                      Needs Information
                    </Button>
                  )}
                  {(detail.status === 'IN_REVIEW' || detail.status === 'NEEDS_INFORMATION') && (
                    <Button size="small" variant="contained" color="success" onClick={() => runAction(() => mutations.updateStatus.mutateAsync({ id: detail.id, status: 'QUALIFIED' }), 'Request qualified.')}>
                      Qualify
                    </Button>
                  )}
                  {detail.status === 'QUALIFIED' && (
                    <Button
                      size="small"
                      variant="contained"
                      color="primary"
                      disabled={!hasDownstreamLink}
                      onClick={() => runAction(() => mutations.convert.mutateAsync({ id: detail.id }), 'Sales request converted.')}
                    >
                      Convert Request
                    </Button>
                  )}
                  {detail.status !== 'CLOSED' && (
                    <Button size="small" variant="outlined" onClick={() => runAction(() => mutations.updateStatus.mutateAsync({ id: detail.id, status: 'CLOSED' }), 'Request closed.')}>
                      Close
                    </Button>
                  )}
                </Stack>

                {detail.status !== 'CLOSED' && detail.status !== 'CONVERTED' && detail.status !== 'REJECTED' && (
                  <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
                    <TextField
                      size="small"
                      label="Rejection Reason"
                      value={rejectionReason}
                      onChange={(e) => setRejectionReason(e.target.value)}
                      fullWidth
                    />
                    <Button
                      size="small"
                      color="error"
                      variant="outlined"
                      disabled={!rejectionReason.trim()}
                      onClick={() => runAction(() => mutations.updateStatus.mutateAsync({ id: detail.id, status: 'REJECTED', reason: rejectionReason.trim() }), 'Request rejected.')}
                    >
                      Reject
                    </Button>
                  </Stack>
                )}
              </Paper>

              {/* Customer Linking & Separate Onboarding Actions */}
              <Paper variant="outlined" sx={{ p: 2 }}>
                <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>
                  Customer Linking &amp; Separate Onboarding
                </Typography>
                <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mb: 1.5 }}>
                  Link an existing subscriber/tenant or initiate a separate pending onboarding record. Subscription approval, payment, and access grants remain separate in Approval Center.
                </Typography>
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ mb: 1.5 }}>
                  <TextField
                    size="small"
                    label="Subscriber ID"
                    value={linkSubscriberId}
                    onChange={(e) => setLinkSubscriberId(e.target.value)}
                    placeholder={detail.suggestedSubscriberId || ''}
                    fullWidth
                  />
                  <TextField
                    size="small"
                    label="Tenant ID (UUID)"
                    value={linkTenantId}
                    onChange={(e) => setLinkTenantId(e.target.value)}
                    fullWidth
                  />
                  <Button
                    size="small"
                    variant="outlined"
                    disabled={!linkSubscriberId.trim() && !linkTenantId.trim()}
                    onClick={() =>
                      runAction(
                        () =>
                          mutations.linkCustomer.mutateAsync({
                            id: detail.id,
                            subscriberId: linkSubscriberId.trim() || undefined,
                            tenantId: linkTenantId.trim() || undefined,
                          }),
                        'Customer record linked.',
                      )
                    }
                  >
                    Link Customer
                  </Button>
                </Stack>
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ alignItems: { sm: 'center' } }}>
                  <TextField
                    size="small"
                    label="Onboarding Tenant Name"
                    value={onboardingTenantName}
                    onChange={(e) => setOnboardingTenantName(e.target.value)}
                    placeholder={detail.businessName || detail.contactName || ''}
                    fullWidth
                  />
                  <FormControlLabel
                    control={<Checkbox checked={createPendingAccess} onChange={(e) => setCreatePendingAccess(e.target.checked)} />}
                    label={<Typography variant="caption">Include pending access request</Typography>}
                  />
                  <Button
                    size="small"
                    variant="contained"
                    onClick={() =>
                      runAction(
                        () =>
                          mutations.createOnboarding.mutateAsync({
                            id: detail.id,
                            tenantName: onboardingTenantName.trim() || undefined,
                            createPendingAccessRequest: createPendingAccess,
                          }),
                        'Pending onboarding record created (approval remains separate).',
                      )
                    }
                  >
                    Create Onboarding
                  </Button>
                </Stack>
              </Paper>

              {/* Notes & Follow-up Contact Log */}
              <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
                <Paper variant="outlined" sx={{ p: 2, flex: 1 }}>
                  <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>Internal Notes</Typography>
                  {detail.internalNotes && (
                    <Typography variant="caption" color="text.secondary" sx={{ display: 'block', whiteSpace: 'pre-line', mb: 1 }}>
                      {detail.internalNotes}
                    </Typography>
                  )}
                  <Stack spacing={1}>
                    <TextField size="small" label="Add internal note" multiline rows={2} value={noteText} onChange={(e) => setNoteText(e.target.value)} fullWidth />
                    <Button
                      size="small"
                      variant="outlined"
                      disabled={!noteText.trim()}
                      onClick={() => runAction(async () => { await mutations.addNote.mutateAsync({ id: detail.id, note: noteText.trim() }); setNoteText(''); }, 'Note saved.')}
                    >
                      Add Note
                    </Button>
                  </Stack>
                </Paper>

                <Paper variant="outlined" sx={{ p: 2, flex: 1 }}>
                  <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>Contact &amp; Follow-up</Typography>
                  <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mb: 1 }}>
                    Last contacted: {detail.lastContactedAt ? new Date(detail.lastContactedAt).toLocaleString() : 'Never'} · Next follow-up: {detail.nextFollowUpAt ? new Date(detail.nextFollowUpAt).toLocaleString() : 'Not scheduled'}
                  </Typography>
                  <Stack spacing={1}>
                    <TextField size="small" label="Contact summary" value={contactSummary} onChange={(e) => setContactSummary(e.target.value)} fullWidth />
                    <TextField
                      size="small"
                      label="Next follow-up"
                      type="datetime-local"
                      value={nextFollowUp}
                      onChange={(e) => setNextFollowUp(e.target.value)}
                      slotProps={{ inputLabel: { shrink: true } }}
                      fullWidth
                    />
                    <Button
                      size="small"
                      variant="outlined"
                      onClick={() =>
                        runAction(
                          async () => {
                            await mutations.recordContact.mutateAsync({
                              id: detail.id,
                              nextFollowUpAt: nextFollowUp ? new Date(nextFollowUp).toISOString() : undefined,
                              summary: contactSummary.trim() || undefined,
                            });
                            setContactSummary('');
                          },
                          'Contact logged.',
                        )
                      }
                    >
                      Log Contact
                    </Button>
                  </Stack>
                </Paper>
              </Stack>

              {/* Audit History */}
              <Box>
                <Divider sx={{ mb: 1.5 }} />
                <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>Audit History</Typography>
                {auditHistory.length === 0 ? (
                  <Typography variant="caption" color="text.secondary">No audit entries yet.</Typography>
                ) : (
                  <Stack spacing={1}>
                    {auditHistory.map((entry) => (
                      <Paper key={entry.id} variant="outlined" sx={{ p: 1.25 }}>
                        <Stack direction="row" spacing={1} sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
                          <Typography variant="caption" sx={{ fontWeight: 700 }}>
                            {entry.action} ({entry.previousStatus ? `${entry.previousStatus} → ` : ''}{entry.newStatus})
                          </Typography>
                          <Typography variant="caption" color="text.secondary">
                            {entry.actorDisplayName || entry.actorUserId} · {new Date(entry.createdAt).toLocaleString()}
                          </Typography>
                        </Stack>
                        {entry.comments && <Typography variant="body2">{entry.comments}</Typography>}
                      </Paper>
                    ))}
                  </Stack>
                )}
              </Box>
            </Stack>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setSelectedId(null)}>Close</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}

const headerStyle: React.CSSProperties = { textAlign: 'left', padding: 12, borderBottom: '1px solid #e5e7eb', fontSize: 13 };
const cellStyle: React.CSSProperties = { padding: 12, borderBottom: '1px solid #e5e7eb' };
