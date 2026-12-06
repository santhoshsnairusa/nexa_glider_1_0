import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';

export function useApprovals(status = 'PENDING') {
  return useQuery({
    queryKey: ['access-requests', status],
    queryFn: () => container.approvals.list(status),
  });
}

export function useApproveRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (requestId: string) => container.approvals.approve(requestId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['access-requests'] }),
  });
}

export function useRejectRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ requestId, reviewNotes }: { requestId: string; reviewNotes?: string }) =>
      container.approvals.reject(requestId, reviewNotes),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['access-requests'] }),
  });
}
