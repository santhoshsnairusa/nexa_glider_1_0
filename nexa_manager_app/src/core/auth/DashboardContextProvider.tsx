import { useMemo, useState, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { container } from '../di/container';
import { isReturnPathAuthorized } from '../routing/returnPathValidator';
import type {
  DashboardScope,
  UserDashboardContext,
} from '../../features/dashboard/dashboardContextTypes';
import { DashboardContext, type DashboardContextValue } from './useDashboardContext';

export interface DashboardContextProviderProps {
  children: ReactNode;
  initialContext?: UserDashboardContext | null;
}

export function DashboardContextProvider({ children, initialContext }: DashboardContextProviderProps) {
  const query = useQuery({
    queryKey: ['dashboard', 'user-context'],
    queryFn: () => container.dashboardContext.getContext(),
    enabled: initialContext === undefined && container.tokens.isAuthenticated(),
    initialData: initialContext ?? undefined,
    retry: 1,
    staleTime: 30_000,
  });

  const [requestedScope, setRequestedScope] = useState<DashboardScope | null>(null);
  const [selectedTenantId, setSelectedTenantId] = useState<string>('');

  const data = initialContext !== undefined ? initialContext : (query.data ?? null);

  const activeScope: DashboardScope = useMemo(() => {
    if (!data) return 'APPLICATION_USER';
    if (requestedScope && data.availableScopes.includes(requestedScope)) {
      return requestedScope;
    }
    return data.defaultScope;
  }, [data, requestedScope]);

  const effectiveTenantId = useMemo(() => {
    if (!data || !selectedTenantId) return '';
    return data.tenants.some((t) => t.tenantId === selectedTenantId) ? selectedTenantId : '';
  }, [data, selectedTenantId]);

  const value = useMemo<DashboardContextValue>(() => {
    const canManageUsers = Boolean(
      data && (data.isPlatformAdmin || data.tenants.some((t) => t.canManageUsers)),
    );
    const canManageSubscriptions = Boolean(
      data && (data.isPlatformAdmin || data.canManageBilling || data.tenants.some((t) => t.canManageSubscriptions)),
    );

    return {
      context: data,
      isLoading: initialContext === undefined ? query.isLoading : false,
      error: query.error instanceof Error ? query.error : null,
      activeScope,
      setActiveScope: (scope: DashboardScope) => {
        if (data?.availableScopes.includes(scope)) {
          setRequestedScope(scope);
        }
      },
      selectedTenantId: effectiveTenantId,
      setSelectedTenantId,
      isRouteAllowed: (pathname: string) => {
        if (!data) return false;
        return isReturnPathAuthorized(pathname, {
          isPlatformAdmin: data.isPlatformAdmin,
          isApplicationAdmin: data.isApplicationAdmin,
          administeredApplicationIds: data.administeredApplicationIds,
          canManageSubscriptions,
          canManageUsers,
          effectivePermissions: data.effectivePermissions,
        });
      },
      refetch: () => query.refetch(),
    };
  }, [activeScope, data, effectiveTenantId, initialContext, query]);

  return (
    <DashboardContext.Provider value={value}>
      {children}
    </DashboardContext.Provider>
  );
}
