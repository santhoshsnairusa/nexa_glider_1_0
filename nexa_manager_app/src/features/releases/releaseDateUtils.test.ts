import { describe, expect, it } from 'vitest';
import { buildPlannedReleaseDateIso, normalizeReleaseTime } from './releaseDateUtils';

describe('releaseDateUtils', () => {
  it('defaults blank or missing time to 00:00:00 and normalizes HH:mm', () => {
    expect(normalizeReleaseTime('')).toBe('00:00:00');
    expect(normalizeReleaseTime(undefined)).toBe('00:00:00');
    expect(normalizeReleaseTime('14:30')).toBe('14:30:00');
    expect(normalizeReleaseTime('09:15:45')).toBe('09:15:45');
  });

  it('builds an ISO timestamp defaulting missing time to 00:00:00', () => {
    expect(buildPlannedReleaseDateIso('')).toBeNull();
    expect(buildPlannedReleaseDateIso('2026-12-20', '')).toBe(new Date('2026-12-20T00:00:00').toISOString());
    expect(buildPlannedReleaseDateIso('2026-12-20', '14:30')).toBe(new Date('2026-12-20T14:30:00').toISOString());
  });
});
