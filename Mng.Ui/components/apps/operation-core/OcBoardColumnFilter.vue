<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useAppI18n } from '@/composables/useAppI18n';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import type { OcBoardFilterColumn } from '@/components/apps/operation-core/OcBoardListFilters.vue';
import type { OcBoardListFilter } from '@/types/apps/operationCore';
import { collectPersonIdsFromValue } from '@/utils/ocPersonPicker';

const props = defineProps<{
  column: OcBoardFilterColumn;
  filters: OcBoardListFilter[];
  options: { value: string; title: string }[];
  tagOptions: string[];
}>();

const emit = defineEmits<{
  apply: [OcBoardListFilter[]];
  open: [];
}>();

const { t } = useAppI18n();

const menuOpen = ref(false);
const selectedIds = ref<string[]>([]);
const textValue = ref('');
const personValue = ref<unknown>(null);
const groupValue = ref<unknown>(null);
const tagsValue = ref<string[]>([]);
const fromValue = ref('');
const toValue = ref('');

const active = computed(() => props.filters.length > 0);
const kind = computed(() => props.column.kind);
const isChoice = computed(() =>
  kind.value === 'state' || kind.value === 'priority' || kind.value === 'type' || kind.value === 'relation'
);
const isRange = computed(() => kind.value === 'date' || kind.value === 'number');

watch(menuOpen, (open) => {
  if (!open) return;
  hydrate();
  emit('open');
});

function valueOf(operator: string): string {
  return props.filters.find((row) => row.operator === operator)?.value ?? '';
}

function splitIds(raw: string): string[] {
  return raw.split(',').map((part) => part.trim()).filter((part) => part.length > 0);
}

function toLocalInput(iso: string): string {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function toIso(local: string): string | null {
  const trimmed = local.trim();
  if (!trimmed) return null;
  const date = new Date(trimmed);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

function hydrate() {
  const choice = splitIds(valueOf('in') || valueOf('eq'));
  selectedIds.value = choice;
  textValue.value = valueOf('contains') || valueOf('eq') || valueOf('startsWith') || valueOf('endsWith');
  personValue.value = valueOf('eq') || null;
  groupValue.value = splitIds(valueOf('in') || valueOf('eq'));
  tagsValue.value = splitIds(valueOf('in'));
  if (kind.value === 'date') {
    fromValue.value = toLocalInput(valueOf('gte') || valueOf('gt'));
    toValue.value = toLocalInput(valueOf('lte') || valueOf('lt'));
  } else {
    fromValue.value = valueOf('gte') || valueOf('gt');
    toValue.value = valueOf('lte') || valueOf('lt');
  }
}

function apply() {
  const field = props.column.key;
  const next: OcBoardListFilter[] = [];
  if (isChoice.value) {
    const ids = selectedIds.value.filter(Boolean);
    if (ids.length) next.push({ field, operator: 'in', value: ids.join(',') });
  } else if (kind.value === 'tags') {
    const tags = tagsValue.value.map((tag) => tag.trim()).filter((tag) => tag.length > 0);
    if (tags.length) next.push({ field, operator: 'in', value: tags.join(',') });
  } else if (kind.value === 'person') {
    const id = collectPersonIdsFromValue(personValue.value)[0];
    if (id) next.push({ field, operator: 'eq', value: id });
  } else if (kind.value === 'group') {
    const ids = collectPersonIdsFromValue(groupValue.value);
    if (ids.length) next.push({ field, operator: 'in', value: ids.join(',') });
  } else if (kind.value === 'date') {
    const from = toIso(fromValue.value);
    const to = toIso(toValue.value);
    if (from) next.push({ field, operator: 'gte', value: from });
    if (to) next.push({ field, operator: 'lte', value: to });
  } else if (kind.value === 'number') {
    const from = fromValue.value.trim();
    const to = toValue.value.trim();
    if (from) next.push({ field, operator: 'gte', value: from });
    if (to) next.push({ field, operator: 'lte', value: to });
  } else {
    const text = textValue.value.trim();
    if (text) next.push({ field, operator: 'contains', value: text });
  }
  emit('apply', next);
  menuOpen.value = false;
}

function clearFilter() {
  emit('apply', []);
  menuOpen.value = false;
}
</script>

<template>
  <v-menu
    v-model="menuOpen"
    location="bottom end"
    :close-on-content-click="false"
  >
    <template #activator="{ props: menuProps }">
      <v-btn
        v-bind="menuProps"
        :icon="active ? 'mdi-filter' : 'mdi-filter-outline'"
        :color="active ? 'primary' : undefined"
        variant="text"
        size="x-small"
        density="compact"
        class="oc-col-filter"
        :aria-label="t('operationCore.board.filters.column.filter')"
        :title="t('operationCore.board.filters.column.filter')"
        @click.stop
      />
    </template>
    <v-card class="oc-col-filter__card pa-3" @click.stop>
      <div class="text-subtitle-2 mb-2">{{ column.label }}</div>
      <v-select
        v-if="isChoice"
        v-model="selectedIds"
        :items="options"
        item-title="title"
        item-value="value"
        :label="t('operationCore.board.filters.advanced.value')"
        variant="outlined"
        density="compact"
        hide-details
        multiple
        chips
        closable-chips
        clearable
      />
      <v-combobox
        v-else-if="kind === 'tags'"
        v-model="tagsValue"
        :items="tagOptions"
        :label="t('operationCore.board.filters.advanced.value')"
        variant="outlined"
        density="compact"
        hide-details
        multiple
        chips
        closable-chips
        clearable
      />
      <MngDirectoryPickerField
        v-else-if="kind === 'person'"
        v-model="personValue"
        entity="user"
        :label="t('operationCore.board.filters.advanced.value')"
        density="compact"
        variant="outlined"
        hide-details
      />
      <MngDirectoryPickerField
        v-else-if="kind === 'group'"
        v-model="groupValue"
        entity="group"
        multiple
        :label="t('operationCore.board.filters.advanced.value')"
        density="compact"
        variant="outlined"
        hide-details
      />
      <div v-else-if="isRange" class="d-flex flex-column ga-2">
        <v-text-field
          v-model="fromValue"
          :type="kind === 'date' ? 'datetime-local' : 'number'"
          :label="t('operationCore.board.filters.column.from')"
          variant="outlined"
          density="compact"
          hide-details
        />
        <v-text-field
          v-model="toValue"
          :type="kind === 'date' ? 'datetime-local' : 'number'"
          :label="t('operationCore.board.filters.column.to')"
          variant="outlined"
          density="compact"
          hide-details
        />
      </div>
      <v-text-field
        v-else
        v-model="textValue"
        :label="t('operationCore.board.filters.containsPlaceholder')"
        variant="outlined"
        density="compact"
        hide-details
        @keydown.enter.prevent="apply"
      />
      <div class="d-flex justify-end ga-1 mt-3">
        <v-btn size="small" variant="text" class="text-none" @click="clearFilter">
          {{ t('operationCore.board.filters.column.clear') }}
        </v-btn>
        <v-btn size="small" color="primary" variant="flat" class="text-none" @click="apply">
          {{ t('operationCore.board.filters.column.apply') }}
        </v-btn>
      </div>
    </v-card>
  </v-menu>
</template>

<style scoped>
.oc-col-filter {
  margin-inline-start: 2px;
}

.oc-col-filter__card {
  width: 280px;
}
</style>
