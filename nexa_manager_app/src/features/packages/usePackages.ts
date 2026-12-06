import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { CreatePackageRequest, UpdatePackageRequest } from './packageTypes';

export function usePackages(applicationId: string) {
  return useQuery({
    queryKey: ['packages', applicationId],
    queryFn: () => container.packages.list(applicationId),
    enabled: Boolean(applicationId),
  });
}

export function usePublicPricing(applicationId: string) {
  return useQuery({
    queryKey: ['public-pricing', applicationId],
    queryFn: () => container.packages.publicPricing(applicationId),
    enabled: Boolean(applicationId),
  });
}

export function useCreatePackage(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: Omit<CreatePackageRequest, 'applicationId'>) =>
      container.packages.create({ ...request, applicationId }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['packages', applicationId] }),
  });
}

export function useUpdatePackage(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ packageId, request }: { packageId: string; request: UpdatePackageRequest }) =>
      container.packages.update(packageId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['packages', applicationId] }),
  });
}

export function usePublishPackages(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (changeNote?: string) => container.packages.publish(applicationId, changeNote),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['packages', applicationId] });
      queryClient.invalidateQueries({ queryKey: ['public-pricing', applicationId] });
    },
  });
}
