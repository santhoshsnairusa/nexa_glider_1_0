import { useCallback } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../../core/di/container';
import type { ApplicationRecord, CreateApplicationRequest, UpdateApplicationRequest } from '../applicationTypes';

const applicationsKey = ['applications'] as const;

export function useApplications(search = '') {
  return useQuery({
    queryKey: [...applicationsKey, search],
    queryFn: () => container.applications.list(search),
  });
}

export function useApplicationUsers(applicationId: string, enabled: boolean) {
  return useQuery({
    queryKey: ['application-users-detail', applicationId],
    queryFn: () => container.applications.listUsers(applicationId),
    enabled: enabled && Boolean(applicationId),
  });
}

export function useApplicationUserIds(applicationId: string, enabled: boolean) {
  return useQuery({
    queryKey: ['application-users', applicationId],
    queryFn: () => container.applications.listUserIds(applicationId),
    enabled: enabled && Boolean(applicationId),
  });
}

export function useApplicationUserSearch(applicationId: string) {
  return useCallback(
    (query: string, page: number, pageSize: number) =>
      container.applications.searchEligibleUsers(applicationId, query, page, pageSize),
    [applicationId],
  );
}

export function useCreateApplication() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateApplicationRequest) => container.applications.create(request),
    onSuccess: async (created) => {
      await queryClient.cancelQueries({ queryKey: applicationsKey });
      queryClient.setQueriesData<ApplicationRecord[]>(
        { queryKey: applicationsKey },
        (current) => current ? [created, ...current.filter((item) => item.id !== created.id)] : [created],
      );
      await queryClient.invalidateQueries({ queryKey: applicationsKey, refetchType: 'active' });
    },
  });
}

export function useUpdateApplication(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateApplicationRequest) => container.applications.update(id, request),
    onSuccess: async (updated) => {
      await queryClient.cancelQueries({ queryKey: applicationsKey });
      queryClient.setQueriesData<ApplicationRecord[]>(
        { queryKey: applicationsKey },
        (current) => current ? current.map((item) => (item.id === updated.id ? updated : item)) : current,
      );
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: applicationsKey }),
        queryClient.invalidateQueries({ queryKey: ['application-users', id] }),
        queryClient.invalidateQueries({ queryKey: ['application-users-detail', id] }),
      ]);
    },
  });
}
