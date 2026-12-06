import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PackagesPanel } from './PackagesPanel';

const createPackage = vi.hoisted(() => vi.fn());
const updatePackage = vi.hoisted(() => vi.fn());

vi.mock('@mui/icons-material', () => ({
  Add: () => null,
  Publish: () => null,
}));
vi.mock('../lookups/useLookups', () => ({
  useLookup: (categoryCode: string) => ({
    data: categoryCode === 'PACKAGE_TIER'
      ? {
          code: 'PACKAGE_TIER',
          values: [
            { id: 'pt-1', code: 'BASIC', displayName: 'Basic', sortOrder: 10, isActive: true },
            { id: 'pt-2', code: 'ADVANCED', displayName: 'Advanced', sortOrder: 20, isActive: true },
            { id: 'pt-3', code: 'CUSTOM', displayName: 'Custom', sortOrder: 50, isActive: true },
          ],
        }
      : { code: categoryCode, values: [] },
    isError: false,
  }),
}));
vi.mock('./usePackages', () => ({
  usePackages: () => ({
    data: [
      {
        id: 'pkg-legacy',
        applicationId: 'app-auth',
        packageCode: 'BASIC-TIER',
        packageName: 'Legacy Basic',
        tier: 'BASIC',
        status: 'ACTIVE',
        publicationStatus: 'DRAFT',
        displayOrder: 1,
        isHighlighted: false,
        minimumUsers: 1,
        maximumUsers: 10,
        trialDays: 0,
        monthlyPrice: 10,
        annualPrice: 100,
        currency: 'USD',
        billingCycle: 'MONTHLY',
        pricingModel: 'FLAT_RATE',
      },
      {
        id: 'pkg-auto-1',
        applicationId: 'app-auth',
        packageCode: 'PKG_AUTH_BSC_0001',
        packageName: 'Basic One',
        tier: 'BASIC',
        status: 'ACTIVE',
        publicationStatus: 'DRAFT',
        displayOrder: 2,
        isHighlighted: false,
        minimumUsers: 1,
        maximumUsers: 20,
        trialDays: 0,
        monthlyPrice: 25,
        annualPrice: 250,
        currency: 'USD',
        billingCycle: 'MONTHLY',
        pricingModel: 'FLAT_RATE',
      },
    ],
    isError: false,
  }),
  usePublicPricing: () => ({ data: null }),
  useCreatePackage: () => ({ mutateAsync: createPackage, isPending: false }),
  useUpdatePackage: () => ({ mutateAsync: updatePackage, isPending: false }),
  usePublishPackages: () => ({ mutate: vi.fn(), isPending: false, isError: false }),
}));

afterEach(cleanup);
beforeEach(() => {
  createPackage.mockReset();
  updatePackage.mockReset();
  createPackage.mockResolvedValue({ id: 'pkg-new', packageCode: 'PKG_AUTH_ADV_0001' });
  updatePackage.mockResolvedValue({ id: 'pkg-legacy', packageCode: 'BASIC-TIER' });
});

describe('PackagesPanel automatic package code generation', () => {
  it('loads package types from lookup, previews read-only package code, and delegates generation to backend', async () => {
    render(<PackagesPanel applicationId="app-auth" applicationCode="AUTH" />);
    fireEvent.click(screen.getByRole('button', { name: 'New package' }));

    const dialog = screen.getByRole('dialog');
    const codeInput = within(dialog).getByLabelText('Package code') as HTMLInputElement;
    expect(codeInput).toHaveAttribute('readonly');
    expect(codeInput.value).toBe('PKG_AUTH_BSC_0002');

    // Switch package type to Advanced from lookup
    fireEvent.mouseDown(within(dialog).getByLabelText(/Package type/i));
    fireEvent.click(await screen.findByRole('option', { name: 'Advanced' }));

    expect((within(dialog).getByLabelText('Package code') as HTMLInputElement).value).toBe('PKG_AUTH_ADV_0001');

    fireEvent.change(within(dialog).getByLabelText(/Package name/i), { target: { value: 'Advanced Plan' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(createPackage).toHaveBeenCalledTimes(1));
    const submitted = createPackage.mock.calls[0][0];
    expect(submitted.packageName).toBe('Advanced Plan');
    expect(submitted.tier).toBe('ADVANCED');
    expect(submitted).not.toHaveProperty('packageCode');
  });

  it('displays existing package code as read-only and immutable when editing', async () => {
    render(<PackagesPanel applicationId="app-auth" applicationCode="AUTH" />);
    const editButtons = screen.getAllByRole('button', { name: 'Edit package' });
    fireEvent.click(editButtons[0]);

    const dialog = screen.getByRole('dialog');
    const codeInput = within(dialog).getByLabelText('Package code') as HTMLInputElement;
    expect(codeInput).toHaveAttribute('readonly');
    expect(codeInput.value).toBe('BASIC-TIER');

    fireEvent.change(within(dialog).getByLabelText(/Package name/i), { target: { value: 'Legacy Basic Updated' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(updatePackage).toHaveBeenCalledWith({
      packageId: 'pkg-legacy',
      request: expect.objectContaining({
        packageName: 'Legacy Basic Updated',
      }),
    }));
    expect(updatePackage.mock.calls[0][0].request).not.toHaveProperty('packageCode');
  });
});
