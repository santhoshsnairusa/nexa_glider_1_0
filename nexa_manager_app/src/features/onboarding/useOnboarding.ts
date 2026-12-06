import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type {
  ApplicationSelectionInput,
  RegisterSubscriberInput,
  RegisterTenantInput,
} from './onboardingTypes';

export function useEligibleApplications(enabled = true) {
  return useQuery({
    queryKey: ['onboarding', 'eligible-applications'],
    queryFn: () => container.onboarding.listEligibleApplications(),
    enabled,
  });
}

export function useMySubscribers() {
  return useQuery({
    queryKey: ['onboarding', 'my-subscribers'],
    queryFn: () => container.onboarding.listMySubscribers(),
  });
}

export function useMyTenants() {
  return useQuery({
    queryKey: ['onboarding', 'my-tenants'],
    queryFn: () => container.onboarding.listMyTenants(),
  });
}

export function useRegisterSubscriber() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: RegisterSubscriberInput) => container.onboarding.registerSubscriber(input),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['onboarding'] }),
        queryClient.invalidateQueries({ queryKey: ['dashboard-applications'] }),
      ]);
    },
  });
}

export function useRegisterAdditionalTenant() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: RegisterTenantInput) => container.onboarding.registerAdditionalTenant(input),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['onboarding'] }),
        queryClient.invalidateQueries({ queryKey: ['dashboard-applications'] }),
      ]);
    },
  });
}

export function useSubmitTenantApplicationRequests() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ tenantId, applications }: { tenantId: string; applications: ApplicationSelectionInput[] }) =>
      container.onboarding.submitTenantApplicationRequests(tenantId, applications),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['dashboard-applications'] }),
        queryClient.invalidateQueries({ queryKey: ['pending-approvals'] }),
      ]);
    },
  });
}

export function usePendingApprovals(status = 'PENDING') {
  return useQuery({
    queryKey: ['pending-approvals', status],
    queryFn: () => container.onboarding.getPendingApprovals(status),
  });
}

export function useDecideSubscriber() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ subscriberId, action, comments }: { subscriberId: string; action: 'approve' | 'reject'; comments?: string }) =>
      container.onboarding.decideSubscriber(subscriberId, action, comments),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['pending-approvals'] }),
  });
}

export function useDecideTenant() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ tenantId, action, comments }: { tenantId: string; action: 'approve' | 'reject'; comments?: string }) =>
      container.onboarding.decideTenant(tenantId, action, comments),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['pending-approvals'] }),
  });
}

export function useDecideApplicationRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ requestId, action, comments }: { requestId: string; action: 'approve' | 'reject'; comments?: string }) =>
      container.onboarding.decideApplicationRequest(requestId, action, comments),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['pending-approvals'] }),
        queryClient.invalidateQueries({ queryKey: ['approvals'] }),
        queryClient.invalidateQueries({ queryKey: ['dashboard-applications'] }),
      ]);
    },
  });
}

export function useDashboardApplications() {
  return useQuery({
    queryKey: ['dashboard-applications'],
    queryFn: () => container.onboarding.listDashboardApplications(),
  });
}

export function useAuthorizeLaunch() {
  return useMutation({
    mutationFn: ({ tenantId, applicationId }: { tenantId: string; applicationId: string }) =>
      container.onboarding.authorizeLaunch(tenantId, applicationId),
  });
}

export function useTenantMembers(tenantId: string, enabled = true) {
  return useQuery({
    queryKey: ['tenant-members', tenantId],
    queryFn: () => container.onboarding.listTenantMembers(tenantId),
    enabled: enabled && Boolean(tenantId),
  });
}

export function useInviteTenantMember(tenantId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ emailOrUserId, roleCode }: { emailOrUserId: string; roleCode?: string }) =>
      container.onboarding.inviteTenantMember(tenantId, emailOrUserId, roleCode),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tenant-members', tenantId] }),
  });
}

export function useApproveTenantMember(tenantId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ userId, roleCode }: { userId: string; roleCode?: string }) =>
      container.onboarding.approveTenantMember(tenantId, userId, roleCode),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tenant-members', tenantId] }),
  });
}

export function useAllocateTenantUser(tenantId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: { applicationId: string; userId: string; roleCode?: string; allocationEnd?: string }) =>
      container.onboarding.allocateTenantUser(tenantId, input),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['tenant-members', tenantId] }),
        queryClient.invalidateQueries({ queryKey: ['dashboard-applications'] }),
      ]);
    },
  });
}
