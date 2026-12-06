import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApplicationDetailPage } from './ApplicationDetailPage';

const createFeature = vi.hoisted(() => vi.fn());
const useFeatureSuggestionsMock = vi.hoisted(() => vi.fn());

vi.mock('@mui/icons-material', () => ({
  Add: () => null,
  ArrowBack: () => null,
  Publish: () => null,
  RestartAlt: () => null,
  Delete: () => null,
}));
vi.mock('react-router-dom', () => ({
  useNavigate: () => vi.fn(),
  useParams: () => ({ id: 'app-1' }),
}));
vi.mock('./hooks/useApplications', () => ({
  useApplications: () => ({
    data: [{ id: 'app-1', code: 'NEX-PRJ-00001', name: 'Atlas', status: 'ACTIVE', ownerId: 'owner-1' }],
  }),
}));
vi.mock('../releases/useReleases', () => ({
  useReleases: () => ({ data: [], isLoading: false }),
  useCreateRelease: () => ({ mutateAsync: vi.fn(), isPending: false }),
  usePublishRelease: () => ({ mutate: vi.fn() }),
  useRollbackRelease: () => ({ mutate: vi.fn() }),
}));
vi.mock('../features/useFeatures', () => ({
  useFeatures: () => ({
    data: {
      features: [
        {
          id: 'feat-1',
          applicationId: 'app-1',
          featureCode: 'BOOL-0001',
          featureName: 'Single Sign-On',
          description: 'SAML SSO',
          category: 'CORE',
          featureType: 'BOOLEAN',
          displayOrder: 1,
          isPubliclyVisible: true,
          isAvailableForSubscription: true,
          isIndependentlySellable: false,
          isOptionalAddon: false,
          isActive: true,
          status: 'ACTIVE',
        },
      ],
      categories: [],
    },
    isLoading: false,
  }),
  useFeatureSuggestions: (...args: unknown[]) => useFeatureSuggestionsMock(...args),
  useCreateFeature: () => ({ mutateAsync: createFeature, isPending: false }),
  useCreateFeatureCategory: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useRetireFeature: () => ({ mutate: vi.fn() }),
}));
vi.mock('../packages/PackagesPanel', () => ({ PackagesPanel: () => null }));

afterEach(cleanup);
beforeEach(() => {
  createFeature.mockReset();
  createFeature.mockResolvedValue({ id: 'feat-2', featureCode: 'FEAT-0001', featureName: 'AI-Powered Smart Chat' });
  useFeatureSuggestionsMock.mockReset();
  useFeatureSuggestionsMock.mockImplementation((_appId: string, featureType: string) => {
    if (featureType === 'FEATURE') {
      return {
        data: [
          {
            featureName: 'AI-Powered Smart Chat',
            description: 'Conversational AI assistant',
            featureType: 'FEATURE',
            category: 'CORE',
          },
          {
            featureName: 'Document Management & RAG Search',
            description: 'Search indexed documents',
            featureType: 'FEATURE',
            category: 'CORE',
          },
        ],
        isFetching: false,
      };
    }
    return { data: [], isFetching: false };
  });
});

describe('ApplicationDetailPage new feature dialog', () => {
  it('auto-generates feature code from feature type and lists matching feature names to select', async () => {
    render(<ApplicationDetailPage />);
    fireEvent.click(screen.getByRole('tab', { name: 'Features' }));
    fireEvent.click(screen.getByRole('button', { name: 'New feature' }));

    const dialog = screen.getByRole('dialog');
    const codeInput = within(dialog).getByLabelText('Feature code') as HTMLInputElement;
    expect(codeInput.value).toBe('BOOL-0002');
    expect(codeInput).toHaveAttribute('readonly');

    // Switch feature type to FEATURE
    fireEvent.mouseDown(within(dialog).getByLabelText('Feature type'));
    fireEvent.click(await screen.findByRole('option', { name: 'FEATURE' }));

    expect((within(dialog).getByLabelText('Feature code') as HTMLInputElement).value).toBe('FEAT-0001');
    expect(useFeatureSuggestionsMock).toHaveBeenCalledWith('app-1', 'FEATURE', true);

    // Open Feature name suggestions list and select an existing FEATURE name
    fireEvent.click(within(dialog).getByRole('button', { name: 'Open' }));

    const option = await screen.findByRole('option', { name: 'AI-Powered Smart Chat' });
    fireEvent.click(option);

    expect((within(dialog).getByLabelText(/Feature name/i) as HTMLInputElement).value).toBe('AI-Powered Smart Chat');
    expect((within(dialog).getByLabelText('Description') as HTMLInputElement).value).toBe('Conversational AI assistant');

    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(createFeature).toHaveBeenCalledWith(expect.objectContaining({
      featureCode: 'FEAT-0001',
      featureName: 'AI-Powered Smart Chat',
      featureType: 'FEATURE',
      description: 'Conversational AI assistant',
    })));
  });

  it('allows typing a brand-new feature name while keeping auto-generated code', async () => {
    render(<ApplicationDetailPage />);
    fireEvent.click(screen.getByRole('tab', { name: 'Features' }));
    fireEvent.click(screen.getByRole('button', { name: 'New feature' }));

    const dialog = screen.getByRole('dialog');
    fireEvent.mouseDown(within(dialog).getByLabelText('Feature type'));
    fireEvent.click(await screen.findByRole('option', { name: 'MODULE' }));

    expect((within(dialog).getByLabelText('Feature code') as HTMLInputElement).value).toBe('MOD-0001');

    fireEvent.change(within(dialog).getByLabelText(/Feature name/i), { target: { value: 'Billing Engine' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(createFeature).toHaveBeenCalledWith(expect.objectContaining({
      featureCode: 'MOD-0001',
      featureName: 'Billing Engine',
      featureType: 'MODULE',
    })));
  });
});
