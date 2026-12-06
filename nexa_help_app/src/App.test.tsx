import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, useNavigate } from 'react-router-dom';
import { afterEach, describe, expect, it } from 'vitest';
import App from './App';
import type { HelpUserSession, IHelpAuthService } from './core/auth/helpAuthService';
import { createHelpServiceContainer, HelpServicesContext } from './core/di/container';
import { MarkdownContentService } from './core/content/contentService';
import { ProjectRegistryService, type IRemoteApplicationRegistryClient } from './core/registry/projectRegistryService';
import { HelpSearchService } from './core/search/searchService';

afterEach(cleanup);

function createFakeAuthService(initialSession: HelpUserSession | null): IHelpAuthService {
  let session = initialSession;
  let notice: string | null = null;
  const listeners = new Set<() => void>();
  const notify = () => listeners.forEach((listener) => listener());

  return {
    getSession: () => session,
    getSessionNotice: () => notice,
    async login(email: string) {
      session = {
        accessToken: 'test-access-token',
        userId: 'user-1',
        email,
        displayName: 'Test User',
      };
      notice = null;
      notify();
      return session;
    },
    async logout() {
      session = null;
      notice = null;
      notify();
    },
    handleUnauthorized(message?: string) {
      session = null;
      notice = message ?? 'Session expired';
      notify();
    },
    subscribe(listener: () => void) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

function HistoryControls() {
  const navigate = useNavigate();
  return (
    <div>
      <button type="button" onClick={() => navigate(-1)}>
        History Back
      </button>
      <button type="button" onClick={() => navigate(1)}>
        History Forward
      </button>
    </div>
  );
}

const DEFAULT_SESSION: HelpUserSession = {
  accessToken: 'valid-jwt-token',
  userId: 'admin-1',
  email: 'admin@nexawaretech.com',
  displayName: 'Admin User',
};

function renderHelpApp(
  initialEntries: string[],
  options?: {
    session?: HelpUserSession | null;
    remoteClient?: IRemoteApplicationRegistryClient;
    authorizedProjectCodes?: string[];
  },
) {
  const session = options && 'session' in options ? options.session ?? null : DEFAULT_SESSION;
  const auth = createFakeAuthService(session);
  const remoteClient: IRemoteApplicationRegistryClient = options?.remoteClient ?? {
    async fetchAuthorizedRegistry() {
      return {
        isPlatformAdmin: !options?.authorizedProjectCodes,
        authorizedProjectCodes: options?.authorizedProjectCodes ?? [
          'nexa-manager',
          'nexa-auth',
          'nexa-legacy-portal',
        ],
        projects: [],
      };
    },
  };

  const registry = new ProjectRegistryService(undefined, remoteClient);
  const content = new MarkdownContentService();
  const search = new HelpSearchService(registry, content);
  const services = createHelpServiceContainer({ auth, registry, content, search });

  return {
    services,
    ...render(
      <HelpServicesContext.Provider value={services}>
        <MemoryRouter initialEntries={initialEntries}>
          <HistoryControls />
          <App />
        </MemoryRouter>
      </HelpServicesContext.Provider>,
    ),
  };
}

describe('nexa_help_app end-to-end flows', () => {
  it('requires authentication before exposing any help documentation', async () => {
    renderHelpApp(['/help/nexa-manager/applications/application-registration'], { session: null });

    expect(screen.getByRole('button', { name: /Sign in to Help Portal/i })).toBeInTheDocument();
    expect(screen.queryByText('Application Registration & Status Workflow')).not.toBeInTheDocument();
  });

  it('authorizes help strictly per corresponding application with unrestricted access to all modules and details within authorized apps', async () => {
    // User authorized ONLY for nexa-auth (not nexa-manager)
    renderHelpApp(['/help/nexa-manager/packages-features/packages-and-features'], {
      authorizedProjectCodes: ['nexa-auth'],
    });

    // Direct access to unauthorized application topic is blocked with 403 UI
    expect(await screen.findByText('Application Help Access Restricted')).toBeInTheDocument();
    expect(screen.queryByText('Packages, Features & Automatic Code Generation')).not.toBeInTheDocument();

    // Navigate back to Help Home: only nexa-auth is visible; nexa-manager is hidden
    fireEvent.click(screen.getByRole('link', { name: /Back to Help Home/i }));
    expect(await screen.findAllByText('Nexa Identity & Access')).not.toHaveLength(0);
    expect(screen.queryByText('Nexa Apps Manager')).not.toBeInTheDocument();

    // All modules and details inside the authorized application (nexa-auth) are unrestricted
    fireEvent.click(screen.getAllByText('Nexa Identity & Access')[0]);
    expect(await screen.findAllByText('Users & Identity')).not.toHaveLength(0);
    expect(screen.getAllByText('Roles & Permissions')).not.toHaveLength(0);
    expect(screen.getAllByText('Application Access')).not.toHaveLength(0);
  });

  it('discovers authorized projects automatically on dashboard, supports archived filter, and shows coming soon for undocumented modules', async () => {
    const remoteClient: IRemoteApplicationRegistryClient = {
      async fetchAuthorizedRegistry() {
        return {
          isPlatformAdmin: true,
          authorizedProjectCodes: ['nexa-manager', 'nexa-auth', 'nexa-legacy-portal', 'nexa-billing'],
          projects: [
            {
              projectCode: 'nexa-billing',
              name: 'Nexa Billing Engine',
              description: 'Automated invoicing and payment reconciliation.',
              status: 'ACTIVE',
              isArchived: false,
            },
          ],
        };
      },
    };

    renderHelpApp(['/'], { remoteClient });

    // Automatically discovered from remote application registry without editing UI
    expect(await screen.findAllByText('Nexa Billing Engine')).not.toHaveLength(0);

    // Archived project hidden by default, shown when explicitly toggled
    expect(screen.queryByText('Legacy Next.js Admin Portal')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Show archived/i }));
    expect(await screen.findAllByText('Legacy Next.js Admin Portal')).not.toHaveLength(0);

    // Scoped search filters results
    const searchInput = screen.getByLabelText('Search all documentation');
    fireEvent.change(searchInput, { target: { value: 'PKG_{APP_CODE}' } });
    expect(await screen.findAllByText('Packages, Features & Automatic Code Generation')).not.toHaveLength(0);
  });

  it('renders direct contextual topic links with breadcrumbs, subsection anchors, and interactive workflow tooltips/details', async () => {
    renderHelpApp(['/help/nexa-manager/packages-features/packages-and-features#validation-rules']);

    const breadcrumbNav = await screen.findByLabelText('Breadcrumb');
    expect(breadcrumbNav).toHaveTextContent('Help Home');
    expect(breadcrumbNav).toHaveTextContent('Nexa Apps Manager');
    expect(breadcrumbNav).toHaveTextContent('Packages & Features');
    expect(breadcrumbNav).toHaveTextContent('Packages, Features & Automatic Code Generation');

    // Subsection heading exists with deterministic anchor id
    expect(document.getElementById('validation-rules')).not.toBeNull();

    // Interactive workflow diagram: hover shows tooltip, click updates details panel
    const stepButton = screen.getByRole('button', { name: /4\. Keep Immutable/i });
    fireEvent.mouseEnter(stepButton);
    expect(screen.getByRole('tooltip')).toHaveTextContent('Reject code edits');

    fireEvent.click(stepButton);
    await waitFor(() =>
      expect(screen.getByTestId('workflow-step-details')).toHaveTextContent('PACKAGE_CODE_IMMUTABLE'),
    );
  });

  it('displays Documentation coming soon for registered modules without topics', async () => {
    renderHelpApp(['/help/nexa-manager/audit-analytics']);
    expect(await screen.findByText('Documentation coming soon.')).toBeInTheDocument();
  });

  it('preserves scoped ?q= search and context across browser Back and Forward navigation', async () => {
    renderHelpApp(['/help/nexa-manager?q=approval']);

    // Project-scoped ?q= filters topics within nexa-manager
    const scopedInput = (await screen.findByLabelText('Search within Nexa Apps Manager')) as HTMLInputElement;
    expect(scopedInput.value).toBe('approval');
    const approvalLinks = screen.getAllByText('Pending Approvals & Audit History');
    expect(approvalLinks.length).toBeGreaterThan(0);

    // Navigate into topic
    fireEvent.click(approvalLinks[0]);
    expect(await screen.findByLabelText('Breadcrumb')).toHaveTextContent('Pending Approvals & Audit History');

    // Back restores project page with ?q=approval intact
    fireEvent.click(screen.getByRole('button', { name: 'History Back' }));
    await waitFor(() => {
      const restored = screen.getByLabelText('Search within Nexa Apps Manager') as HTMLInputElement;
      expect(restored.value).toBe('approval');
    });

    // Forward returns to the topic page
    fireEvent.click(screen.getByRole('button', { name: 'History Forward' }));
    expect(await screen.findByLabelText('Breadcrumb')).toHaveTextContent('Pending Approvals & Audit History');
  });

  it('handles unknown routes, projects, modules, and topics gracefully', async () => {
    renderHelpApp(['/help/unknown-project/missing-module/missing-topic']);
    expect(await screen.findByText('Topic Not Found')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Back to Help Home/i })).toHaveAttribute('href', '/');
  });
});
