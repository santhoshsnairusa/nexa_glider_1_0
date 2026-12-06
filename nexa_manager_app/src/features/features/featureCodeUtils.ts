import type { FeatureRecord, FeatureSuggestionRecord } from './featureTypes';

export const FEATURE_TYPES = [
  'BOOLEAN',
  'NUMERIC_LIMIT',
  'STORAGE_LIMIT',
  'USER_LIMIT',
  'USAGE_LIMIT',
  'TEXT_VALUE',
  'UNLIMITED',
  'FEATURE',
  'MODULE',
  'SUB_FEATURE',
  'SERVICE',
  'APPLICATION',
  'CATEGORY',
] as const;

const FEATURE_TYPE_PREFIXES: Record<string, string> = {
  BOOLEAN: 'BOOL',
  NUMERIC_LIMIT: 'NUM',
  STORAGE_LIMIT: 'STOR',
  USER_LIMIT: 'USER',
  USAGE_LIMIT: 'USAG',
  TEXT_VALUE: 'TEXT',
  UNLIMITED: 'UNLM',
  FEATURE: 'FEAT',
  MODULE: 'MOD',
  SUB_FEATURE: 'SUBF',
  SERVICE: 'SERV',
  APPLICATION: 'APP',
  CATEGORY: 'CAT',
};

export function getFeatureTypePrefix(featureType: string): string {
  const normalized = (featureType || 'BOOLEAN').trim().toUpperCase();
  if (normalized in FEATURE_TYPE_PREFIXES) {
    return FEATURE_TYPE_PREFIXES[normalized];
  }

  const letters = normalized.replace(/[^A-Z]/g, '');
  if (letters.length >= 4) {
    return letters.slice(0, 4);
  }
  if (letters.length >= 3) {
    return letters;
  }
  return 'FEAT';
}

export function generateFeatureCode(featureType: string, existingCodes: readonly string[]): string {
  const prefix = getFeatureTypePrefix(featureType);
  const prefixWithDash = `${prefix}-`;
  let maxNumber = 0;

  for (const existing of existingCodes) {
    const candidate = existing.trim().toUpperCase();
    if (!candidate.startsWith(prefixWithDash)) {
      continue;
    }
    const suffix = candidate.slice(prefixWithDash.length);
    if (/^\d+$/.test(suffix)) {
      const parsed = Number.parseInt(suffix, 10);
      if (parsed > maxNumber) {
        maxNumber = parsed;
      }
    }
  }

  return `${prefix}-${String(maxNumber + 1).padStart(4, '0')}`;
}

export function mergeFeatureSuggestions(
  suggestions: readonly FeatureSuggestionRecord[],
  appFeatures: readonly FeatureRecord[],
  featureType: string,
): FeatureSuggestionRecord[] {
  const normalizedType = featureType.trim().toUpperCase();
  const seen = new Map<string, FeatureSuggestionRecord>();

  const add = (item: FeatureSuggestionRecord) => {
    const name = item.featureName.trim();
    if (!name) {
      return;
    }
    const key = name.toLowerCase();
    if (!seen.has(key)) {
      seen.set(key, { ...item, featureName: name });
    }
  };

  for (const suggestion of suggestions) {
    if (suggestion.featureType.trim().toUpperCase() === normalizedType) {
      add(suggestion);
    }
  }

  for (const feature of appFeatures) {
    if (feature.status !== 'RETIRED' && feature.featureType.trim().toUpperCase() === normalizedType) {
      add({
        featureName: feature.featureName,
        description: feature.description ?? undefined,
        featureType: feature.featureType,
        category: feature.category,
        defaultUnit: feature.defaultUnit ?? undefined,
      });
    }
  }

  return Array.from(seen.values()).sort((left, right) => left.featureName.localeCompare(right.featureName));
}
