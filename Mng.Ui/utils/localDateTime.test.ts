import assert from 'node:assert/strict';
import test from 'node:test';
import {
  dateOnlyToUtcIso,
  isoToLocalDateTimeInput,
  isoToLocalDay,
  isoToLocalTime,
  localDateTimeToIso,
  localDayAndTimeToIso,
} from './localDateTime.ts';

test('local datetime-local becomes UTC ISO', () => {
  const iso = localDateTimeToIso('2026-11-02T09:30');
  assert.ok(iso);
  assert.match(iso, /Z$/);
  assert.equal(isoToLocalDateTimeInput(iso), '2026-11-02T09:30');
});

test('already zoned ISO stays the same instant', () => {
  assert.equal(localDateTimeToIso('2026-11-03T06:30:00.000Z'), '2026-11-03T06:30:00.000Z');
});

test('date-only stays on the chosen calendar day', () => {
  assert.equal(dateOnlyToUtcIso('2026-12-11'), '2026-12-11T00:00:00.000Z');
  assert.equal(isoToLocalDay('2026-12-11T00:00:00.000Z'), '2026-12-11');
  assert.equal(isoToLocalTime('2026-12-11T00:00:00.000Z'), '00:00');
});

test('local day and time round-trip through ISO', () => {
  const iso = localDayAndTimeToIso('2026-11-13', '17:00');
  assert.ok(iso);
  assert.equal(isoToLocalDay(iso), '2026-11-13');
  assert.equal(isoToLocalTime(iso), '17:00');
});
