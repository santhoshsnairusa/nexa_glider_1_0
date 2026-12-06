export function normalizeReleaseTime(time?: string | null): string {
  const trimmed = time?.trim() ?? '';
  if (!trimmed) return '00:00:00';
  if (/^\d{2}:\d{2}$/.test(trimmed)) return `${trimmed}:00`;
  if (/^\d{2}:\d{2}:\d{2}$/.test(trimmed)) return trimmed;
  return '00:00:00';
}

export function buildPlannedReleaseDateIso(date?: string | null, time?: string | null): string | null {
  const trimmedDate = date?.trim() ?? '';
  if (!trimmedDate) return null;

  const normalizedTime = normalizeReleaseTime(time);
  const parsed = new Date(`${trimmedDate}T${normalizedTime}`);
  if (Number.isNaN(parsed.getTime())) return null;
  return parsed.toISOString();
}
