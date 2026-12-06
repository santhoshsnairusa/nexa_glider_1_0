import { useState } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { UserSelector } from './UserSelector';

const directory = vi.hoisted(() => ({ getCurrentUser: vi.fn(), getUser: vi.fn(), searchUsers: vi.fn() }));
const tokens = vi.hoisted(() => ({ getAccessToken: vi.fn() }));
vi.mock('../../core/di/container', () => ({ container: { users: directory, tokens } }));

function renderSelector(mode: 'single' | 'multiple') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  function Form() {
    const [single, setSingle] = useState<string | null>(null);
    const [multiple, setMultiple] = useState<string[]>([]);
    return mode === 'single' ? (
      <><UserSelector mode="single" label="Owner" value={single} onChange={setSingle} defaultCurrentUser disabled /><output data-testid="ids">{single}</output></>
    ) : (
      <><UserSelector mode="multiple" label="Users" value={multiple} onChange={setMultiple} defaultCurrentUser /><output data-testid="ids">{multiple.join(',')}</output></>
    );
  }
  return render(<QueryClientProvider client={queryClient}><Form /></QueryClientProvider>);
}

describe('UserSelector', () => {
  afterEach(cleanup);
  beforeEach(() => {
    directory.getCurrentUser.mockReset();
    directory.getUser.mockReset();
    directory.searchUsers.mockReset();
    tokens.getAccessToken.mockReturnValue(`header.${btoa(JSON.stringify({ sub: 'current-id' }))}.signature`);
    directory.getCurrentUser.mockResolvedValue({ id: 'current-id', email: 'current@example.test', displayName: 'Current user' });
    directory.getUser.mockResolvedValue({ id: 'alex-id', email: 'alex@example.test', displayName: 'Alex' });
    directory.searchUsers.mockResolvedValue({ items: [{ id: 'alex-id', email: 'alex@example.test', displayName: 'Alex' }], page: 1, pageSize: 25, totalCount: 1 });
  });

  it('defaults the disabled owner to the current user ID', async () => {
    renderSelector('single');

    await waitFor(() => expect(screen.getByTestId('ids')).toHaveTextContent('current-id'));
    await waitFor(() => expect(screen.getByRole('combobox', { name: 'Owner' })).toHaveValue('Current user'));
    expect(screen.getByRole('combobox', { name: 'Owner' })).toBeDisabled();
    expect(directory.searchUsers).not.toHaveBeenCalled();
  });

  it('returns selected IDs in multiple mode after a user search', async () => {
    renderSelector('multiple');
    await waitFor(() => expect(screen.getByTestId('ids')).toHaveTextContent('current-id'));

    const input = screen.getByRole('combobox', { name: 'Users' });
    fireEvent.change(input, { target: { value: 'alex' } });
    fireEvent.focus(input);
    fireEvent.keyDown(input, { key: 'ArrowDown' });
    fireEvent.click(await screen.findByText('alex@example.test'));

    await waitFor(() => expect(screen.getByTestId('ids')).toHaveTextContent('current-id,alex-id'));
    expect(directory.searchUsers).toHaveBeenCalledWith('alex', 1, 25);
  });

  it('requests the next server page without dropping the selected user', async () => {
    directory.searchUsers.mockImplementation(async (_query: string, page: number) => ({
      items: [{ id: `page-${page}`, email: `page${page}@example.test`, displayName: `Page ${page}` }],
      page, pageSize: 25, totalCount: 30,
    }));
    renderSelector('multiple');
    await waitFor(() => expect(screen.getByTestId('ids')).toHaveTextContent('current-id'));

    const input = screen.getByRole('combobox', { name: 'Users' });
    fireEvent.change(input, { target: { value: 'page' } });
    await screen.findByRole('button', { name: 'Next user page' });
    fireEvent.click(screen.getByRole('button', { name: 'Next user page' }));

    await waitFor(() => expect(directory.searchUsers).toHaveBeenCalledWith('page', 2, 25));
    expect(screen.getByTestId('ids')).toHaveTextContent('current-id');
  });

  it('resolves a previously selected user ID to a display name', async () => {
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(<QueryClientProvider client={queryClient}><UserSelector mode="multiple" label="Users" value={['alex-id']} onChange={() => {}} /></QueryClientProvider>);

    await screen.findByText('Alex');
    expect(directory.getUser).toHaveBeenCalledWith('alex-id');
  });

  it('uses scoped search callback and initialUsers without calling global directory endpoints', async () => {
    const scopedSearch = vi.fn().mockResolvedValue({
      items: [{ id: 'scoped-2', email: 'scoped2@tenant.test', displayName: 'Scoped User' }],
      page: 1,
      pageSize: 25,
      totalCount: 1,
    });
    const onChange = vi.fn();
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

    render(
      <QueryClientProvider client={queryClient}>
        <UserSelector
          mode="multiple"
          label="Application users"
          value={['scoped-1']}
          onChange={onChange}
          searchUsers={scopedSearch}
          searchScopeKey="application:app-1"
          initialUsers={[{ id: 'scoped-1', email: 'scoped1@tenant.test', displayName: 'Initial Scoped User' }]}
          resolveMissingUsers={false}
          allowEmptySearch
        />
      </QueryClientProvider>,
    );

    await screen.findByText('Initial Scoped User');
    await waitFor(() => expect(scopedSearch).toHaveBeenCalledWith('', 1, 25));
    expect(directory.getUser).not.toHaveBeenCalled();
    expect(directory.searchUsers).not.toHaveBeenCalled();

    const input = screen.getByRole('combobox', { name: 'Application users' });
    fireEvent.focus(input);
    fireEvent.keyDown(input, { key: 'ArrowDown' });
    fireEvent.click(await screen.findByText('scoped2@tenant.test'));

    expect(onChange).toHaveBeenCalledWith(['scoped-1', 'scoped-2']);
  });
});