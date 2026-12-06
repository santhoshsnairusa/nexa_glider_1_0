import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { CreateAllocationRequest, CreateSubscriptionRequest } from './subscriptionTypes';

export function useSubscriptions(applicationId?: string, tenantId?: string) {
  return useQuery({
    queryKey: ['subscriptions', applicationId, tenantId],
    queryFn: () => container.subscriptions.list(applicationId, tenantId),
  });
}

export function useCreateSubscription() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateSubscriptionRequest) => container.subscriptions.create(request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['subscriptions'] }),
  });
}

export function useAllocations(applicationId: string) {
  return useQuery({
    queryKey: ['allocations', applicationId],
    queryFn: () => container.subscriptions.listAllocations(applicationId),
    enabled: Boolean(applicationId),
  });
}

export function useCreateAllocation(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateAllocationRequest) => container.subscriptions.createAllocation(applicationId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['allocations', applicationId] }),
  });
}

export function useRevokeAllocation(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (allocationId: string) => container.subscriptions.revokeAllocation(allocationId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['allocations', applicationId] }),
  });
}
