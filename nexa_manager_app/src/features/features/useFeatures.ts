import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { CreateFeatureRequest, UpdateFeatureRequest } from './featureTypes';

export function useFeatures(applicationId: string) {
  return useQuery({
    queryKey: ['features', applicationId],
    queryFn: () => container.features.list(applicationId),
    enabled: Boolean(applicationId),
  });
}

export function useFeatureSuggestions(applicationId: string, featureType: string, enabled = true) {
  return useQuery({
    queryKey: ['feature-suggestions', applicationId, featureType],
    queryFn: () => container.features.listSuggestions(applicationId, featureType),
    enabled: enabled && Boolean(applicationId) && Boolean(featureType),
  });
}

export function useCreateFeature(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateFeatureRequest) => container.features.create(applicationId, request),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['features', applicationId] }),
        queryClient.invalidateQueries({ queryKey: ['feature-suggestions'] }),
      ]);
    },
  });
}

export function useUpdateFeature(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ featureId, request }: { featureId: string; request: UpdateFeatureRequest }) =>
      container.features.update(applicationId, featureId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['features', applicationId] }),
  });
}

export function useRetireFeature(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (featureId: string) => container.features.retire(applicationId, featureId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['features', applicationId] }),
  });
}

export function useCreateFeatureCategory(applicationId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: { categoryCode: string; categoryName: string; description?: string; displayOrder: number }) =>
      container.features.createCategory(applicationId, request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['features', applicationId] }),
  });
}
