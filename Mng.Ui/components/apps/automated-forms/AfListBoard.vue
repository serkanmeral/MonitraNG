<script setup lang="ts">
import { computed, ref, watch } from 'vue';

export interface AfBoardColumn {
  value: string;
  label: string;
}

const props = defineProps<{
  items: Record<string, unknown>[];
  columns: AfBoardColumn[];
  groupField: string;
  titleField: string;
  amountField?: string | null;
  subtitleField?: string | null;
  otherLabel?: string;
  editable?: boolean;
}>();

const emit = defineEmits<{
  edit: [item: Record<string, unknown>];
  move: [payload: { item: Record<string, unknown>; value: string }];
}>();

const OTHER = '__other__';
const localItems = ref<Record<string, Record<string, unknown>[]>>({});
const dragSource = ref<string | null>(null);

function groupValue(row: Record<string, unknown>) {
  const value = row?.[props.groupField];
  if (value == null || value === '') return '';
  return String(value);
}

function rowId(row: Record<string, unknown>) {
  return String(row.__dataId ?? row.dataId ?? '');
}

function rebuild() {
  const known = new Set(props.columns.map((column) => column.value));
  const next: Record<string, Record<string, unknown>[]> = {};
  for (const column of props.columns) next[column.value] = [];
  next[OTHER] = [];
  for (const row of props.items) {
    const value = groupValue(row);
    const key = known.has(value) ? value : OTHER;
    next[key].push(row);
  }
  localItems.value = next;
}

watch(
  () =>
    `${props.groupField}|${props.columns.map((column) => column.value).join(',')}|${props.items
      .map((row) => `${rowId(row)}:${groupValue(row)}`)
      .join(',')}`,
  rebuild,
  { immediate: true }
);

const showOther = computed(() => (localItems.value[OTHER]?.length ?? 0) > 0);
const visibleColumns = computed(() => {
  const columns = [...props.columns];
  if (showOther.value) columns.push({ value: OTHER, label: props.otherLabel || 'Diğer' });
  return columns;
});

function columnRows(value: string) {
  return localItems.value[value] || [];
}

function amountOf(row: Record<string, unknown>) {
  if (!props.amountField) return 0;
  const number = Number(row[props.amountField]);
  return Number.isFinite(number) ? number : 0;
}

function money(value: number) {
  return `${new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value)} ₺`;
}

function columnSum(value: string) {
  return columnRows(value).reduce((sum, row) => sum + amountOf(row), 0);
}

function titleOf(row: Record<string, unknown>) {
  const value = row[props.titleField];
  return value == null || value === '' ? '—' : String(value);
}

function subtitleOf(row: Record<string, unknown>) {
  if (!props.subtitleField) return '';
  const value = row[props.subtitleField];
  if (value && typeof value === 'object' && !Array.isArray(value)) {
    const record = value as Record<string, unknown>;
    return String(record.name || record.ad || record.subject || record.__dataId || '');
  }
  return value == null || value === '' ? '' : String(value);
}

function onDragStart(value: string) {
  dragSource.value = value;
}

function onColumnChange(target: string, event: { added?: { element: Record<string, unknown> } }) {
  const item = event?.added?.element;
  if (!item) return;
  const from = dragSource.value;
  dragSource.value = null;
  if (!from || from === target || target === OTHER) return;
  emit('move', { item, value: target });
}
</script>

<template>
  <div class="af-board">
    <div v-for="column in visibleColumns" :key="column.value" class="af-board-col">
      <div class="af-board-head">
        <div class="text-subtitle-2">{{ column.label }}</div>
        <div class="text-caption text-medium-emphasis">
          {{ columnRows(column.value).length }}
          <span v-if="amountField"> · {{ money(columnSum(column.value)) }}</span>
        </div>
      </div>
      <draggable
        class="af-board-drop"
        :list="localItems[column.value]"
        group="af-dataset-board"
        :animation="160"
        :disabled="editable === false || column.value === OTHER"
        item-key="__dataId"
        ghost-class="af-board-ghost"
        @start="onDragStart(column.value)"
        @change="onColumnChange(column.value, $event)"
      >
        <template #item="{ element }">
          <v-card
            class="af-board-card"
            rounded="lg"
            border
            @click="emit('edit', element)"
          >
            <v-card-text class="py-3">
              <div class="text-body-2 font-weight-medium">{{ titleOf(element) }}</div>
              <div v-if="subtitleOf(element)" class="text-caption text-medium-emphasis mt-1">{{ subtitleOf(element) }}</div>
              <div v-if="amountField" class="text-caption mt-2">{{ money(amountOf(element)) }}</div>
            </v-card-text>
          </v-card>
        </template>
      </draggable>
    </div>
  </div>
</template>

<style scoped>
.af-board {
  display: flex;
  gap: 12px;
  overflow-x: auto;
  padding-bottom: 8px;
}

.af-board-col {
  flex: 0 0 280px;
  min-height: 240px;
  background: rgba(var(--v-theme-on-surface), 0.04);
  border-radius: 12px;
  padding: 12px;
}

.af-board-head {
  margin-bottom: 12px;
}

.af-board-drop {
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-height: 160px;
}

.af-board-card {
  cursor: pointer;
}

.af-board-ghost {
  opacity: 0.45;
}
</style>
