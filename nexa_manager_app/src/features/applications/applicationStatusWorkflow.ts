import type { LookupValue } from '../lookups/lookupService';

export const APPLICATION_STATUS_LOOKUP_CATEGORY = 'APPLICATION_STATUS';

export const APPLICATION_STATUS = {
  DRAFT: 'DRAFT',
  ACTIVE: 'ACTIVE',
  PUBLISHED: 'PUBLISHED',
  SUSPENDED: 'SUSPENDED',
  DISABLED: 'DISABLED',
  RETIRED: 'RETIRED',
  ARCHIVED: 'ARCHIVED',
} as const;

export type ApplicationCreateStatus =
  | typeof APPLICATION_STATUS.DRAFT
  | typeof APPLICATION_STATUS.ACTIVE;

export type ApplicationStatusCode =
  | typeof APPLICATION_STATUS[keyof typeof APPLICATION_STATUS];

export interface ApplicationStatusOption {
  code: string;
  label: string;
}

const allowedStatusTransitions: Record<string, readonly string[]> = {
  [APPLICATION_STATUS.DRAFT]: [APPLICATION_STATUS.ACTIVE],
  [APPLICATION_STATUS.ACTIVE]: [APPLICATION_STATUS.PUBLISHED, APPLICATION_STATUS.SUSPENDED],
  [APPLICATION_STATUS.PUBLISHED]: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.SUSPENDED,
    APPLICATION_STATUS.DISABLED,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
  [APPLICATION_STATUS.SUSPENDED]: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.DISABLED,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
  [APPLICATION_STATUS.DISABLED]: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
  [APPLICATION_STATUS.RETIRED]: [APPLICATION_STATUS.ARCHIVED],
  [APPLICATION_STATUS.ARCHIVED]: [],
  INACTIVE: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.SUSPENDED,
    APPLICATION_STATUS.DISABLED,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
  MAINTENANCE: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.SUSPENDED,
    APPLICATION_STATUS.DISABLED,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
  DEPRECATED: [
    APPLICATION_STATUS.ACTIVE,
    APPLICATION_STATUS.SUSPENDED,
    APPLICATION_STATUS.DISABLED,
    APPLICATION_STATUS.RETIRED,
    APPLICATION_STATUS.ARCHIVED,
  ],
};

function normalizeStatus(status?: string | null): string {
  const normalized = status?.trim().toUpperCase();
  return normalized || APPLICATION_STATUS.DRAFT;
}

function formatFallbackLabel(code: string): string {
  return code
    .split('_')
    .filter(Boolean)
    .map((part) => part.charAt(0) + part.slice(1).toLowerCase())
    .join(' ');
}

export function resolveCreateStatus(isActive: boolean): ApplicationCreateStatus {
  return isActive ? APPLICATION_STATUS.ACTIVE : APPLICATION_STATUS.DRAFT;
}

export function canManagePublicationStatus(status?: string | null): boolean {
  const normalized = normalizeStatus(status);
  return normalized === APPLICATION_STATUS.ACTIVE || normalized === APPLICATION_STATUS.PUBLISHED;
}

export function getAllowedStatusTransitions(currentStatus?: string | null): readonly string[] {
  const normalized = normalizeStatus(currentStatus);
  return allowedStatusTransitions[normalized] ?? [];
}

export function getEditableStatusOptions(
  currentStatus: string | null | undefined,
  lookupValues: readonly LookupValue[] | undefined,
): ApplicationStatusOption[] {
  const normalizedCurrent = normalizeStatus(currentStatus);
  const allowedCodes = [normalizedCurrent, ...getAllowedStatusTransitions(normalizedCurrent)];
  const allowedSet = new Set(allowedCodes);

  const lookupByCode = new Map<string, LookupValue>();
  for (const item of lookupValues ?? []) {
    if (!item.isActive) continue;
    lookupByCode.set(normalizeStatus(item.code), item);
  }

  const options: ApplicationStatusOption[] = [];
  const seen = new Set<string>();

  for (const item of lookupValues ?? []) {
    if (!item.isActive) continue;
    const code = normalizeStatus(item.code);
    if (!allowedSet.has(code) || seen.has(code)) continue;
    seen.add(code);
    options.push({ code, label: item.displayName || formatFallbackLabel(code) });
  }

  for (const code of allowedCodes) {
    if (seen.has(code)) continue;
    seen.add(code);
    const lookupItem = lookupByCode.get(code);
    options.push({ code, label: lookupItem?.displayName || formatFallbackLabel(code) });
  }

  return options;
}
