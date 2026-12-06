import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApplicationsPage } from './ApplicationsPage';

const update = vi.hoisted(() => vi.fn());
const searchEligible = vi.hoisted(() => vi.fn());
const currentUsers = vi.hoisted(() => ({
  rows: [
    { id: 'row-1', applicationId: 'app-1', nexaAuthUserId: 'user-1', email: 'one@nexa.test', displayName: 'User One' },
    { id: 'row-2', applicationId: 'app-1', nexaAuthUserId: 'user-2', email: 'two@nexa.test', displayName: 'User Two' },
  ],
}));

vi.mock('react-router-dom', () => ({ useNavigate: () => vi.fn() }));
vi.mock('./hooks/useApplications', () => ({
  useApplications: () => ({
    data: [{ id: 'app-1', code: 'APP-1', name: 'Application', status: 'DRAFT', publicationStatus: 'DRAFT', isPubliclyVisible: false, ownerId: 'owner-1' }],
    isLoading: false,
    isError: false,
  }),
  useApplicationUsers: () => ({ data: currentUsers.rows, isLoading: false, isError: false }),
  useApplicationUserSearch: () => searchEligible,
  useCreateApplication: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useUpdateApplication: () => ({ mutateAsync: update, isPending: false }),
}));
vi.mock('../lookups/useLookups', () => ({ useLookup: () => ({ data: { values: [] }, isError: false }) }));
vi.mock('../users/UserSelector', () => ({
  UserSelector: (props: {
    mode: string;
    value: string[];
    onChange: (value: string[]) => void;
    resolveMissingUsers?: boolean;
    allowEmptySearch?: boolean;
    searchScopeKey?: string;
  }) => props.mode === 'multiple' ? (
    <div>
      <output data-testid="application-users">{props.value.join(',')}</output>
      <output data-testid="selector-config">{`${props.searchScopeKey}|${String(props.resolveMissingUsers)}|${String(props.allowEmptySearch)}`}</output>
      <button type="button" onClick={() => props.onChange([...props.value, 'user-3'])}>Select another user</button>
      <button type="button" onClick={() => props.onChange(['user-2'])}>Remove first user</button>
    </div>
  ) : null,
}));

afterEach(cleanup);
beforeEach(() => {
  update.mockReset();
  searchEligible.mockReset();
  currentUsers.rows = [
    { id: 'row-1', applicationId: 'app-1', nexaAuthUserId: 'user-1', email: 'one@nexa.test', displayName: 'User One' },
    { id: 'row-2', applicationId: 'app-1', nexaAuthUserId: 'user-2', email: 'two@nexa.test', displayName: 'User Two' },
  ];
});

describe('application edit users', () => {
  it('loads scoped existing users, saves changes atomically, and shows persisted selection on reopen', async () => {
    update.mockImplementation(async (payload: { name: string; userIds?: string[] }) => {
      currentUsers.rows = (payload.userIds ?? []).map((userId, index) => ({
        id: `row-${index}`,
        applicationId: 'app-1',
        nexaAuthUserId: userId,
        email: `${userId}@nexa.test`,
        displayName: userId,
      }));
      return { id: 'app-1', code: 'APP-1', name: payload.name, status: 'DRAFT', ownerId: 'owner-1' };
    });

    render(<ApplicationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Edit application' }));

    await waitFor(() => expect(screen.getByTestId('application-users')).toHaveTextContent('user-1,user-2'));
    expect(screen.getByTestId('selector-config')).toHaveTextContent('application:app-1|false|true');

    fireEvent.click(screen.getByRole('button', { name: 'Select another user' }));
    expect(screen.getByRole('button', { name: 'Save changes' })).not.toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'Save changes' }));

    await waitFor(() => expect(update).toHaveBeenCalledWith(expect.objectContaining({
      name: 'Application',
      userIds: ['user-1', 'user-2', 'user-3'],
    })));

    // Reopen edit dialog and verify persisted users are loaded
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Edit application' }));
    await waitFor(() => expect(screen.getByTestId('application-users')).toHaveTextContent('user-1,user-2,user-3'));
  });

  it('displays backend authorization error when an unauthorized user ID is rejected', async () => {
    update.mockRejectedValue({
      response: {
        data: {
          error: { message: 'One or more selected users are outside your permitted scope for this application.' },
        },
      },
    });

    render(<ApplicationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'Edit application' }));
    fireEvent.click(screen.getByRole('button', { name: 'Select another user' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save changes' }));

    await screen.findByText('One or more selected users are outside your permitted scope for this application.');
    expect(screen.getByRole('dialog')).toBeInTheDocument();
  });
});
