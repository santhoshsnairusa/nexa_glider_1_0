export const PACKAGE_TYPE_LOOKUP_CATEGORY = 'PACKAGE_TIER';

const PACKAGE_TYPE_SHORT_CODES: Record<string, string> = {
  BASIC: 'BSC',
  ADVANCED: 'ADV',
  PREMIUM: 'PRM',
  ENTERPRISE: 'ENT',
  CUSTOM: 'CST',
  STARTER: 'STR',
  STANDARD: 'STD',
  PROFESSIONAL: 'PRO',
  FREE: 'FRE',
  TRIAL: 'TRL',
};

export function normalizeApplicationCode(applicationCode: string): string {
  return applicationCode
    .trim()
    .toUpperCase()
    .replace(/[^A-Z0-9-]+/g, '_')
    .replace(/_+/g, '_')
    .replace(/^_+|_+$/g, '');
}

export function resolvePackageTypeCode(lookupCode: string): string {
  const normalized = lookupCode.trim().toUpperCase();
  if (!normalized) {
    return '';
  }

  if (normalized in PACKAGE_TYPE_SHORT_CODES) {
    return PACKAGE_TYPE_SHORT_CODES[normalized];
  }

  const alphanumeric = normalized.replace(/[^A-Z0-9]/g, '');
  if (alphanumeric.length >= 2 && alphanumeric.length <= 4) {
    return alphanumeric;
  }
  if (alphanumeric.length > 4) {
    return alphanumeric.slice(0, 3);
  }
  return alphanumeric;
}

export function previewNextPackageCode(
  applicationCode: string | undefined,
  packageTypeLookupCode: string,
  existingCodes: readonly string[],
): string {
  const appSegment = applicationCode ? normalizeApplicationCode(applicationCode) : '';
  const typeSegment = resolvePackageTypeCode(packageTypeLookupCode);
  if (!appSegment || !typeSegment) {
    return 'Auto-generated on save';
  }

  const prefix = `PKG_${appSegment}_${typeSegment}_`;
  let maxSequence = 0;

  for (const existing of existingCodes) {
    const candidate = existing.trim().toUpperCase();
    if (!candidate.startsWith(prefix)) {
      continue;
    }
    const suffix = candidate.slice(prefix.length);
    if (/^\d+$/.test(suffix)) {
      const parsed = Number.parseInt(suffix, 10);
      if (parsed > maxSequence) {
        maxSequence = parsed;
      }
    }
  }

  return `${prefix}${String(maxSequence + 1).padStart(4, '0')}`;
}
