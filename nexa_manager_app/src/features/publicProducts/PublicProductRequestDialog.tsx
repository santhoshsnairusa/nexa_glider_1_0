import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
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
  ToggleButton,
  ToggleButtonGroup,
  Typography,
} from '@mui/material';
import { PUBLIC_PRODUCT_ENDPOINTS } from '../../core/publicProducts/publicProductEndpoints';
import type { PublicProductUrlResolver } from '../../core/publicProducts/urlResolver';
import {
  formatMoney,
  type BillingCycle,
  type ComputedPackagePricing,
} from './pricingCalculations';
import type { SupportedAuthBrand } from './pricingTheme';
import type {
  EmailLookupResponseDto,
  IPublicProductApiService,
  PackageRevalidationResponseDto,
  PublicSalesRequestConfirmationDto,
  VerifiedCustomerContextDto,
} from './publicProductApiService';
import type { PublicPricingPackageDto } from './publicProductTypes';

export interface PublicProductRequestDialogProps {
  open: boolean;
  onClose: () => void;
  applicationId: string;
  applicationName: string;
  selectedPackage: PublicPricingPackageDto;
  computedPricing: ComputedPackagePricing;
  billingCycle: BillingCycle;
  source: 'PUBLIC_CATALOG' | 'EMBEDDED_IFRAME' | 'HOST_EMBED';
  authBrandKey: SupportedAuthBrand;
  apiService: IPublicProductApiService;
  resolver: PublicProductUrlResolver;
  onNavigate?: (url: string) => void;
}

function createIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `srq-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
}

function formatProviderLabel(provider: string): string {
  switch (provider.toLowerCase()) {
    case 'google':
      return 'Continue with Google';
    case 'microsoft-entra-id':
      return 'Continue with Microsoft';
    case 'linkedin':
      return 'Continue with LinkedIn';
    default:
      return `Continue with ${provider}`;
  }
}

export function PublicProductRequestDialog({
  open,
  onClose,
  applicationId,
  applicationName,
  selectedPackage,
  computedPricing,
  billingCycle,
  source,
  authBrandKey,
  apiService,
  resolver,
  onNavigate,
}: PublicProductRequestDialogProps) {
  const pkgCode = selectedPackage.code || selectedPackage.packageCode || selectedPackage.id;
  const pkgName = selectedPackage.name || selectedPackage.packageName || pkgCode;
  const initialSeats = Math.max(1, selectedPackage.minimumUsers ?? selectedPackage.minimumSeats ?? 1);

  const idempotencyKeyRef = useRef<string>(createIdempotencyKey());
  const [loadingInit, setLoadingInit] = useState(true);
  const [revalidation, setRevalidation] = useState<PackageRevalidationResponseDto | null>(null);
  const [priceChangeAcknowledged, setPriceChangeAcknowledged] = useState(false);

  const [customerMode, setCustomerMode] = useState<'NEW_CUSTOMER' | 'EXISTING_CUSTOMER'>('NEW_CUSTOMER');
  const [accountType, setAccountType] = useState<'BUSINESS' | 'INDIVIDUAL'>('BUSINESS');

  // Existing-customer NexaAuth verification state
  const [lookupEmail, setLookupEmail] = useState('');
  const [lookupLoading, setLookupLoading] = useState(false);
  const [lookupResult, setLookupResult] = useState<EmailLookupResponseDto | null>(null);
  const [authPassword, setAuthPassword] = useState('');
  const [authLoading, setAuthLoading] = useState(false);
  const [authError, setAuthError] = useState<string | null>(null);
  const [verifiedCustomer, setVerifiedCustomer] = useState<VerifiedCustomerContextDto | null>(null);
  const [selectedTenantId, setSelectedTenantId] = useState('');

  // Form fields
  const [businessName, setBusinessName] = useState('');
  const [contactName, setContactName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [contactDetails, setContactDetails] = useState('');
  const [requestedSeats, setRequestedSeats] = useState<number>(initialSeats);
  const [notes, setNotes] = useState('');

  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [confirmation, setConfirmation] = useState<PublicSalesRequestConfirmationDto | null>(null);

  const applyVerifiedContext = (ctx: VerifiedCustomerContextDto) => {
    setVerifiedCustomer(ctx);
    setContactEmail(ctx.email);
    setContactName(ctx.displayName || '');
    if (ctx.organizationName) setBusinessName(ctx.organizationName);
    if (ctx.organizations.length > 0) {
      setSelectedTenantId(ctx.organizations[0].tenantId);
      if (!ctx.organizationName) setBusinessName(ctx.organizations[0].tenantName);
      setAccountType('BUSINESS');
    } else if (ctx.subscriberType === 'INDIVIDUAL') {
      setAccountType('INDIVIDUAL');
    }
  };

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    idempotencyKeyRef.current = createIdempotencyKey();

    const load = async () => {
      setLoadingInit(true);
      setSubmitError(null);
      setConfirmation(null);
      setPriceChangeAcknowledged(false);
      setRequestedSeats(initialSeats);
      setLookupResult(null);
      setAuthError(null);
      setAuthPassword('');

      try {
        const reval = await apiService.revalidatePublicPackage(
          {
            applicationId,
            packageId: selectedPackage.id,
            billingCycle,
            requestedSeats: initialSeats,
            expectedPrice: computedPricing.effectivePrice,
            expectedCurrency: computedPricing.currency,
          },
          controller.signal,
        );
        if (controller.signal.aborted) return;
        setRevalidation(reval);

        if (apiService.isAuthenticated()) {
          try {
            const ctx = await apiService.getVerifiedCustomerContext(controller.signal);
            if (!controller.signal.aborted && ctx) {
              setCustomerMode('EXISTING_CUSTOMER');
              applyVerifiedContext(ctx);
            }
          } catch {
            // Session expired or unavailable; remain anonymous
          }
        }
      } catch (err: unknown) {
        if (!controller.signal.aborted) {
          setSubmitError(err instanceof Error ? err.message : 'Unable to validate package pricing.');
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoadingInit(false);
        }
      }
    };

    void load();
    return () => controller.abort();
  }, [apiService, applicationId, billingCycle, computedPricing.currency, computedPricing.effectivePrice, initialSeats, open, selectedPackage.id]);

  const effectivePrice = revalidation?.currentPrice ?? computedPricing.effectivePrice;
  const effectiveCurrency = revalidation?.currency ?? computedPricing.currency;
  const minSeats = revalidation?.minimumSeats ?? initialSeats;
  const maxSeats = revalidation?.maximumUsers ?? (selectedPackage.maximumUsers ?? 0);
  const isPerUser =
    (revalidation?.pricingModel ?? selectedPackage.pricingModel)?.trim().toUpperCase() === 'PER_USER';

  const estimatedTotalLabel = useMemo(() => {
    if (effectivePrice === null || effectivePrice === undefined) return 'Custom quote';
    if (effectivePrice === 0) return 'Free';
    const multiplier = isPerUser ? Math.max(1, requestedSeats) : 1;
    return `${formatMoney(effectivePrice * multiplier, effectiveCurrency)} (${billingCycle === 'YEARLY' ? 'billed yearly' : 'billed monthly'})`;
  }, [billingCycle, effectiveCurrency, effectivePrice, isPerUser, requestedSeats]);

  const handleLookupEmail = async () => {
    setAuthError(null);
    setLookupResult(null);
    if (!lookupEmail.trim() || !lookupEmail.includes('@')) {
      setAuthError('Please enter a valid email address.');
      return;
    }
    setLookupLoading(true);
    try {
      const result = await apiService.lookupCustomerEmail(lookupEmail.trim());
      setLookupResult(result);
      if (!result.found) {
        setContactEmail(lookupEmail.trim());
      }
    } catch (err: unknown) {
      setAuthError(err instanceof Error ? err.message : 'Unable to verify email. Please try again later.');
    } finally {
      setLookupLoading(false);
    }
  };

  const handlePasswordSignIn = async () => {
    setAuthError(null);
    if (!lookupEmail.trim() || !authPassword) {
      setAuthError('Enter your email and password to sign in.');
      return;
    }
    setAuthLoading(true);
    try {
      await apiService.signInWithPassword(lookupEmail.trim(), authPassword);
      setAuthPassword('');
      const ctx = await apiService.getVerifiedCustomerContext();
      applyVerifiedContext(ctx);
      setLookupResult(null);
    } catch (err: unknown) {
      setAuthError(err instanceof Error ? err.message : 'Sign-in failed. Check your credentials and try again.');
    } finally {
      setAuthLoading(false);
    }
  };

  const handleProviderSignIn = (provider: string) => {
    const challengeUrl = resolver.apiUrl(PUBLIC_PRODUCT_ENDPOINTS.externalProviderChallenge(provider), {
      applicationCode: 'NEX-APPS-MANAGER',
      brand: authBrandKey,
    });
    if (onNavigate) {
      onNavigate(challengeUrl);
    } else if (typeof window !== 'undefined') {
      window.location.assign(challengeUrl);
    }
  };

  const handleContinueAsNewCustomer = () => {
    setCustomerMode('NEW_CUSTOMER');
    if (lookupEmail.trim()) {
      setContactEmail(lookupEmail.trim());
    }
    setLookupResult(null);
    setAuthError(null);
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (submitting || confirmation) return;

    setSubmitError(null);

    if (revalidation && !revalidation.eligible) {
      setSubmitError(revalidation.message || 'This package is no longer eligible.');
      return;
    }

    if (revalidation?.priceChanged && !priceChangeAcknowledged) {
      setSubmitError('Pricing changed on the server. Please confirm the updated pricing before submitting.');
      return;
    }

    if (accountType === 'BUSINESS' && !businessName.trim()) {
      setSubmitError('Business name is required for business requests.');
      return;
    }

    if (accountType === 'INDIVIDUAL' && !contactName.trim()) {
      setSubmitError('Full name is required for individual requests.');
      return;
    }

    if (!contactEmail.trim() || !contactEmail.includes('@')) {
      setSubmitError('A valid email address is required.');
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
      const result = await apiService.submitPublicSalesRequest({
        applicationId,
        packageId: selectedPackage.id,
        billingCycle,
        requestedSeats,
        expectedPrice: effectivePrice,
        expectedCurrency: effectiveCurrency,
        customerMode,
        accountType,
        businessName: accountType === 'BUSINESS' ? businessName.trim() : undefined,
        contactName: contactName.trim() || undefined,
        contactEmail: contactEmail.trim(),
        contactPhone: contactPhone.trim() || undefined,
        contactDetails: contactDetails.trim() || undefined,
        notes: notes.trim() || undefined,
        source,
        selectedTenantId: verifiedCustomer && selectedTenantId ? selectedTenantId : undefined,
        idempotencyKey: idempotencyKeyRef.current,
      });

      setConfirmation(result);
    } catch (err: unknown) {
      setSubmitError(err instanceof Error ? err.message : 'Unable to submit product request.');
    } finally {
      setSubmitting(false);
    }
  };

  const existingNeedsAuth = customerMode === 'EXISTING_CUSTOMER' && !verifiedCustomer;

  return (
    <Dialog
      open={open}
      onClose={submitting ? undefined : onClose}
      fullWidth
      maxWidth="sm"
      aria-labelledby="public-product-request-title"
    >
      <DialogTitle
        id="public-product-request-title"
        sx={{
          fontWeight: 800,
          color: 'var(--nexa-pricing-navy, #0d2144)',
          fontFamily: 'var(--nexa-pricing-heading-font, inherit)',
        }}
      >
        {computedPricing.ctaLabel}: {applicationName}
      </DialogTitle>

      {confirmation ? (
        <>
          <DialogContent dividers>
            <Stack spacing={2.5}>
              <Alert severity="success">
                Your product request has been received. Our team will review your request and follow up directly.
              </Alert>
              <Paper variant="outlined" sx={{ p: 2.5, bgcolor: '#f8fafc' }}>
                <Stack spacing={1}>
                  <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center' }}>
                    <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                      Request Number
                    </Typography>
                    <Chip size="small" label={confirmation.status} color="primary" sx={{ fontWeight: 700 }} />
                  </Stack>
                  <Typography variant="h6" sx={{ fontFamily: 'monospace', fontWeight: 800 }}>
                    {confirmation.requestNumber}
                  </Typography>
                  <Divider sx={{ my: 0.75 }} />
                  <Typography variant="body2">
                    <strong>Product:</strong> {confirmation.applicationName}
                  </Typography>
                  <Typography variant="body2">
                    <strong>Package:</strong> {confirmation.packageName} ({pkgCode})
                  </Typography>
                  <Typography variant="body2">
                    <strong>Billing:</strong> {confirmation.billingCycle} · {confirmation.requestedSeats} seat(s) · {estimatedTotalLabel}
                  </Typography>
                </Stack>
              </Paper>
              <Typography variant="caption" color="text.secondary">
                Submitting a request does not automatically create an account, tenant, subscription, or product access.
              </Typography>
            </Stack>
          </DialogContent>
          <DialogActions sx={{ px: 3, py: 2 }}>
            <Button
              onClick={onClose}
              variant="contained"
              sx={{
                bgcolor: 'var(--nexa-pricing-button-bg, #0d2144)',
                color: 'var(--nexa-pricing-button-text, #ffffff)',
                borderRadius: 'var(--nexa-pricing-button-radius, 10px)',
                '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover, #173569)' },
              }}
            >
              Done
            </Button>
          </DialogActions>
        </>
      ) : (
        <Box component="form" onSubmit={handleSubmit}>
          <DialogContent dividers>
            {loadingInit ? (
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

                {/* Preserved Product, Package & Billing Summary */}
                <Paper
                  variant="outlined"
                  sx={{
                    p: 2,
                    bgcolor: 'var(--nexa-pricing-bg, #eef4fc)',
                    borderColor: 'var(--nexa-pricing-border, #d7e3f4)',
                  }}
                >
                  <Typography variant="subtitle2" sx={{ fontWeight: 800, color: 'var(--nexa-pricing-navy, #0d2144)' }}>
                    {applicationName} — {pkgName} ({pkgCode})
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    Billing: <strong>{billingCycle === 'YEARLY' ? 'Yearly' : 'Monthly'}</strong> · {estimatedTotalLabel}
                  </Typography>
                </Paper>

                {/* New Customer vs Existing Customer */}
                <Box>
                  <Typography variant="caption" sx={{ fontWeight: 700, display: 'block', mb: 0.75 }}>
                    CUSTOMER STATUS
                  </Typography>
                  <ToggleButtonGroup
                    exclusive
                    fullWidth
                    size="small"
                    value={customerMode}
                    onChange={(_e, next: 'NEW_CUSTOMER' | 'EXISTING_CUSTOMER' | null) => {
                      if (next) {
                        setCustomerMode(next);
                        setAuthError(null);
                      }
                    }}
                    aria-label="Customer status"
                  >
                    <ToggleButton value="NEW_CUSTOMER">New Customer</ToggleButton>
                    <ToggleButton value="EXISTING_CUSTOMER">Existing Customer</ToggleButton>
                  </ToggleButtonGroup>
                </Box>

                {/* Existing Customer Email Verification & Sign-In */}
                {existingNeedsAuth ? (
                  <Paper variant="outlined" sx={{ p: 2.5 }}>
                    <Stack spacing={2}>
                      <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                        Verify your Nexa account
                      </Typography>
                      {authError && <Alert severity="error">{authError}</Alert>}

                      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
                        <TextField
                          size="small"
                          label="Account Email"
                          type="email"
                          value={lookupEmail}
                          onChange={(e) => setLookupEmail(e.target.value)}
                          fullWidth
                        />
                        <Button
                          variant="contained"
                          onClick={handleLookupEmail}
                          disabled={lookupLoading}
                          sx={{
                            minWidth: 130,
                            bgcolor: 'var(--nexa-pricing-button-bg, #0d2144)',
                            color: 'var(--nexa-pricing-button-text, #ffffff)',
                            '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover, #173569)' },
                          }}
                        >
                          {lookupLoading ? 'Checking...' : 'Verify Email'}
                        </Button>
                      </Stack>

                      {lookupResult && !lookupResult.found && (
                        <Alert
                          severity="info"
                          action={
                            <Button size="small" onClick={handleContinueAsNewCustomer}>
                              Continue as New Customer
                            </Button>
                          }
                        >
                          {lookupResult.message || 'Email not found. Check your email or continue as a new customer.'}
                        </Alert>
                      )}

                      {lookupResult?.found && (
                        <Stack spacing={1.5}>
                          <Alert severity="success">
                            Account found. Sign in to load your verified customer details and authorized organizations.
                          </Alert>
                          {lookupResult.hasPassword && (
                            <Stack spacing={1.5}>
                              <TextField
                                size="small"
                                label="Password"
                                type="password"
                                value={authPassword}
                                onChange={(e) => setAuthPassword(e.target.value)}
                                autoComplete="current-password"
                                fullWidth
                              />
                              <Button
                                variant="contained"
                                onClick={handlePasswordSignIn}
                                disabled={authLoading}
                                sx={{
                                  bgcolor: 'var(--nexa-pricing-button-bg, #0d2144)',
                                  color: 'var(--nexa-pricing-button-text, #ffffff)',
                                  '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover, #173569)' },
                                }}
                              >
                                {authLoading ? 'Signing in...' : 'Sign In & Continue'}
                              </Button>
                            </Stack>
                          )}
                          {lookupResult.providers.length > 0 && (
                            <Stack spacing={1}>
                              {lookupResult.hasPassword && <Divider>or</Divider>}
                              {lookupResult.providers.map((provider) => (
                                <Button
                                  key={provider}
                                  variant="outlined"
                                  onClick={() => handleProviderSignIn(provider)}
                                  fullWidth
                                >
                                  {formatProviderLabel(provider)}
                                </Button>
                              ))}
                            </Stack>
                          )}
                        </Stack>
                      )}
                    </Stack>
                  </Paper>
                ) : (
                  <>
                    {verifiedCustomer && (
                      <Alert severity={verifiedCustomer.isExistingCustomer ? 'success' : 'info'}>
                        {verifiedCustomer.isExistingCustomer
                          ? `Signed in as ${verifiedCustomer.displayName} (${verifiedCustomer.email}). Verified customer profile loaded.`
                          : `Signed in as ${verifiedCustomer.displayName} (${verifiedCustomer.email}). No existing customer organization was found yet — your request will be recorded as a prospect for sales review.`}
                      </Alert>
                    )}

                    {/* Business vs Individual */}
                    <Box>
                      <Typography variant="caption" sx={{ fontWeight: 700, display: 'block', mb: 0.75 }}>
                        ACCOUNT TYPE
                      </Typography>
                      <ToggleButtonGroup
                        exclusive
                        fullWidth
                        size="small"
                        value={accountType}
                        onChange={(_e, next: 'BUSINESS' | 'INDIVIDUAL' | null) => {
                          if (next) setAccountType(next);
                        }}
                        aria-label="Account type"
                      >
                        <ToggleButton value="BUSINESS">Business</ToggleButton>
                        <ToggleButton value="INDIVIDUAL">Individual</ToggleButton>
                      </ToggleButtonGroup>
                    </Box>

                    {/* Verified Authorized Organizations Selector (Existing Customer only) */}
                    {verifiedCustomer && verifiedCustomer.organizations.length > 0 && (
                      <TextField
                        select
                        size="small"
                        label="Authorized Organization"
                        value={selectedTenantId}
                        onChange={(e) => {
                          const tid = e.target.value;
                          setSelectedTenantId(tid);
                          const matched = verifiedCustomer.organizations.find((o) => o.tenantId === tid);
                          if (matched) setBusinessName(matched.tenantName);
                        }}
                        fullWidth
                      >
                        {verifiedCustomer.organizations.map((org) => (
                          <MenuItem key={org.tenantId} value={org.tenantId}>
                            {org.tenantName} ({org.tenantCode})
                          </MenuItem>
                        ))}
                      </TextField>
                    )}

                    {accountType === 'BUSINESS' ? (
                      <Stack spacing={1.5}>
                        <TextField
                          size="small"
                          label="Business Name"
                          value={businessName}
                          onChange={(e) => setBusinessName(e.target.value)}
                          required
                          fullWidth
                        />
                        <TextField
                          size="small"
                          label="Business Email"
                          type="email"
                          value={contactEmail}
                          onChange={(e) => setContactEmail(e.target.value)}
                          required
                          fullWidth
                        />
                        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}>
                          <TextField
                            size="small"
                            label="Contact Person (optional)"
                            value={contactName}
                            onChange={(e) => setContactName(e.target.value)}
                            fullWidth
                          />
                          <TextField
                            size="small"
                            label="Phone (optional)"
                            value={contactPhone}
                            onChange={(e) => setContactPhone(e.target.value)}
                            fullWidth
                          />
                        </Stack>
                        <TextField
                          size="small"
                          label="Additional Contact Details (optional)"
                          value={contactDetails}
                          onChange={(e) => setContactDetails(e.target.value)}
                          placeholder="Department, preferred contact time, billing contact..."
                          fullWidth
                        />
                      </Stack>
                    ) : (
                      <Stack spacing={1.5}>
                        <TextField
                          size="small"
                          label="Full Name"
                          value={contactName}
                          onChange={(e) => setContactName(e.target.value)}
                          required
                          fullWidth
                        />
                        <TextField
                          size="small"
                          label="Email Address"
                          type="email"
                          value={contactEmail}
                          onChange={(e) => setContactEmail(e.target.value)}
                          required
                          fullWidth
                        />
                        <TextField
                          size="small"
                          label="Phone (optional)"
                          value={contactPhone}
                          onChange={(e) => setContactPhone(e.target.value)}
                          fullWidth
                        />
                      </Stack>
                    )}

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
                      placeholder="Share deployment timeline, questions, or requirements..."
                      fullWidth
                    />
                  </>
                )}
              </Stack>
            )}
          </DialogContent>

          <DialogActions sx={{ px: 3, py: 2 }}>
            <Button onClick={onClose} disabled={submitting}>
              Cancel
            </Button>
            {!existingNeedsAuth && (
              <Button
                type="submit"
                variant="contained"
                disabled={
                  loadingInit ||
                  submitting ||
                  Boolean(revalidation && !revalidation.eligible) ||
                  Boolean(revalidation?.priceChanged && !priceChangeAcknowledged)
                }
                sx={{
                  bgcolor: 'var(--nexa-pricing-button-bg, #0d2144)',
                  color: 'var(--nexa-pricing-button-text, #ffffff)',
                  borderRadius: 'var(--nexa-pricing-button-radius, 10px)',
                  '&:hover': { bgcolor: 'var(--nexa-pricing-button-hover, #173569)' },
                }}
              >
                {submitting ? 'Submitting...' : 'Submit Request'}
              </Button>
            )}
          </DialogActions>
        </Box>
      )}
    </Dialog>
  );
}
