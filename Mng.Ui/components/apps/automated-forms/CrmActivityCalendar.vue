<script setup lang="ts">
import { computed, ref } from 'vue';

const props = defineProps<{
  rows: Array<Record<string, unknown>>;
}>();

const emit = defineEmits<{
  open: [row: Record<string, unknown>];
  create: [at: string];
}>();

const cursor = ref(new Date());
const weekdays = ['Pt', 'Sa', 'Ça', 'Pe', 'Cu', 'Ct', 'Pz'];

const title = computed(() => cursor.value.toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' }));

const cells = computed(() => {
  const first = new Date(cursor.value.getFullYear(), cursor.value.getMonth(), 1);
  const lead = (first.getDay() + 6) % 7;
  const start = new Date(first);
  start.setDate(1 - lead);
  return Array.from({ length: 42 }, (_, index) => {
    const day = new Date(start);
    day.setDate(start.getDate() + index);
    return day;
  });
});

function shift(months: number) {
  const next = new Date(cursor.value);
  next.setMonth(next.getMonth() + months);
  cursor.value = next;
}

function parseWhen(value: unknown): Date | null {
  if (typeof value !== 'string' || !value.trim()) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

function sameDay(left: Date, right: Date): boolean {
  return left.getFullYear() === right.getFullYear()
    && left.getMonth() === right.getMonth()
    && left.getDate() === right.getDate();
}

function eventsOn(day: Date) {
  return props.rows
    .map((row) => ({ row, at: parseWhen(row.occurredAt) }))
    .filter((item): item is { row: Record<string, unknown>; at: Date } => !!item.at && item.row.kind !== 'email' && sameDay(item.at, day))
    .sort((left, right) => left.at.getTime() - right.at.getTime());
}

function eventLabel(row: Record<string, unknown>, at: Date): string {
  const time = at.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
  const text = String(row.body || '').replace(/\s+/g, ' ').trim();
  return text ? `${time} ${text}` : time;
}

function eventColor(row: Record<string, unknown>): string {
  if (row.status === 'cancelled') return 'secondary';
  if (row.kind === 'call') return 'info';
  if (row.kind === 'note') return 'warning';
  return 'primary';
}

function inMonth(day: Date): boolean {
  return day.getMonth() === cursor.value.getMonth();
}

function atNine(day: Date): string {
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}T09:00`;
}
</script>

<template>
  <div>
    <div class="d-flex align-center ga-2 mb-3">
      <v-btn icon size="small" variant="text" @click="shift(-1)">
        <v-icon icon="mdi-chevron-left" />
      </v-btn>
      <div class="text-subtitle-1 text-capitalize">{{ title }}</div>
      <v-btn icon size="small" variant="text" @click="shift(1)">
        <v-icon icon="mdi-chevron-right" />
      </v-btn>
    </div>
    <div class="crm-activity-calendar">
      <div v-for="name in weekdays" :key="name" class="text-caption text-medium-emphasis text-center py-1">{{ name }}</div>
      <button
        v-for="day in cells"
        :key="day.toISOString()"
        type="button"
        class="crm-activity-day"
        :class="{ 'crm-activity-day--muted': !inMonth(day) }"
        @click="emit('create', atNine(day))"
      >
        <span class="text-caption">{{ day.getDate() }}</span>
        <span
          v-for="item in eventsOn(day).slice(0, 3)"
          :key="String(item.row.__dataId || item.at.toISOString())"
          class="crm-activity-event"
          :class="`text-${eventColor(item.row)}`"
          :style="item.row.status === 'cancelled' ? 'opacity: 0.45' : ''"
          @click.stop="emit('open', item.row)"
        >
          {{ eventLabel(item.row, item.at) }}
        </span>
      </button>
    </div>
  </div>
</template>

<style scoped>
.crm-activity-calendar {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 4px;
}

.crm-activity-day {
  min-height: 88px;
  padding: 4px;
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 8px;
  background: transparent;
  color: inherit;
  cursor: pointer;
}

.crm-activity-day--muted {
  opacity: 0.45;
}

.crm-activity-event {
  display: block;
  width: 100%;
  margin-top: 2px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 11px;
  line-height: 1.3;
  text-align: left;
}
</style>
