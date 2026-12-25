<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue';
import DiFilePreviewDialog from '@/components/apps/document-intelligence/DiFilePreviewDialog.vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import DiResourceEditorDialog from '@/components/apps/document-intelligence/DiResourceEditorDialog.vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { useDiResourcePreview } from '@/composables/useDiResourcePreview';
import { usePmDate } from '@/composables/usePmDate';
import { usePanelErrorNotify } from '@/composables/useApiErrorNotify';
import { pmGetProjectPeriod, pmGetProjectPulse } from '@/services/projectManagementService';
import type { PmPeriodEvent, PmPeriodKind, PmProjectPeriod, PmProjectPulse } from '@/types/apps/projectManagement';
import { buildDiResourceUrl } from '@/utils/diResourceLink';

type Preset = 'last7' | 'last14' | 'last30' | 'thisWeek' | 'lastWeek' | 'thisMonth' | 'custom';
type Ymd = { y: number; m: number; d: number };

type DayCol = {
  ymd: string;
  weekday: string;
  dateLabel: string;
  events: PmPeriodEvent[];
  quiet: boolean;
  today: boolean;
};

const props = defineProps<{ projectId: string; compact?: boolean }>();

const emit = defineEmits<{
  navigate: [tab: string];
  'open-meeting': [id: string];
}>();

const { t, locale } = useAppI18n();
const { formatPmDate } = usePmDate();
const panelError = usePanelErrorNotify('projectManagement.errors.loadFailed');

const presets: Preset[] = ['last7', 'last14', 'last30', 'thisWeek', 'lastWeek', 'thisMonth'];
const phraseOrder: PmPeriodKind[] = ['workDone', 'meeting', 'decision', 'gate', 'file', 'statusChange', 'comment'];

const preset = ref<Preset>('last7');
const fromDate = ref('');
const toDate = ref('');
const period = ref<PmProjectPeriod | null>(null);
const pulse = ref<PmProjectPulse | null>(null);

const {
  markdownPreviewOpen,
  markdownPreviewResource,
  filePreviewOpen,
  filePreviewResource,
  editorOpen,
  editorResource,
  openResourceById,
} = useDiResourcePreview({
  onDownload: (resource) => {
    window.open(buildDiResourceUrl(resource.id), '_blank', 'noopener,noreferrer');
  },
});
const loading = ref(false);
const errorText = ref('');
const suppressDateEvent = ref(false);
const selectedWeek = ref<string | null>(null);
let requestSerial = 0;

const eventsByDay = computed(() => {
  const buckets = new Map<string, PmPeriodEvent[]>();
  for (const item of period.value?.events ?? []) {
    const key = istanbulDayKey(item.at);
    const list = buckets.get(key);
    if (list) list.push(item);
    else buckets.set(key, [item]);
  }
  return buckets;
});

const dayKeys = computed(() => eachDay(fromDate.value, toDate.value));
const useWeeks = computed(() => dayKeys.value.length > 7);

const weeks = computed(() => {
  const groups = new Map<string, string[]>();
  for (const ymd of dayKeys.value) {
    const parsed = parseYmd(ymd);
    if (!parsed) continue;
    const key = formatYmd(mondayOf(parsed));
    const list = groups.get(key);
    if (list) list.push(ymd);
    else groups.set(key, [ymd]);
  }
  return [...groups.entries()].map(([key, ymds]) => {
    const items = ymds.flatMap((ymd) => eventsByDay.value.get(ymd) ?? []);
    return {
      key,
      label: weekLabel(ymds[0], ymds[ymds.length - 1]),
      summary: compactPhrase(tally(items)),
      days: ymds.map(buildDay),
    };
  });
});

const stripDays = computed(() => {
  if (!period.value) return [];
  if (!useWeeks.value) return dayKeys.value.map(buildDay);
  return weeks.value.find((week) => week.key === selectedWeek.value)?.days ?? [];
});

const headline = computed(() => {
  if (!period.value) return '';
  const sentence = phraseOf(countsFromSummary());
  if (!sentence) return t('projectManagement.period.story.quiet');
  return t('projectManagement.period.story.lead', { sentence });
});

const stance = computed(() => {
  const current = pulse.value;
  if (!current || props.compact) return '';
  const statusKey = `projectManagement.status.${current.status}`;
  const statusLabel = t(statusKey);
  const healthKey = `projectManagement.dashboard.health.${current.health || 'ok'}`;
  const healthLabel = t(healthKey);
  const gateName = current.nextGate?.name || t('projectManagement.standing.noGate');
  return [
    statusLabel === statusKey ? current.status : statusLabel,
    `%${Math.round(current.percentComplete || 0)}`,
    healthLabel === healthKey ? current.health : healthLabel,
    daysHint(current.daysToFinish),
    gateName,
  ].filter(Boolean).join(' · ');
});

const rangeLabel = computed(() => {
  if (!fromDate.value || !toDate.value) return '';
  return `${formatPmDate(fromDate.value)} → ${formatPmDate(toDate.value)}`;
});

watch(
  () => props.projectId,
  () => {
    selectedWeek.value = null;
    void load();
  },
  { immediate: true },
);

const presetItems = computed(() => [
  ...presets.map((item) => ({ title: t(`projectManagement.period.preset.${item}`), value: item })),
  { title: t('projectManagement.period.preset.custom'), value: 'custom' as const },
]);

async function onPreset(value: unknown) {
  if (value !== 'custom' && (typeof value !== 'string' || !presets.includes(value as Preset))) return;
  const next = value as Preset;
  if (next === preset.value) return;
  preset.value = next;
  selectedWeek.value = null;
  if (next !== 'custom') {
    const range = rangeFor(next);
    await assignDates(range.fromDay, range.toDay);
  }
  void load();
}

function onFromDate(value: string | null) {
  onDateInput('from', value);
}

function onToDate(value: string | null) {
  onDateInput('to', value);
}

function onDateInput(which: 'from' | 'to', value: string | null) {
  if (suppressDateEvent.value || !value) return;
  const current = which === 'from' ? fromDate.value : toDate.value;
  if (value === current) return;
  if (which === 'from') fromDate.value = value;
  else toDate.value = value;
  preset.value = 'custom';
  selectedWeek.value = null;
  void load();
}

async function assignDates(from: string, to: string) {
  if (fromDate.value === from && toDate.value === to) return;
  suppressDateEvent.value = true;
  fromDate.value = from;
  toDate.value = to;
  await nextTick();
  suppressDateEvent.value = false;
}

function toggleWeek(key: string) {
  selectedWeek.value = selectedWeek.value === key ? null : key;
}

function buildDay(ymd: string): DayCol {
  const items = [...(eventsByDay.value.get(ymd) ?? [])].sort((left, right) => {
    if (left.at < right.at) return -1;
    if (left.at > right.at) return 1;
    return 0;
  });
  return {
    ymd,
    weekday: weekdayName(ymd, 'short'),
    dateLabel: shortDate(ymd),
    events: items,
    quiet: items.length === 0,
    today: ymd === formatYmd(istanbulToday()),
  };
}

function eventLine(item: PmPeriodEvent): string {
  const title = subject(item);
  const actor = (item.actor || '').trim();
  const detail = (item.detail || '').trim();
  const line = (key: string, params: Record<string, string>) => t(`projectManagement.period.story.line.${key}`, params);

  if (item.kind === 'workDone') {
    if (item.note === 'done') return actor ? line('doneBy', { actor, title }) : line('done', { title });
    return actor ? line('closedBy', { actor, title }) : line('closed', { title });
  }
  if (item.kind === 'meeting') {
    return item.note === 'scheduled' ? line('meetingPlanned', { title }) : line('meetingHeld', { title });
  }
  if (item.kind === 'decision') return line('decision', { title });
  if (item.kind === 'gate') {
    if (item.note === 'failed') return line('gateFailed', { title });
    if (item.note === 'waived') return line('gateWaived', { title });
    return line('gatePassed', { title });
  }
  if (item.kind === 'file') {
    return item.note === 'bound' ? line('fileBound', { title }) : line('fileAdded', { title });
  }
  if (item.kind === 'statusChange') {
    if (item.note === 'waived') return actor ? line('waivedBy', { actor, title }) : line('waived', { title });
    if (item.note === 'created') return line('created', { title });
    if (detail) return line('moved', { title, detail });
    return title;
  }
  const text = detail || title;
  return actor ? line('commentBy', { actor, text }) : line('comment', { text });
}

function subject(item: PmPeriodEvent) {
  const name = (item.title || '').trim();
  if (item.workItemKey && name) return `${item.workItemKey} ${name}`;
  if (item.workItemKey) return item.workItemKey;
  if (name) return name;
  return kindLabel(item.kind);
}

function countsFromSummary() {
  const bag = (period.value?.summary ?? {}) as Record<string, number | undefined>;
  const counts: Record<string, number> = {};
  for (const kind of phraseOrder) {
    const count = bag[kind] ?? 0;
    if (count > 0) counts[kind] = count;
  }
  return counts;
}

function tally(items: PmPeriodEvent[]) {
  const counts: Record<string, number> = {};
  for (const item of items) counts[item.kind] = (counts[item.kind] ?? 0) + 1;
  return counts;
}

function phraseOf(counts: Record<string, number>) {
  const parts = phraseOrder
    .filter((kind) => (counts[kind] ?? 0) > 0)
    .map((kind) => t(`projectManagement.period.story.phrase.${kind}`, { n: counts[kind] }));
  if (parts.length <= 1) return parts[0] ?? '';
  const last = parts[parts.length - 1];
  return `${parts.slice(0, -1).join(', ')} ${t('projectManagement.period.story.and')} ${last}`;
}

function compactPhrase(counts: Record<string, number>) {
  const parts = phraseOrder
    .filter((kind) => (counts[kind] ?? 0) > 0)
    .map((kind) => t(`projectManagement.period.story.short.${kind}`, { n: counts[kind] }));
  return parts.length ? parts.join(', ') : t('projectManagement.period.story.quietDay');
}

function kindLabel(kind: string) {
  const key = `projectManagement.period.kind.${kind}`;
  const label = t(key);
  return label === key ? kind : label;
}

function kindColor(kind: string) {
  if (kind === 'workDone') return 'success';
  if (kind === 'statusChange') return 'info';
  if (kind === 'file') return 'secondary';
  if (kind === 'meeting') return 'primary';
  if (kind === 'decision') return 'warning';
  if (kind === 'gate') return 'error';
  return 'default';
}

function kindIcon(kind: string) {
  if (kind === 'workDone') return 'mdi-check-circle-outline';
  if (kind === 'statusChange') return 'mdi-swap-horizontal';
  if (kind === 'comment') return 'mdi-comment-text-outline';
  if (kind === 'file') return 'mdi-file-outline';
  if (kind === 'meeting') return 'mdi-calendar-outline';
  if (kind === 'decision') return 'mdi-gavel';
  if (kind === 'gate') return 'mdi-flag-outline';
  return 'mdi-circle-small';
}

function formatClock(iso?: string | null) {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  return new Intl.DateTimeFormat(localeTag(), {
    timeZone: 'Europe/Istanbul',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date);
}

function meetingIdOf(item: PmPeriodEvent) {
  if (item.kind !== 'meeting') return '';
  const prefix = 'meeting:';
  return item.id.startsWith(prefix) ? item.id.slice(prefix.length) : '';
}

function canOpen(item: PmPeriodEvent) {
  if (meetingIdOf(item)) return true;
  if ((item.kind === 'file' || item.kind === 'decision') && item.resourceId) return true;
  if (item.kind === 'gate' || item.kind === 'decision') return true;
  return Boolean(eventHref(item));
}

async function activate(item: PmPeriodEvent, event?: MouseEvent) {
  const meetingId = meetingIdOf(item);
  if (meetingId) {
    emit('open-meeting', meetingId);
    return;
  }
  if ((item.kind === 'file' || item.kind === 'decision') && item.resourceId) {
    await openResourceById(item.resourceId, event);
    return;
  }
  if (item.kind === 'gate') {
    emit('navigate', 'gates');
    return;
  }
  if (item.kind === 'decision') {
    emit('navigate', 'decisions');
    return;
  }
  const href = eventHref(item);
  if (href) await navigateTo(href);
}

function daysHint(days?: number | null) {
  if (days == null) return t('projectManagement.dashboard.noFinishDate');
  if (days < 0) return t('projectManagement.dashboard.overdueDays', { n: Math.abs(days) });
  if (days === 0) return t('projectManagement.dashboard.dueToday');
  return t('projectManagement.dashboard.daysLeft', { n: days });
}

function eventHref(item: PmPeriodEvent): string | null {
  if ((item.kind === 'file' || item.kind === 'meeting' || item.kind === 'decision') && item.resourceId) {
    return `/apps/document-intelligence/r/${encodeURIComponent(item.resourceId)}`;
  }
  if (item.workItemId) {
    return `/apps/operation-core/work-items/${encodeURIComponent(item.workItemId)}/profile`;
  }
  if (item.resourceId) {
    return `/apps/document-intelligence/r/${encodeURIComponent(item.resourceId)}`;
  }
  return null;
}

async function load() {
  if (!props.projectId) return;
  const range = preset.value === 'custom'
    ? rangeFromInputs(fromDate.value, toDate.value)
    : rangeFor(preset.value);
  if (!range) {
    errorText.value = t('projectManagement.period.rangeInvalid');
    return;
  }
  if (preset.value !== 'custom') {
    await assignDates(range.fromDay, range.toDay);
  }
  const spanMs = new Date(range.toIso).getTime() - new Date(range.fromIso).getTime();
  if (spanMs > 93 * 24 * 60 * 60 * 1000) {
    errorText.value = t('projectManagement.period.tooWide');
    period.value = null;
    return;
  }

  const serial = ++requestSerial;
  loading.value = true;
  errorText.value = '';
  try {
    const [next, nextPulse] = await Promise.all([
      pmGetProjectPeriod(props.projectId, range.fromIso, range.toIso),
      props.compact
        ? Promise.resolve(null)
        : pmGetProjectPulse(props.projectId).catch(() => null),
    ]);
    if (serial !== requestSerial) return;
    period.value = next;
    pulse.value = nextPulse;
  } catch (error) {
    if (serial !== requestSerial) return;
    period.value = null;
    pulse.value = null;
    errorText.value = panelError(error);
  } finally {
    if (serial === requestSerial) loading.value = false;
  }
}

function rangeFor(next: Exclude<Preset, 'custom'>) {
  const today = istanbulToday();
  const tomorrow = addDays(today, 1);
  if (next === 'last7') return span(addDays(today, -6), tomorrow);
  if (next === 'last14') return span(addDays(today, -13), tomorrow);
  if (next === 'last30') return span(addDays(today, -29), tomorrow);
  if (next === 'thisWeek') return span(mondayOf(today), tomorrow);
  if (next === 'lastWeek') {
    const monday = mondayOf(today);
    return span(addDays(monday, -7), monday);
  }
  return span({ y: today.y, m: today.m, d: 1 }, tomorrow);
}

function rangeFromInputs(fromValue: string, toValue: string) {
  const from = parseYmd(fromValue);
  const to = parseYmd(toValue);
  if (!from || !to) return null;
  const end = addDays(to, 1);
  if (ymdIndex(end) <= ymdIndex(from)) return null;
  return span(from, end);
}

function span(start: Ymd, endExclusive: Ymd) {
  return {
    fromIso: istanbulStartIso(start),
    toIso: istanbulStartIso(endExclusive),
    fromDay: formatYmd(start),
    toDay: formatYmd(addDays(endExclusive, -1)),
  };
}

function eachDay(from: string, to: string) {
  const start = parseYmd(from);
  const end = parseYmd(to);
  if (!start || !end || ymdIndex(end) < ymdIndex(start)) return [];
  const days: string[] = [];
  let cursor = start;
  while (ymdIndex(cursor) <= ymdIndex(end) && days.length < 100) {
    days.push(formatYmd(cursor));
    cursor = addDays(cursor, 1);
  }
  return days;
}

function istanbulToday(): Ymd {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Europe/Istanbul',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(new Date());
  const pick = (type: string) => Number(parts.find((part) => part.type === type)?.value);
  return { y: pick('year'), m: pick('month'), d: pick('day') };
}

function istanbulDayKey(iso: string) {
  return new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Europe/Istanbul',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date(iso));
}

function addDays(ymd: Ymd, days: number): Ymd {
  const utc = new Date(Date.UTC(ymd.y, ymd.m - 1, ymd.d));
  utc.setUTCDate(utc.getUTCDate() + days);
  return { y: utc.getUTCFullYear(), m: utc.getUTCMonth() + 1, d: utc.getUTCDate() };
}

function mondayOf(ymd: Ymd): Ymd {
  const utc = new Date(Date.UTC(ymd.y, ymd.m - 1, ymd.d));
  const dow = utc.getUTCDay();
  const delta = dow === 0 ? -6 : 1 - dow;
  return addDays(ymd, delta);
}

function istanbulStartIso(ymd: Ymd) {
  const utcMs = Date.UTC(ymd.y, ymd.m - 1, ymd.d) - 3 * 60 * 60 * 1000;
  return new Date(utcMs).toISOString();
}

function formatYmd(ymd: Ymd) {
  return `${ymd.y}-${String(ymd.m).padStart(2, '0')}-${String(ymd.d).padStart(2, '0')}`;
}

function parseYmd(value: string): Ymd | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!match) return null;
  return { y: Number(match[1]), m: Number(match[2]), d: Number(match[3]) };
}

function ymdIndex(ymd: Ymd) {
  return ymd.y * 10000 + ymd.m * 100 + ymd.d;
}

function localeTag() {
  return locale().toLowerCase().startsWith('en') ? 'en-GB' : 'tr-TR';
}

function weekdayName(ymd: string, style: 'short' | 'long') {
  const parsed = parseYmd(ymd);
  if (!parsed) return '';
  return new Intl.DateTimeFormat(localeTag(), { weekday: style }).format(new Date(parsed.y, parsed.m - 1, parsed.d));
}

function shortDate(ymd: string) {
  const parsed = parseYmd(ymd);
  if (!parsed) return '';
  return new Intl.DateTimeFormat(localeTag(), { day: 'numeric', month: 'short' }).format(new Date(parsed.y, parsed.m - 1, parsed.d));
}

function weekLabel(from: string, to: string) {
  const start = parseYmd(from);
  const end = parseYmd(to);
  if (!start || !end) return '';
  const monthOf = (ymd: Ymd) => new Intl.DateTimeFormat(localeTag(), { month: 'long' }).format(new Date(ymd.y, ymd.m - 1, 1));
  if (start.y === end.y && start.m === end.m) {
    if (start.d === end.d) return `${start.d} ${monthOf(start)}`;
    return `${start.d}–${end.d} ${monthOf(start)}`;
  }
  if (start.y === end.y) return `${start.d} ${monthOf(start)} – ${end.d} ${monthOf(end)}`;
  return `${start.d} ${monthOf(start)} ${start.y} – ${end.d} ${monthOf(end)} ${end.y}`;
}
</script>

<template>
  <div>
    <button
      v-if="stance"
      type="button"
      class="pm-stance mb-4"
      @click="emit('navigate', 'standing')"
    >
      <span class="pm-stance__label">{{ t('projectManagement.standing.title') }}</span>
      <span>{{ stance }}</span>
    </button>

    <div v-if="!compact" class="d-flex flex-wrap align-center ga-3 mb-4">
      <v-select
        :model-value="preset"
        :items="presetItems"
        item-title="title"
        item-value="value"
        density="compact"
        variant="outlined"
        hide-details
        style="max-width: 220px"
        @update:model-value="onPreset"
      />
      <v-text-field
        v-if="preset === 'custom'"
        :model-value="fromDate"
        :label="t('projectManagement.period.from')"
        type="date"
        density="compact"
        variant="outlined"
        hide-details
        style="max-width: 170px"
        @update:model-value="onFromDate"
      />
      <v-text-field
        v-if="preset === 'custom'"
        :model-value="toDate"
        :label="t('projectManagement.period.to')"
        type="date"
        density="compact"
        variant="outlined"
        hide-details
        style="max-width: 170px"
        @update:model-value="onToDate"
      />
      <span v-if="rangeLabel" class="text-body-2 text-medium-emphasis">{{ rangeLabel }}</span>
    </div>

    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-3" />
    <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3">{{ errorText }}</v-alert>
    <v-alert v-else-if="period?.truncated" type="info" variant="tonal" density="compact" class="mb-3">
      {{ t('projectManagement.period.truncated') }}
    </v-alert>

    <p v-if="period && !errorText" class="text-body-1 font-weight-medium mb-4">{{ headline }}</p>

    <div v-if="useWeeks && period && !errorText" class="mb-3">
      <button
        v-for="week in weeks"
        :key="week.key"
        type="button"
        class="pm-week"
        :class="{ 'pm-week--open': selectedWeek === week.key }"
        @click="toggleWeek(week.key)"
      >
        <span class="pm-week__label">{{ week.label }}</span>
        <span class="pm-week__summary">{{ week.summary }}</span>
      </button>
    </div>

    <div v-if="stripDays.length" class="pm-flow">
      <section
        v-for="day in stripDays"
        :key="day.ymd"
        class="pm-flow__day"
        :class="{ 'pm-flow__day--today': day.today, 'pm-flow__day--quiet': day.quiet }"
      >
        <div class="pm-flow__date">
          <span class="pm-flow__weekday">{{ day.weekday }}</span>
          <span class="pm-flow__when">{{ day.dateLabel }}</span>
        </div>
        <div class="pm-flow__body">
          <p v-if="day.quiet" class="pm-flow__quiet">{{ t('projectManagement.period.story.quietDay') }}</p>
          <v-timeline v-else density="compact" side="end" align="start" truncate-line="both" line-inset="10">
            <v-timeline-item
              v-for="item in day.events"
              :key="item.id"
              :dot-color="kindColor(item.kind)"
              size="x-small"
            >
              <button
                type="button"
                class="pm-flow__line"
                :class="{ 'pm-flow__line--link': canOpen(item) }"
                @click="activate(item, $event)"
              >
                <v-icon :icon="kindIcon(item.kind)" :color="kindColor(item.kind)" size="16" />
                <span class="pm-flow__text">{{ eventLine(item) }}</span>
                <span class="pm-flow__clock">{{ formatClock(item.at) }}</span>
              </button>
            </v-timeline-item>
          </v-timeline>
        </div>
      </section>
    </div>

    <DiMarkdownPreviewDialog v-model="markdownPreviewOpen" :resource="markdownPreviewResource" />
    <DiFilePreviewDialog v-model="filePreviewOpen" :resource="filePreviewResource" />
    <DiResourceEditorDialog v-model="editorOpen" :resource="editorResource" />
  </div>
</template>

<style scoped>
.pm-week {
  width: 100%;
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 16px;
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 10px;
  background: rgb(var(--v-theme-surface));
  color: rgb(var(--v-theme-on-surface));
  padding: 10px 14px;
  margin-bottom: 8px;
  cursor: pointer;
}

.pm-week:hover,
.pm-week--open {
  border-color: rgb(var(--v-theme-primary));
}

.pm-week--open {
  background: rgba(var(--v-theme-primary), 0.06);
}

.pm-week__label {
  font-weight: 600;
}

.pm-week__summary {
  color: rgba(var(--v-theme-on-surface), 0.7);
  font-size: 0.875rem;
}

.pm-stance {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 2px;
  width: 100%;
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-left: 3px solid rgb(var(--v-theme-primary));
  border-radius: 10px;
  background: rgb(var(--v-theme-surface));
  color: rgb(var(--v-theme-on-surface));
  padding: 12px 16px;
  font: inherit;
  cursor: pointer;
}

.pm-stance:hover {
  border-color: rgb(var(--v-theme-primary));
}

.pm-stance__label {
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
}

.pm-flow__day {
  display: grid;
  grid-template-columns: 96px minmax(0, 1fr);
  gap: 8px 16px;
  padding: 10px 0;
  border-bottom: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}

.pm-flow__weekday {
  display: block;
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
  text-transform: capitalize;
}

.pm-flow__when {
  font-weight: 650;
}

.pm-flow__day--today .pm-flow__when {
  color: rgb(var(--v-theme-primary));
}

.pm-flow__quiet {
  margin: 2px 0 0;
  color: rgba(var(--v-theme-on-surface), 0.45);
  font-size: 0.875rem;
}

.pm-flow__body :deep(.v-timeline) {
  padding-top: 0;
}

.pm-flow__body :deep(.v-timeline-item) {
  padding-bottom: 6px;
}

.pm-flow__line {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  width: 100%;
  margin: 0;
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.pm-flow__text {
  flex: 1;
  line-height: 1.4;
}

.pm-flow__clock {
  flex: none;
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.55);
  padding-top: 2px;
}

.pm-flow__line--link:hover .pm-flow__text {
  color: rgb(var(--v-theme-primary));
}
</style>
