import { useEffect, useMemo, useState, type FormEvent } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  FormControlLabel,
  MenuItem,
  Paper,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import type { PublicProductUrlResolver } from '../../core/publicProducts/urlResolver';
import {
  formatMoney,
  type BillingCycle,
  type ComputedPackagePricing,
} from './pricingCalculations';
import type {
  IPublicProductApiService,
  PackageRevalidationResponseDto,
  SubscriptionRequestSubmissionResultDto,
  UserTenantOptionDto,
} from './publicProductApiService';
import type { PublicPricingPackageDto } from './publicProductTypes';

export interface SubscriptionRequestDialogProps {
  open: boolean;
  onClose: () => void;
  applicationId: string;
  applicationName: string;
  selectedPackage: PublicPricingPackageDto;
  computedPricing: ComputedPackagePricing;
  billingCycle: BillingCycle;
  apiService: IPublicProductApiService;
  resolver: PublicProductUrlResolver;
}

export function SubscriptionRequestDialog({
  open,
  onClose,
  applicationId,
  applicationName,
  selectedPackage,
  computedPricing,
  billingCycle,
  apiService,
  resolver,
}: SubscriptionRequestDialogProps) {
  const pkgCode = selectedPackage.code || selectedPackage.packageCode || selectedPackage.id;
  const pkgName = selectedPackage.name || selectedPackage.packageName || pkgCode;

  const [loadingContext, setLoadingContext] = useState(true);
  const [tenants, setTenants] = useState<UserTenantOptionDto[]>([]);
  const [subscriberId, setSubscriberId] = useState<string>('');
  const [revalidation, setRevalidation] = useState<PackageRevalidationResponseDto | null>(null);
  const [priceChangeAcknowledged, setPriceChangeAcknowledged] = useState(false);

  const [tenantMode, setTenantMode] = useState<'existing' | 'create'>('existing');
  const [selectedTenantId, setSelectedTenantId] = useState('');
  const [newTenantName, setNewTenantName] = useState('');
  const [newTenantCode, setNewTenantCode] = useState('');
  const [subscriberType, setSubscriberType] = useState<'ORGANIZATION' | 'INDIVIDUAL'>('ORGANIZATION');

  const [contactName, setContactName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const initialSeats = Math.max(1, selectedPackage.minimumUsers ?? selectedPackage.minimumSeats ?? 1);
  const [requestedSeats, setRequestedSeats] = useState<number>(initialSeats);
  const [notes, setNotes] = useState('');
  const [termsAccepted, setTermsAccepted] = useState(false);

  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [submissionResult, setSubmissionResult] = useState<SubscriptionRequestSubmissionResultDto | null>(null);

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();

    const load = async () => {
      setLoadingContext(true);
      setSubmitError(null);
      setSubmissionResult(null);
      setPriceChangeAcknowledged(false);
      setRequestedSeats(initialSeats);

      try {
        const [reval, tenantContext] = await Promise.all([
          apiService.revalidateSubscriptionPackage(
            {
              applicationId,
              packageId: selectedPackage.id,
              billingCycle,
              requestedSeats: initialSeats,
              expectedPrice: computedPricing.effectivePrice,
              expectedCurrency: computedPricing.currency,
            },
            controller.signal,
          ),
          apiService.getAuthenticatedTenantContext(controller.signal),
        ]);

        if (controller.signal.aborted) return;
        setRevalidation(reval);
        setTenants(tenantContext.tenants);
        setSubscriberId(tenantContext.subscriberId ?? '');
        if (tenantContext.userDisplayName) setContactName(tenantContext.userDisplayName);
        if (tenantContext.userEmail) setContactEmail(tenantContext.userEmail);

        const eligibleTenants = tenantContext.tenants.filter((t) => t.canRequestApplications);
        if (eligibleTenants.length > 0) {
          setTenantMode('existing');
          setSelectedTenantId(eligibleTenants[0].tenantId);
        } else {
          setTenantMode('create');
          setSelectedTenantId('');
        }
        setLoadingContext(false);
      } catch (err: unknown) {
        if (controller.signal.aborted) return;
        setSubmitError(err instanceof Error ? err.message : 'Unable to load tenant context or validate pricing.');
        setLoadingContext(false);
      }
    };

    void load();
    return () => controller.abort();
  }, [apiService, applicationId, billingCycle, computedPricing.currency, computedPricing.effectivePrice, initialSeats, open, selectedPackage.id]);

  const authorizedTenants = useMemo(
    () => tenants.filter((t) => t.canRequestApplications),
    [tenants],
  );

  const effectivePrice = revalidation?.currentPrice ?? computedPricing.effectivePrice;
  const effectiveCurrency = revalidation?.currency ?? computedPricing.currency;
  const minSeats = revalidation?.minimumSeats ?? Math.max(1, selectedPackage.minimumUsers ?? 1);
  const maxSeats = revalidation?.maximumUsers ?? (selectedPackage.maximumUsers ?? 0);
  const isPerUser =
    (revalidation?.pricingModel ?? selectedPackage.pricingModel)?.trim().toUpperCase() === 'PER_USER';

  const estimatedTotalLabel = useMemo(() => {
    if (effectivePrice === null || effectivePrice === undefined) return 'Custom quote (confirmed during review)';
    if (effectivePrice === 0) return 'Free';
    const multiplier = isPerUser ? Math.max(1, requestedSeats) : 1;
    const total = effectivePrice * multiplier;
    return `${formatMoney(total, effectiveCurrency)} (${billingCycle === 'YEARLY' ? 'billed yearly' : 'billed monthly'})`;
  }, [billingCycle, effectiveCurrency, effectivePrice, isPerUser, requestedSeats]);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (submitting || submissionResult) return;

    setSubmitError(null);

    if (!termsAccepted) {
      setSubmitError('Please confirm the required acknowledgement before submitting.');
      return;
    }

    if (revalidation && !revalidation.eligible) {
      setSubmitError(revalidation.message || 'This package is no longer eligible.');
      return;
    }

    if (revalidation?.priceChanged && !priceChangeAcknowledged) {
      setSubmitError('Pricing changed since you opened this form. Please confirm the updated pricing before submitting.');
      return;
    }

    if (requestedSeats < minSeats || (maxSeats > 0 && requestedSeats > maxSeats)) {
      setSubmitError(
        maxSeats > 0
          ? `Requested seats must be between ${minSeats} and ${maxSeats}.`
          : `Requested seats must be at least ${minSeats}.`,
      );
      return;
    }

    setSubmitting(true);
    try {
      const result = await apiService.submitSubscriptionRequest({
        applicationId,
        packageId: selectedPackage.id,
        billingCycle,
        requestedSeats,
        expectedPrice: effectivePrice,
        expectedCurrency: effectiveCurrency,
        tenantMode,
        tenantId: tenantMode === 'existing' ? selectedTenantId : undefined,
        subscriberId: subscriberId || undefined,
        subscriberType,
        newTenantName: tenantMode === 'create' ? newTenantName.trim() : undefined,
        newTenantCode: tenantMode === 'create' ? newTenantCode.trim() || undefined : undefined,
        contactName: contactName.trim(),
        contactEmail: contactEmail.trim(),
        notes: notes.trim() || undefined,
      });

      setSubmissionResult(result);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to submit subscription request.';
      setSubmitError(message);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Dialog
      open={open}
      onClose={submitting ? undefined : onClose}
      fullWidth
      maxWidth="sm"
      aria-labelledby="subscription-request-title"
    >
      <DialogTitle id="subscription-request-title" sx={{ fontWeight: 800, color: '#0d2144' }}>
        {computedPricing.ctaLabel}: {applicationName}
      </DialogTitle>

      {submissionResult ? (
        <>
          <DialogContent dividers>
            <Stack spacing={2.5}>
              <Alert severity="success">
                Your subscription request has been submitted and queued for Nexa administrator review.
              </Alert>
              <Paper variant="outlined" sx={{ p: 2.5, bgcolor: '#f8fafc' }}>
                <Stack spacing={1}>
                  <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
                    <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                      Request Reference
                    </Typography>
                    <Chip size="small" label="Pending approval" color="warning" sx={{ fontWeight: 700 }} />
                  </Stack>
                  <Typography variant="body2" sx={{ fontFamily: 'monospace', fontWeight: 700 }}>
                    {submissionResult.requestId}
                  </Typography>
                  <Divider sx={{ my: 1 }} />
                  <Typography variant="body2">
                    <strong>Product:</strong> {applicationName}
                  </Typography>
                  <Typography variant="body2">
                    <strong>Package:</strong> {pkgName} ({pkgCode})
                  </Typography>
                  <Typography variant="body2">
                    <strong>Billing:</strong> {billingCycle} · {estimatedTotalLabel}
                  </Typography>
                  <Typography variant="body2">
                    <strong>Requested seats:</strong> {requestedSeats}
                  </Typography>
                </Stack>
              </Paper>
              <Typography variant="caption" color="text.secondary">
                An authorized Nexa administrator will review this request. Application entitlement is activated only after approval and any required payment.
              </Typography>
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 3, py: 2 }}>
            <Button onClick={onClose}>Back to Product</Button>
            <Button
              component="a"
              href={resolver.appUrl('dashboard')}
              variant="contained"
              sx={{ bgcolor: '#0d2144', '&:hover': { bgcolor: '#173569' } }}
            >
              Open My Dashboard
            </Button>
          </DialogActions>
        </>
      ) : (
        <Box component="form" onSubmit={handleSubmit}>
          <DialogContent dividers>
            {loadingContext ? (
              <Box sx={{ display: 'flex', justifyContent: 'center', py: 5 }}>
                <CircularProgress />
              </Box>
            ) : (
              <Stack spacing={2.5}>
                {revalidation && !revalidation.eligible && (
                  <Alert severity="error">
                    <strong>Package Unavailable:</strong> {revalidation.message || 'This package is no longer eligible.'}
                  </Alert>
                )}

                {revalidation?.priceChanged && (
                  <Alert severity="warning">
                    <Typography variant="body2" sx={{ fontWeight: 700, mb: 0.5 }}>
                      Pricing Updated on Server
                    </Typography>
                    <Typography variant="body2">{revalidation.message}</Typography>
                    <FormControlLabel
                      sx={{ mt: 1 }}
                      control={
                        <Checkbox
                          checked={priceChangeAcknowledged}
                          onChange={(e) => setPriceChangeAcknowledged(e.target.checked)}
                        />
                      }
                      label="I acknowledge the updated server pricing."
                    />
                  </Alert>
                )}

                {submitError && <Alert severity="error">{submitError}</Alert>}

                {/* Product, Package & Price Summary */}
                <Paper variant="outlined" sx={{ p: 2, bgcolor: '#eef4fc', borderColor: '#d7e3f4' }}>
                  <Typography variant="subtitle2" sx={{ fontWeight: 800, color: '#0d2144', mb: 0.5 }}>
                    {applicationName} — {pkgName} ({pkgCode})
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    Billing cycle: <strong>{billingCycle === 'YEARLY' ? 'Yearly' : 'Monthly'}</strong> · Currency:{' '}
                    <strong>{effectiveCurrency}</strong>
                  </Typography>
                  <Typography variant="body2" sx={{ mt: 0.5, fontWeight: 700, color: '#0d2144' }}>
                    Estimated total: {estimatedTotalLabel}
                  </Typography>
                </Paper>

                {/* Tenant Selector or Create Tenant */}
                <Stack spacing={1.5}>
                  <Stack direction="row" spacing={1}>
                    {authorizedTenants.length > 0 && (
                      <Button
                        size="small"
                        variant={tenantMode === 'existing' ? 'contained' : 'outlined'}
                        onClick={() => setTenantMode('existing')}
                      >
                        Existing Tenant
                      </Button>
                    )}
                    <Button
                      size="small"
                      variant={tenantMode === 'create' ? 'contained' : 'outlined'}
                      onClick={() => setTenantMode('create')}
                    >
                      Create Tenant
                    </Button>
                  </Stack>

                  {tenantMode === 'existing' ? (
                    <TextField
                      select
                      size="small"
                      label="Select Authorized Tenant"
                      value={selectedTenantId}
                      onChange={(e) => setSelectedTenantId(e.target.value)}
                      required
                      fullWidth
                    >
                      {authorizedTenants.map((t) => (
                        <MenuItem key={t.tenantId} value={t.tenantId}>
                          {t.tenantName} ({t.tenantCode} · {t.status})
                        </MenuItem>
                      ))}
                    </TextField>
                  ) : (
                    <Stack spacing={1.5}>
                      {!subscriberId && (
                        <TextField
                          select
                          size="small"
                          label="Subscriber Type"
                          value={subscriberType}
                          onChange={(e) => setSubscriberType(e.target.value as 'ORGANIZATION' | 'INDIVIDUAL')}
                          fullWidth
                        >
                          <MenuItem value="ORGANIZATION">Organization</MenuItem>
                          <MenuItem value="INDIVIDUAL">Individual</MenuItem>
                        </TextField>
                      )}
                      <TextField
                        size="small"
                        label="New Tenant Name"
                        value={newTenantName}
                        onChange={(e) => setNewTenantName(e.target.value)}
                        required
                        fullWidth
                      />
                      <TextField
                        size="small"
                        label="Tenant Code (optional)"
                        value={newTenantCode}
                        onChange={(e) => setNewTenantCode(e.target.value)}
                        fullWidth
                      />
                    </Stack>
                  )}
                </Stack>

                {/* Subscriber / Contact Details & Seats */}
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
                  <TextField
                    size="small"
                    label="Contact Name"
                    value={contactName}
                    onChange={(e) => setContactName(e.target.value)}
                    required
                    fullWidth
                  />
                  <TextField
                    size="small"
                    label="Contact Email"
                    type="email"
                    value={contactEmail}
                    onChange={(e) => setContactEmail(e.target.value)}
                    required
                    fullWidth
                  />
                </Stack>

                <TextField
                  size="small"
                  label="Requested Seats"
                  type="number"
                  value={requestedSeats}
                  onChange={(e) => setRequestedSeats(Math.max(1, Number(e.target.value) || 1))}
                  slotProps={{
                    htmlInput: {
                      min: minSeats,
                      max: maxSeats > 0 ? maxSeats : undefined,
                    },
                  }}
                  helperText={
                    maxSeats > 0
                      ? `Allowed range: ${minSeats} to ${maxSeats} seats`
                      : `Minimum ${minSeats} seat(s)`
                  }
                  required
                  fullWidth
                />

                <TextField
                  size="small"
                  label="Request Notes (optional)"
                  multiline
                  rows={2}
                  value={notes}
                  onChange={(e) => setNotes(e.target.value)}
                  placeholder="Share deployment timeline, billing notes, or onboarding requirements..."
                  fullWidth
                />

                {/* Final Summary & Required Acknowledgements */}
                <Paper variant="outlined" sx={{ p: 2 }}>
                  <Typography variant="caption" sx={{ fontWeight: 700, display: 'block', mb: 0.75 }}>
                    FINAL REQUEST SUMMARY
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    {applicationName} · {pkgName} · {billingCycle} · {requestedSeats} seat(s) · {estimatedTotalLabel}
                  </Typography>
                  <FormControlLabel
                    sx={{ mt: 1 }}
                    control={
                      <Checkbox
                        checked={termsAccepted}
                        onChange={(e) => setTermsAccepted(e.target.checked)}
                        required
                      />
                    }
                    label={
                      <Typography variant="caption">
                        I understand this request requires Nexa administrator approval (and any applicable payment) before entitlement activation, and subscriber status does not grant application-admin permissions.
                      </Typography>
                    }
                  />
                </Paper>
              </Stack>
            )}
          </DialogContent>
          <DialogActions sx={{ px: 3, py: 2 }}>
            <Button onClick={onClose} disabled={submitting}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="contained"
              disabled={
                loadingContext ||
                submitting ||
                Boolean(revalidation && !revalidation.eligible) ||
                Boolean(revalidation?.priceChanged && !priceChangeAcknowledged) ||
                !termsAccepted
              }
              sx={{ bgcolor: '#0d2144', '&:hover': { bgcolor: '#173569' } }}
            >
              {submitting ? 'Submitting...' : 'Submit Subscription Request'}
            </Button>
          </DialogActions>
        </Box>
      )}
    </Dialog>
  );
}
