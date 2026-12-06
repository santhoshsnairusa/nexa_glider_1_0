import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApplicationDetailPage } from './ApplicationDetailPage';

const createRelease = vi.hoisted(() => vi.fn());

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
  useCreateRelease: () => ({ mutateAsync: createRelease, isPending: false }),
  usePublishRelease: () => ({ mutate: vi.fn() }),
  useRollbackRelease: () => ({ mutate: vi.fn() }),
}));
vi.mock('../features/useFeatures', () => ({
  useFeatures: () => ({ data: { features: [], categories: [] }, isLoading: false }),
  useFeatureSuggestions: () => ({ data: [], isFetching: false }),
  useCreateFeature: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useCreateFeatureCategory: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useRetireFeature: () => ({ mutate: vi.fn() }),
}));
vi.mock('../packages/PackagesPanel', () => ({ PackagesPanel: () => null }));

afterEach(cleanup);
beforeEach(() => {
  createRelease.mockReset();
  createRelease.mockResolvedValue({ id: 'rel-1', version: '1.0.0', status: 'PLANNED' });
});

describe('ApplicationDetailPage new release dialog', () => {
  it('shrinks planned release date/time labels and defaults omitted time to 00:00:00', async () => {
    render(<ApplicationDetailPage />);
    fireEvent.click(screen.getByRole('button', { name: 'New release' }));

    const dialog = screen.getByRole('dialog');
    const dateLabel = dialog.querySelector('label[data-shrink="true"]');
    expect(dateLabel).not.toBeNull();

    const dateInput = within(dialog).getByLabelText('Planned release date');
    const timeInput = within(dialog).getByLabelText('Planned release time');
    expect(timeInput).toBeDisabled();

    fireEvent.change(within(dialog).getByLabelText(/Semantic version/i), { target: { value: '1.2.0' } });
    fireEvent.change(dateInput, { target: { value: '2026-12-20' } });
    expect(timeInput).not.toBeDisabled();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(createRelease).toHaveBeenCalledWith(expect.objectContaining({
      version: '1.2.0',
      plannedReleaseDate: new Date('2026-12-20T00:00:00').toISOString(),
    })));
  });

  it('uses explicit planned release time when provided', async () => {
    render(<ApplicationDetailPage />);
    fireEvent.click(screen.getByRole('button', { name: 'New release' }));

    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Semantic version/i), { target: { value: '1.3.0' } });
    fireEvent.change(within(dialog).getByLabelText('Planned release date'), { target: { value: '2026-12-20' } });
    fireEvent.change(within(dialog).getByLabelText('Planned release time'), { target: { value: '15:45' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }));

    await waitFor(() => expect(createRelease).toHaveBeenCalledWith(expect.objectContaining({
      version: '1.3.0',
      plannedReleaseDate: new Date('2026-12-20T15:45:00').toISOString(),
    })));
  });
});
