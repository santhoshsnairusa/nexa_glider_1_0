import { useEffect, useState } from 'react';
import { Archive, BookOpenCheck, LogOut, Menu, X } from 'lucide-react';
import { Link, Outlet, useSearchParams } from 'react-router-dom';
import { useHelpServices } from '../core/di/container';
import { UnauthorizedHelpError } from '../core/registry/projectRegistryService';
import { buildHelpPath } from '../core/routing/helpUrlBuilder';
import { useHelpProjects } from '../features/useHelpRegistry';
import { HelpSidebar } from './HelpSidebar';
import { HelpSignInView } from './HelpSignInView';

export function HelpLayout() {
  const { auth, registry } = useHelpServices();
  const [searchParams, setSearchParams] = useSearchParams();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [authVersion, setAuthVersion] = useState(0);
  const [syncState, setSyncState] = useState<'idle' | 'loading' | 'ready' | 'error'>(
    registry.isAuthorizationLoaded() ? 'ready' : 'idle',
  );
  const [syncError, setSyncError] = useState<string | null>(null);

  useEffect(() => {
    return auth.subscribe(() => setAuthVersion((current) => current + 1));
  }, [auth]);

  void authVersion;
  const session = auth.getSession();
  const sessionNotice = auth.getSessionNotice();
  const includeArchived = searchParams.get('archived') === 'true';
  const projects = useHelpProjects(includeArchived);

  useEffect(() => {
    let cancelled = false;
    if (!session) {
      registry.clearAuthorization();
      setSyncState('idle');
      setSyncError(null);
      return;
    }

    setSyncState('loading');
    setSyncError(null);

    registry
      .syncWithRemoteRegistry(true, session.accessToken)
      .then(() => {
        if (!cancelled) {
          setSyncState('ready');
        }
      })
      .catch((error: unknown) => {
        if (cancelled) return;
        if (error instanceof UnauthorizedHelpError) {
          registry.clearAuthorization();
          auth.handleUnauthorized();
          setSyncState('idle');
          return;
        }
        registry.clearAuthorization();
        setSyncError(error instanceof Error ? error.message : 'Unable to verify help access.');
        setSyncState('error');
      });

    return () => {
      cancelled = true;
    };
  }, [auth, registry, session]);

  if (!session) {
    return <HelpSignInView notice={sessionNotice} />;
  }

  const toggleArchived = () => {
    const next = new URLSearchParams(searchParams);
    if (includeArchived) {
      next.delete('archived');
    } else {
      next.set('archived', 'true');
    }
    setSearchParams(next);
  };

  const handleSignOut = async () => {
    registry.clearAuthorization();
    await auth.logout();
  };

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900">
      <header className="sticky top-0 z-30 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-7xl items-center justify-between gap-4 px-4 sm:px-6">
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setMobileOpen((prev) => !prev)}
              aria-label="Toggle navigation menu"
              className="inline-flex rounded-lg p-2 text-slate-600 hover:bg-slate-100 lg:hidden"
            >
              {mobileOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>
            <Link
              to={buildHelpPath({ includeArchived })}
              className="flex items-center gap-2.5 text-slate-900"
            >
              <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-indigo-600 text-white shadow-xs">
                <BookOpenCheck className="h-5 w-5" />
              </span>
              <div>
                <span className="block text-sm font-extrabold tracking-tight">Nexa Help Portal</span>
                <span className="block text-xs text-slate-500">Centralized Ecosystem Documentation</span>
              </div>
            </Link>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={toggleArchived}
              aria-pressed={includeArchived}
              className={`inline-flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-xs font-semibold transition ${
                includeArchived
                  ? 'border-amber-300 bg-amber-50 text-amber-900'
                  : 'border-slate-200 bg-white text-slate-600 hover:bg-slate-50'
              }`}
            >
              <Archive className="h-3.5 w-3.5" />
              {includeArchived ? 'Showing archived' : 'Show archived'}
            </button>
            <span className="hidden text-xs font-medium text-slate-500 md:inline">
              {session.displayName || session.email}
            </span>
            <button
              type="button"
              onClick={() => void handleSignOut()}
              className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 transition hover:bg-slate-50"
            >
              <LogOut className="h-3.5 w-3.5" />
              Sign out
            </button>
          </div>
        </div>
      </header>

      <div className="mx-auto flex max-w-7xl">
        <div className="hidden w-72 shrink-0 border-r border-slate-200 bg-white lg:block">
          <div className="sticky top-16 h-[calc(100vh-4rem)] overflow-y-auto">
            <HelpSidebar projects={projects} includeArchived={includeArchived} />
          </div>
        </div>

        {mobileOpen && (
          <div className="fixed inset-0 top-16 z-40 flex lg:hidden">
            <div className="w-72 overflow-y-auto border-r border-slate-200 bg-white shadow-xl">
              <HelpSidebar
                projects={projects}
                includeArchived={includeArchived}
                onNavigate={() => setMobileOpen(false)}
              />
            </div>
            <button
              type="button"
              aria-label="Close navigation overlay"
              className="flex-1 bg-slate-900/30"
              onClick={() => setMobileOpen(false)}
            />
          </div>
        )}

        <main className="min-w-0 flex-1 px-4 py-6 sm:px-8">
          {syncState === 'loading' ? (
            <div className="rounded-xl border border-slate-200 bg-white p-8 text-center text-sm text-slate-600">
              Verifying your authorized applications...
            </div>
          ) : syncState === 'error' ? (
            <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-6 text-sm text-rose-800">
              {syncError || 'Unable to verify your authorized help applications.'}
            </div>
          ) : (
            <Outlet />
          )}
        </main>
      </div>
    </div>
  );
}
