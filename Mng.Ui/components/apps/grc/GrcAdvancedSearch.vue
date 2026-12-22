<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import type { AfFilterColumn, AfListFilter, AfListFilterKind } from '@/utils/afListFilters';

type AdvancedRow = {
  id: number;
  field: string;
  operator: string;
  value: unknown;
};

const props = defineProps<{
  columns: AfFilterColumn[];
  relationOptionsByKey?: Record<string, { value: string; title: string }[]>;
  personOptions?: { value: string; title: string }[];
}>();

const emit = defineEmits<{
  'update:filters': [AfListFilter[]];
}>();

const panelOpen = ref(false);
const rows = ref<AdvancedRow[]>([]);
let rowSeq = 0;

const OPERATORS: Record<AfListFilterKind, { value: string; title: string }[]> = {
  text: [
    { value: 'contains', title: 'İçerir' },
    { value: 'eq', title: 'Eşittir' },
    { value: 'ne', title: 'Eşit değildir' },
    { value: 'startsWith', title: 'İle başlar' },
    { value: 'endsWith', title: 'İle biter' },
  ],
  number: [],
  bool: [],
  date: [],
  select: [
    { value: 'in', title: 'Şunlardan biri' },
    { value: 'nin', title: 'Hiçbiri' },
    { value: 'eq', title: 'Eşittir' },
    { value: 'ne', title: 'Eşit değildir' },
  ],
  relation: [
    { value: 'in', title: 'Şunlardan biri' },
    { value: 'nin', title: 'Hiçbiri' },
    { value: 'eq', title: 'Eşittir' },
    { value: 'ne', title: 'Eşit değildir' },
  ],
  person: [
    { value: 'eq', title: 'Eşittir' },
    { value: 'ne', title: 'Eşit değildir' },
  ],
  group: [],
};

const columnByKey = computed(() => new Map(props.columns.map((column) => [column.key, column])));
const fieldOptions = computed(() => props.columns.map((column) => ({ value: column.key, title: column.label })));

function kindOf(field: string): AfListFilterKind | null {
  return columnByKey.value.get(field)?.kind ?? null;
}

function operatorOptions(field: string) {
  const kind = kindOf(field);
  return kind ? OPERATORS[kind] : [];
}

function isMulti(operator: string) {
  return operator === 'in' || operator === 'nin';
}

function optionsFor(field: string) {
  const kind = kindOf(field);
  if (kind === 'select') return columnByKey.value.get(field)?.selectItems ?? [];
  if (kind === 'relation') return props.relationOptionsByKey?.[field] ?? [];
  if (kind === 'person') return props.personOptions ?? [];
  return [];
}

function addRow() {
  panelOpen.value = true;
  rows.value.push({ id: ++rowSeq, field: '', operator: '', value: null });
}

function removeRow(id: number) {
  rows.value = rows.value.filter((row) => row.id !== id);
}

function onFieldChange(row: AdvancedRow) {
  const kind = kindOf(row.field);
  row.operator = kind ? OPERATORS[kind][0]?.value || '' : '';
  row.value = kind && (kind === 'select' || kind === 'relation') && isMulti(row.operator) ? [] : kind === 'text' ? '' : null;
}

function onOperatorChange(row: AdvancedRow) {
  const kind = kindOf(row.field);
  if (kind === 'select' || kind === 'relation') {
    row.value = isMulti(row.operator) ? [] : null;
  }
}

function clearAll() {
  rows.value = [];
}

function buildFilters(): AfListFilter[] {
  const out: AfListFilter[] = [];
  for (const row of rows.value) {
    const kind = kindOf(row.field);
    if (!kind || !row.operator) continue;
    let value = '';
    if ((kind === 'select' || kind === 'relation') && isMulti(row.operator)) {
      const ids = Array.isArray(row.value) ? (row.value as string[]).filter(Boolean) : [];
      if (!ids.length) continue;
      value = ids.join(',');
    } else {
      value = typeof row.value === 'string' ? row.value.trim() : String(row.value ?? '').trim();
      if (!value) continue;
    }
    out.push({ field: row.field, operator: row.operator, value });
  }
  return out;
}

const activeCount = computed(() => buildFilters().length);

watch(rows, () => emit('update:filters', buildFilters()), { deep: true });

defineExpose({ clearAll });
</script>

<template>
  <div class="mb-4">
    <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-2">
      <div class="text-caption font-weight-medium d-flex align-center ga-1">
        <v-icon icon="mdi-tune-variant" size="18" />
        Gelişmiş arama
        <v-chip v-if="activeCount" size="x-small" color="primary" variant="flat" class="ml-1">{{ activeCount }}</v-chip>
      </div>
      <div class="d-flex align-center ga-1">
        <v-btn size="x-small" variant="text" class="text-none" :prepend-icon="panelOpen ? 'mdi-chevron-up' : 'mdi-chevron-down'" @click="panelOpen = !panelOpen">
          {{ panelOpen ? 'Gelişmiş aramayı gizle' : 'Gelişmiş arama' }}
        </v-btn>
        <v-btn v-if="activeCount" size="x-small" variant="text" class="text-none" @click="clearAll">Koşulları temizle</v-btn>
      </div>
    </div>
    <v-expand-transition>
      <div v-show="panelOpen" class="grc-advanced-search pa-3 rounded-lg">
        <p class="text-caption text-medium-emphasis mb-2">Tüm koşullar birlikte uygulanır.</p>
        <p v-if="!rows.length" class="text-caption text-disabled mb-2">Henüz koşul yok. Filtrelemek için koşul ekleyin.</p>
        <v-row v-for="row in rows" :key="row.id" dense align="center" class="mb-1">
          <v-col cols="12" sm="4" md="3">
            <v-select
              v-model="row.field"
              :items="fieldOptions"
              item-title="title"
              item-value="value"
              label="Alan"
              placeholder="Alan seç"
              variant="outlined"
              density="compact"
              hide-details
              @update:model-value="onFieldChange(row)"
            />
          </v-col>
          <v-col cols="12" sm="3" md="3">
            <v-select
              v-model="row.operator"
              :items="operatorOptions(row.field)"
              item-title="title"
              item-value="value"
              label="Operatör"
              variant="outlined"
              density="compact"
              hide-details
              :disabled="!row.field"
              @update:model-value="onOperatorChange(row)"
            />
          </v-col>
          <v-col cols="11" sm="4" md="5">
            <v-autocomplete
              v-if="(kindOf(row.field) === 'relation' || kindOf(row.field) === 'person' || kindOf(row.field) === 'select') && isMulti(row.operator)"
              v-model="row.value"
              :items="optionsFor(row.field)"
              item-title="title"
              item-value="value"
              label="Değer"
              variant="outlined"
              density="compact"
              hide-details
              multiple
              chips
              closable-chips
              clearable
            />
            <v-autocomplete
              v-else-if="kindOf(row.field) === 'relation' || kindOf(row.field) === 'person' || kindOf(row.field) === 'select'"
              v-model="row.value"
              :items="optionsFor(row.field)"
              item-title="title"
              item-value="value"
              label="Değer"
              variant="outlined"
              density="compact"
              hide-details
              clearable
              auto-select-first
            />
            <v-text-field
              v-else
              v-model="row.value"
              label="Değer"
              variant="outlined"
              density="compact"
              hide-details
              :disabled="!row.field"
            />
          </v-col>
          <v-col cols="1" class="d-flex justify-center">
            <v-btn icon="mdi-close" variant="text" size="small" density="comfortable" @click="removeRow(row.id)" />
          </v-col>
        </v-row>
        <v-btn size="small" variant="tonal" color="primary" class="text-none mt-1" prepend-icon="mdi-plus" @click="addRow">
          Koşul ekle
        </v-btn>
      </div>
    </v-expand-transition>
  </div>
</template>

<style scoped>
.grc-advanced-search {
  background-color: rgba(var(--v-theme-primary), 0.04);
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}
</style>
