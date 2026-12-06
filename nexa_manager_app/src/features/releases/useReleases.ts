import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { CreateReleaseRequest, UpdateReleaseRequest } from './releaseTypes';

export function useReleases(applicationId: string) {
  return useQuery({
    queryKey: ['releases', applicationId],
    queryFn: () => container.releases.list(applicationId),
    enabled: Boolean(applicationId),
  });
}

export function useCreateRelease(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateReleaseRequest) => container.releases.create(applicationId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['releases', applicationId] }),
  });
}

export function usePublishRelease(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (releaseId: string) => container.releases.publish(applicationId, releaseId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['releases', applicationId] }),
  });
}

export function useRollbackRelease(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (releaseId: string) => container.releases.rollback(applicationId, releaseId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['releases', applicationId] }),
  });
}

export function useUpdateRelease(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ releaseId, request }: { releaseId: string; request: UpdateReleaseRequest }) =>
      container.releases.update(applicationId, releaseId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['releases', applicationId] }),
  });
}
