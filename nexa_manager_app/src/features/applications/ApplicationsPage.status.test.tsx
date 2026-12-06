import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApplicationsPage } from './ApplicationsPage';

const create = vi.hoisted(() => vi.fn());
const update = vi.hoisted(() => vi.fn());
const appsState = vi.hoisted(() => ({
  rows: [
    { id: 'app-draft', code: 'APP-1', name: 'Draft App', status: 'DRAFT', publicationStatus: 'DRAFT', isPubliclyVisible: false, ownerId: 'owner-1', ownerDisplayName: 'Owner One', ownerEmail: 'owner1@nexa.test' },
    { id: 'app-active', code: 'APP-2', name: 'Active App', status: 'ACTIVE', publicationStatus: 'DRAFT', isPubliclyVisible: false, ownerId: 'owner-1', ownerDisplayName: 'Owner One', ownerEmail: 'owner1@nexa.test' },
    { id: 'app-suspended', code: 'APP-3', name: 'Suspended App', status: 'SUSPENDED', publicationStatus: 'DRAFT', isPubliclyVisible: false, ownerId: 'owner-1', ownerDisplayName: 'Owner One', ownerEmail: 'owner1@nexa.test' },
  ],
}));

const statusLookupValues = [
  { id: 'st-1', code: 'DRAFT', displayName: 'Draft', sortOrder: 10, isActive: true },
  { id: 'st-2', code: 'ACTIVE', displayName: 'Active', sortOrder: 20, isActive: true },
  { id: 'st-3', code: 'PUBLISHED', displayName: 'Published', sortOrder: 25, isActive: true },
  { id: 'st-4', code: 'SUSPENDED', displayName: 'Suspended', sortOrder: 40, isActive: true },
  { id: 'st-5', code: 'DISABLED', displayName: 'Disabled', sortOrder: 45, isActive: true },
  { id: 'st-6', code: 'RETIRED', displayName: 'Retired', sortOrder: 50, isActive: true },
  { id: 'st-7', code: 'ARCHIVED', displayName: 'Archived', sortOrder: 60, isActive: true },
];

vi.mock('react-router-dom', () => ({ useNavigate: () => vi.fn() }));
vi.mock('./hooks/useApplications', () => ({
  useApplications: () => ({ data: appsState.rows, isLoading: false, isError: false }),
  useApplicationUsers: () => ({ data: [], isLoading: false, isError: false }),
  useApplicationUserSearch: () => vi.fn(),
  useCreateApplication: () => ({ mutateAsync: create, isPending: false }),
  useUpdateApplication: () => ({ mutateAsync: update, isPending: false }),
}));
vi.mock('../lookups/useLookups', () => ({
  useLookup: (categoryCode: string) => ({
    data: categoryCode === 'APPLICATION_STATUS' ? { code: 'APPLICATION_STATUS', values: statusLookupValues } : { code: categoryCode, values: [] },
    isError: false,
  }),
}));
vi.mock('../users/UserSelector', () => ({
  UserSelector: (props: {
    mode: string;
    label: string;
    disabled?: boolean;
    value: string | string[] | null;
    onChange: (value: string | string[] | null) => void;
    initialUsers?: { id: string; displayName: string | null; email: string }[];
  }) => props.mode === 'single' && !props.disabled ? (
    <div>
      <output data-testid="edit-owner-label">
        {props.initialUsers?.find((u) => u.id === props.value)?.displayName
          || props.initialUsers?.find((u) => u.id === props.value)?.email
          || String(props.value ?? '')}
      </output>
      <button type="button" onClick={() => props.onChange('owner-2')}>Change owner</button>
    </div>
  ) : null,
}));

afterEach(cleanup);
beforeEach(() => {
  create.mockReset();
  update.mockReset();
  create.mockImplementation(async (request: { name: string; status?: string }) => ({
    id: 'new-1',
    code: 'APP-NEW',
    name: request.name,
    status: request.status ?? 'DRAFT',
    ownerId: 'owner-1',
  }));
  update.mockImplementation(async (request: { name: string; status?: string }) => ({
    id: 'app-draft',
    code: 'APP-1',
    name: request.name,
    status: request.status ?? 'DRAFT',
    ownerId: 'owner-1',
  }));
});

describe('application status workflow', () => {
  it('saves DRAFT when create Active checkbox is unchecked and removes Status dropdown', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'New application' }));

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).queryByRole('combobox', { name: 'Status' })).not.toBeInTheDocument();
    expect(within(dialog).getByRole('checkbox', { name: 'Active' })).not.toBeChecked();

    fireEvent.change(within(dialog).getByLabelText(/Application name/i), { target: { value: 'Draft Candidate' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(create).toHaveBeenCalledWith(expect.objectContaining({
      name: 'Draft Candidate',
      status: 'DRAFT',
    })));
  });

  it('saves ACTIVE when create Active checkbox is checked', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'New application' }));

    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Application name/i), { target: { value: 'Active Candidate' } });
    fireEvent.click(within(dialog).getByRole('checkbox', { name: 'Active' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(create).toHaveBeenCalledWith(expect.objectContaining({
      name: 'Active Candidate',
      status: 'ACTIVE',
    })));
  });

  it('shows a specific URL validation message before submit when Application URL omits http/https', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getByRole('button', { name: 'New application' }));

    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText(/Application name/i), { target: { value: 'Url Check App' } });
    fireEvent.change(within(dialog).getByLabelText(/Application URL/i), { target: { value: 'app.example.com' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    expect(await within(dialog).findByText(/Application URL must be a valid http:\/\/ or https:\/\/ URL/i)).toBeInTheDocument();
    expect(create).not.toHaveBeenCalled();
  });

  it('allows only DRAFT and ACTIVE in edit form for a DRAFT application, hides publication until ACTIVE, and allows changing owner', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getAllByRole('button', { name: 'Edit application' })[0]);

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByTestId('edit-owner-label')).toHaveTextContent('Owner One');
    expect(within(dialog).queryByRole('combobox', { name: 'Publication status' })).not.toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Change owner' }));

    const statusSelect = within(dialog).getByRole('combobox', { name: 'Status' });
    expect(statusSelect).toHaveTextContent('Draft');
    fireEvent.mouseDown(statusSelect);

    const listbox = await screen.findByRole('listbox');
    expect(within(listbox).getAllByRole('option').map((el) => el.textContent)).toEqual(['Draft', 'Active']);
    fireEvent.click(within(listbox).getByRole('option', { name: 'Active' }));

    // Publication status activates once status is ACTIVE
    expect(within(dialog).getByRole('combobox', { name: 'Publication status' })).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Save changes' }));

    await waitFor(() => expect(update).toHaveBeenCalledWith(expect.objectContaining({
      status: 'ACTIVE',
      ownerId: 'owner-2',
      publicationStatus: 'DRAFT',
    })));
  });

  it('allows only ACTIVE, PUBLISHED, and SUSPENDED and displays publication status for an ACTIVE application', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getAllByRole('button', { name: 'Edit application' })[1]);

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByRole('combobox', { name: 'Publication status' })).toBeInTheDocument();
    const statusSelect = within(dialog).getByRole('combobox', { name: 'Status' });
    expect(statusSelect).toHaveTextContent('Active');
    fireEvent.mouseDown(statusSelect);

    const listbox = await screen.findByRole('listbox');
    expect(within(listbox).getAllByRole('option').map((el) => el.textContent)).toEqual(['Active', 'Published', 'Suspended']);
  });

  it('shows DISABLED, RETIRED, and ARCHIVED in edit form when valid for current status', async () => {
    render(<ApplicationsPage />);
    fireEvent.click(screen.getAllByRole('button', { name: 'Edit application' })[2]);

    const dialog = screen.getByRole('dialog');
    const statusSelect = within(dialog).getByRole('combobox', { name: 'Status' });
    expect(statusSelect).toHaveTextContent('Suspended');
    fireEvent.mouseDown(statusSelect);

    const listbox = await screen.findByRole('listbox');
    expect(within(listbox).getAllByRole('option').map((el) => el.textContent)).toEqual([
      'Active',
      'Suspended',
      'Disabled',
      'Retired',
      'Archived',
    ]);
  });
});
