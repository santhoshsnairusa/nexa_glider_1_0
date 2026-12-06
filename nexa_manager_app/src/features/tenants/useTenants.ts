import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { AllocateApplicationRequest, CreateTenantRequest } from './tenantTypes';

export function useTenants() {
  return useQuery({
    queryKey: ['tenants'],
    queryFn: () => container.tenants.listTenants(),
  });
}

export function useCreateTenant() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateTenantRequest) => container.tenants.createTenant(request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tenants'] }),
  });
}

export function useTenantMemberships(userId: string) {
  return useQuery({
    queryKey: ['tenant-memberships', userId],
    queryFn: () => container.tenants.listMemberships(userId),
    enabled: Boolean(userId),
  });
}

export function useApplicationAllocations(userId: string) {
  return useQuery({
    queryKey: ['application-allocations', userId],
    queryFn: () => container.tenants.listApplicationAllocations(userId),
    enabled: Boolean(userId),
  });
}

export function useAllocateApplication(userId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ applicationId, request }: { applicationId: string; request: AllocateApplicationRequest }) =>
      container.tenants.allocateApplication(userId, applicationId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['application-allocations', userId] }),
  });
}
