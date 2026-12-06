import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { AssignRoleRequest, AuditSearchRequest } from './rbacTypes';

export function useRoles() {
  return useQuery({
    queryKey: ['roles'],
    queryFn: () => container.rbac.listRoles(),
  });
}

export function useUserRoles(userId: string) {
  return useQuery({
    queryKey: ['user-roles', userId],
    queryFn: () => container.rbac.listUserRoles(userId),
    enabled: Boolean(userId),
  });
}

export function useAssignRole(userId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: AssignRoleRequest) => container.rbac.assignRole(userId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['user-roles', userId] }),
  });
}

export function useRevokeRole(userId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ assignmentId, reason }: { assignmentId: string; reason?: string }) =>
      container.rbac.revokeRole(userId, assignmentId, reason),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['user-roles', userId] }),
  });
}

export function useAudit(request: AuditSearchRequest) {
  return useQuery({
    queryKey: ['audit', request],
    queryFn: () => container.rbac.searchAudit(request),
  });
}
