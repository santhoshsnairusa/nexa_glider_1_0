import { describe, expect, it } from 'vitest';
import { canManagePublicationStatus, getEditableStatusOptions, resolveCreateStatus } from './applicationStatusWorkflow';

const partialLookup = [
  { id: '1', code: 'DRAFT', displayName: 'Draft', sortOrder: 10, isActive: true },
  { id: '2', code: 'ACTIVE', displayName: 'Active', sortOrder: 20, isActive: true },
  { id: '3', code: 'SUSPENDED', displayName: 'Suspended', sortOrder: 40, isActive: true },
  { id: '4', code: 'RETIRED', displayName: 'Retired', sortOrder: 50, isActive: true },
];

describe('applicationStatusWorkflow', () => {
  it('resolves create checkbox state to DRAFT or ACTIVE', () => {
    expect(resolveCreateStatus(false)).toBe('DRAFT');
    expect(resolveCreateStatus(true)).toBe('ACTIVE');
  });

  it('returns only valid transitions and falls back cleanly for unseeded lookup codes', () => {
    expect(getEditableStatusOptions('DRAFT', partialLookup).map((o) => o.code)).toEqual(['DRAFT', 'ACTIVE']);
    expect(getEditableStatusOptions('ACTIVE', partialLookup)).toEqual([
      { code: 'ACTIVE', label: 'Active' },
      { code: 'SUSPENDED', label: 'Suspended' },
      { code: 'PUBLISHED', label: 'Published' },
    ]);
    expect(getEditableStatusOptions('RETIRED', partialLookup).map((o) => o.code)).toEqual(['RETIRED', 'ARCHIVED']);
    expect(getEditableStatusOptions('ARCHIVED', partialLookup).map((o) => o.code)).toEqual(['ARCHIVED']);
  });

  it('enables publication management only when status is ACTIVE or PUBLISHED', () => {
    expect(canManagePublicationStatus('DRAFT')).toBe(false);
    expect(canManagePublicationStatus('SUSPENDED')).toBe(false);
    expect(canManagePublicationStatus('DISABLED')).toBe(false);
    expect(canManagePublicationStatus('RETIRED')).toBe(false);
    expect(canManagePublicationStatus('ARCHIVED')).toBe(false);
    expect(canManagePublicationStatus('ACTIVE')).toBe(true);
    expect(canManagePublicationStatus('PUBLISHED')).toBe(true);
  });
});
