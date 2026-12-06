import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { SalesRequestListFilter } from './salesRequestTypes';

export function useSalesRequests(filter: SalesRequestListFilter) {
  return useQuery({
    queryKey: ['sales-requests', filter],
    queryFn: () => container.salesRequests.list(filter),
  });
}

export function useSalesRequestDetail(id: string | null) {
  return useQuery({
    queryKey: ['sales-request-detail', id],
    queryFn: () => container.salesRequests.getDetail(id!),
    enabled: Boolean(id),
  });
}

export function useSalesRequestMutations(selectedId: string | null) {
  const queryClient = useQueryClient();
  const invalidate = async () => {
    await queryClient.invalidateQueries({ queryKey: ['sales-requests'] });
    if (selectedId) {
      await queryClient.invalidateQueries({ queryKey: ['sales-request-detail', selectedId] });
    }
  };

  return {
    assign: useMutation({
      mutationFn: ({ id, assignedToUserId }: { id: string; assignedToUserId: string | null }) =>
        container.salesRequests.assign(id, assignedToUserId),
      onSuccess: invalidate,
    }),
    addNote: useMutation({
      mutationFn: ({ id, note }: { id: string; note: string }) =>
        container.salesRequests.addNote(id, note),
      onSuccess: invalidate,
    }),
    recordContact: useMutation({
      mutationFn: ({
        id,
        lastContactedAt,
        nextFollowUpAt,
        summary,
      }: {
        id: string;
        lastContactedAt?: string;
        nextFollowUpAt?: string;
        summary?: string;
      }) => container.salesRequests.recordContact(id, { lastContactedAt, nextFollowUpAt, summary }),
      onSuccess: invalidate,
    }),
    updateStatus: useMutation({
      mutationFn: ({
        id,
        status,
        reason,
        comments,
      }: {
        id: string;
        status: string;
        reason?: string;
        comments?: string;
      }) => container.salesRequests.updateStatus(id, { status, reason, comments }),
      onSuccess: invalidate,
    }),
    linkCustomer: useMutation({
      mutationFn: ({
        id,
        subscriberId,
        tenantId,
        comments,
      }: {
        id: string;
        subscriberId?: string;
        tenantId?: string;
        comments?: string;
      }) => container.salesRequests.linkCustomer(id, { subscriberId, tenantId, comments }),
      onSuccess: invalidate,
    }),
    createOnboarding: useMutation({
      mutationFn: ({
        id,
        ownerUserId,
        tenantName,
        createPendingAccessRequest,
        comments,
      }: {
        id: string;
        ownerUserId?: string;
        tenantName?: string;
        createPendingAccessRequest?: boolean;
        comments?: string;
      }) =>
        container.salesRequests.createOnboarding(id, {
          ownerUserId,
          tenantName,
          createPendingAccessRequest,
          comments,
        }),
      onSuccess: invalidate,
    }),
    convert: useMutation({
      mutationFn: ({ id, comments }: { id: string; comments?: string }) =>
        container.salesRequests.convert(id, comments),
      onSuccess: invalidate,
    }),
  };
}
