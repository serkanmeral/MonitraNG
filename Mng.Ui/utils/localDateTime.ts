const DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/;
const NAIVE_DATE_TIME = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?$/;
const UTC_MIDNIGHT = /T00:00:00(?:\.0+)?Z$/i;

function pad(value: number): string {
  return String(value).padStart(2, '0');
}

function parseInstant(value: unknown): Date | null {
  if (value instanceof Date) {
    return Number.isNaN(value.getTime()) ? null : value;
  }
  const text = String(value ?? '').trim();
  if (!text) return null;
  if (DATE_ONLY.test(text)) {
    const [year, month, day] = text.split('-').map(Number);
    return new Date(year, month - 1, day);
  }
  const date = new Date(text);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** Date-only values stay on the chosen calendar day as UTC midnight. */
export function dateOnlyToUtcIso(value?: string | null): string | null {
  const text = String(value ?? '').trim();
  if (!text) return null;
  const day = text.slice(0, 10);
  if (!DATE_ONLY.test(day)) return localDateTimeToIso(text);
  return `${day}T00:00:00.000Z`;
}

/** datetime-local or ISO value → UTC ISO string. */
export function localDateTimeToIso(value?: string | null): string | null {
  const text = String(value ?? '').trim();
  if (!text) return null;
  if (DATE_ONLY.test(text)) return dateOnlyToUtcIso(text);
  const date = parseInstant(text);
  return date ? date.toISOString() : null;
}

/** Stored instant → `datetime-local` input (`YYYY-MM-DDTHH:mm`). */
export function isoToLocalDateTimeInput(value?: string | null): string {
  const date = parseInstant(value);
  if (!date) return '';
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/** Stored value → local calendar day `YYYY-MM-DD`. */
export function isoToLocalDay(value: unknown): string {
  const text = String(value ?? '').trim();
  if (!text) return '';
  if (DATE_ONLY.test(text) || UTC_MIDNIGHT.test(text) || NAIVE_DATE_TIME.test(text) && /T00:00/.test(text)) {
    return text.slice(0, 10);
  }
  const date = parseInstant(text);
  if (!date) return DATE_ONLY.test(text.slice(0, 10)) ? text.slice(0, 10) : '';
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Stored datetime → local `HH:mm`. UTC midnight keeps `00:00` for date-only records. */
export function isoToLocalTime(value: unknown): string {
  const text = String(value ?? '').trim();
  if (!text) return '';
  if (UTC_MIDNIGHT.test(text) || (NAIVE_DATE_TIME.test(text) && /T00:00/.test(text))) return '00:00';
  const date = parseInstant(text);
  if (!date) {
    const match = text.match(/T(\d{2}:\d{2})/);
    return match?.[1] ?? '';
  }
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export function localDayAndTimeToIso(day: string, time: string): string | null {
  const datePart = day.trim();
  if (!DATE_ONLY.test(datePart)) return null;
  const clock = (time || '00:00').trim() || '00:00';
  return localDateTimeToIso(`${datePart}T${clock}`);
}

export function normalizeDateTimeFieldValue(value: unknown, withTime: boolean): unknown {
  if (value == null || value === '') return value;
  if (typeof value !== 'string') return value;
  return withTime ? localDateTimeToIso(value) : dateOnlyToUtcIso(value);
}
