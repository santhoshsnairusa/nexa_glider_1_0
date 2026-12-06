import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { container } from '../../core/di/container';
import type { CreateLookupValueInput, LookupValueInput } from './lookupService';

export function useLookup(categoryCode: string) {
  return useQuery({
    queryKey: ['lookups', categoryCode, 'active'],
    queryFn: () => container.lookups.getActive(categoryCode),
    staleTime: 5 * 60 * 1000,
  });
}

export function useManagedLookup(categoryCode: string) {
  return useQuery({
    queryKey: ['lookups', categoryCode, 'managed'],
    queryFn: () => container.lookups.getManaged(categoryCode),
  });
}

export function useSaveLookup(categoryCode: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: { id?: string; value: LookupValueInput; code: string }) => input.id
      ? container.lookups.update(categoryCode, input.id, input.value)
      : container.lookups.create(categoryCode, { ...input.value, code: input.code } as CreateLookupValueInput),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['lookups', categoryCode] }),
  });
}
