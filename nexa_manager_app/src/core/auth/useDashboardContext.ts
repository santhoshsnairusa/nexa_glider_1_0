import { createContext, useContext } from 'react';
import type {
  DashboardScope,
  UserDashboardContext,
} from '../../features/dashboard/dashboardContextTypes';

export interface DashboardContextValue {
  context: UserDashboardContext | null;
  isLoading: boolean;
  error: Error | null;
  activeScope: DashboardScope;
  setActiveScope: (scope: DashboardScope) => void;
  selectedTenantId: string;
  setSelectedTenantId: (tenantId: string) => void;
  isRouteAllowed: (pathname: string) => boolean;
  refetch: () => Promise<unknown>;
}

export const DashboardContext = createContext<DashboardContextValue | null>(null);

export function useDashboardContext(): DashboardContextValue {
  const ctx = useContext(DashboardContext);
  if (!ctx) {
    throw new Error('useDashboardContext must be used inside DashboardContextProvider.');
  }
  return ctx;
}
