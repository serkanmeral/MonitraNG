<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import DynamicFormField from '@/components/apps/automated-forms/DynamicFormField.vue';
import { useDatasetStore } from '@/stores/apps/dataset';
import { fetchFromDataGateway } from '@/services/apiService';
import { parseAfStaticSelectItems } from '@/utils/afFormFieldPresentation';
import { formatTrDisplayDate } from '@/utils/trDisplayDate';
import { PlusIcon, EditIcon, XIcon, CheckIcon } from 'vue-tabler-icons';

const props = defineProps<{
  parentId: string;
  header: Record<string, unknown>;
  hideTitle?: boolean;
  locked?: boolean;
  config: {
    dataset: string;
    linkField: string;
    title?: string;
    allowWhen?: { field: string; equals: string };
    editWhen?: { field: string; equals: string };
    columns?: Array<{ field: string; title?: string; displayField?: string; format?: string }>;
    visibleFields?: string[];
    readonlyFields?: string[];
    groupOrder?: string[];
    fieldLayout?: Record<string, { columnSpan?: number; group?: string; textWidget?: 'text' | 'textarea' | 'richtext'; hint?: string }>;
    relationFieldConfig?: Record<string, { idField?: string; displayField?: string }>;
  };
}>();

const emit = defineEmits<{
  changed: [];
  editing: [open: boolean];
  preview: [file: unknown];
}>();

const datasetStore = useDatasetStore();
const dataset = ref<any>(null);
const lines = ref<any[]>([]);
const loading = ref(false);
const errorText = ref('');
const dialogOpen = ref(false);
const dialogMode = ref<'create' | 'edit'>('create');
const dialogId = ref<string | null>(null);
const dialogData = ref<Record<string, any>>({});
const dialogError = ref('');
const dialogSaving = ref(false);
const dialogLocked = ref(false);
const vatRates = ref<Record<string, number>>({});
const vatRatesReady = ref(false);

const title = computed(() => props.config.title || 'Kalemler');
const canAdd = computed(() => {
  if (props.locked) return false;
  const rule = props.config.allowWhen;
  if (!rule?.field) return true;
  return String(props.header?.[rule.field] ?? '') === String(rule.equals ?? '');
});

const editorFields = computed(() => {
  const names = props.config.visibleFields || [];
  const fields = dataset.value?.fields || [];
  return names
    .map((name) => fields.find((field: { name: string }) => field.name === name))
    .filter(Boolean);
});

const editorForm = computed(() => ({
  formConfig: { fieldLayout: props.config.fieldLayout || {} },
}));

const editorGroups = computed(() => {
  const groups: Record<string, any[]> = {};
  const ungrouped: any[] = [];
  for (const field of editorFields.value) {
    const name = props.config.fieldLayout?.[field.name]?.group || '';
    if (!name) ungrouped.push(field);
    else {
      if (!groups[name]) groups[name] = [];
      groups[name].push(field);
    }
  }
  const result: Array<{ name: string; fields: any[] }> = [];
  const seen = new Set<string>();
  for (const name of props.config.groupOrder || []) {
    if (groups[name]) {
      result.push({ name, fields: groups[name] });
      seen.add(name);
    }
  }
  for (const name of Object.keys(groups)) {
    if (!seen.has(name)) result.push({ name, fields: groups[name] });
  }
  if (ungrouped.length) result.push({ name: '', fields: ungrouped });
  return result;
});

function columnSpan(name: string) {
  const span = Number(props.config.fieldLayout?.[name]?.columnSpan);
  if (!span || span < 1) return 6;
  return Math.min(12, span);
}

watch(dialogOpen, (open) => emit('editing', open));

watch(
  () => [dialogOpen.value, dialogLocked.value, dialogData.value.talepTutari, dialogData.value.kdvOranId, vatRatesReady.value],
  () => previewVat()
);

watch(
  () => [props.parentId, props.config.dataset],
  () => {
    loadLines();
  },
  { immediate: true }
);

function rowsOf(payload: any): any[] {
  if (Array.isArray(payload)) return payload;
  if (Array.isArray(payload?.data)) return payload.data;
  if (Array.isArray(payload?.items)) return payload.items;
  return [];
}

async function loadLines() {
  if (!props.parentId || !props.config.dataset) return;
  loading.value = true;
  errorText.value = '';
  try {
    if (!dataset.value) {
      dataset.value = await datasetStore.fetchDatasetByName(props.config.dataset);
    }
    const filter = `${props.config.linkField}:eq:${props.parentId}`;
    const url =
      `/api/v1/data/${encodeURIComponent(props.config.dataset)}` +
      `?skip=0&limit=100&expand=true&filter=${encodeURIComponent(filter)}`;
    lines.value = rowsOf(await fetchFromDataGateway(url, 'GET'));
  } catch (error: any) {
    errorText.value = error?.message || 'Kalemler yüklenemedi.';
    lines.value = [];
  } finally {
    loading.value = false;
  }
}

function fieldByName(name: string) {
  return (dataset.value?.fields || []).find((field: { name: string }) => field.name === name);
}

function cellText(row: any, column: { field: string; displayField?: string; format?: string }) {
  const field = fieldByName(column.field);
  const value = row?.[column.field];
  if (value == null || value === '') return '—';
  if (column.format === 'currency' || field?.fieldType === 'number') {
    const number = Number(value);
    if (!Number.isNaN(number) && column.format === 'currency') {
      return `${new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(number)} ₺`;
    }
  }
  if (field?.fieldType === 'datetime') return formatTrDisplayDate(value) || String(value);
  if (field?.fieldType === 'select') {
    const match = parseAfStaticSelectItems(field).find((item) => item.value === value);
    return match?.label || String(value);
  }
  if (typeof value === 'object' && !Array.isArray(value)) {
    const display = column.displayField || 'ad';
    return String(value[display] || value.ad || value.no || value.__dataId || '—');
  }
  return String(value);
}

function fileItems(row: any, column: { field: string; format?: string }) {
  const field = fieldByName(column.field);
  if (field?.fieldType !== 'file' && column.format !== 'files') return null;
  const value = row?.[column.field];
  if (value == null || value === '') return [];
  return (Array.isArray(value) ? value : [value]).filter(Boolean);
}

function filePath(file: any) {
  if (typeof file === 'string') return file.trim();
  if (file && typeof file.path === 'string') return file.path.trim();
  return '';
}

function fileLabel(file: any) {
  if (file && typeof file === 'object' && file.file_name) {
    const base = String(file.file_name);
    const ext = typeof file.file_ext === 'string' ? file.file_ext : '';
    if (!ext) return base;
    const suffix = ext.startsWith('.') ? ext : `.${ext}`;
    return base.toLowerCase().endsWith(suffix.toLowerCase()) ? base : base + suffix;
  }
  const path = filePath(file);
  return path.split('/').pop() || 'Dosya';
}

function openFilePreview(file: any) {
  if (!filePath(file)) return;
  emit('preview', file);
}

function storedValue(field: any, value: any) {
  if (value && typeof value === 'object' && !Array.isArray(value)) {
    if (field.fieldType === 'relation') return value.__dataId || value.id || null;
    if (field.fieldType === 'persons') return value.id || value.userId || value.__dataId || null;
  }
  return value ?? (field.isArray ? [] : null);
}

function round2(value: number) {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}

async function loadVatRates() {
  if (vatRatesReady.value) return;
  try {
    const rows = rowsOf(await fetchFromDataGateway('/api/v1/data/masraf_kdv_oranlari?skip=0&limit=50', 'GET'));
    const map: Record<string, number> = {};
    for (const row of rows) {
      const rate = Number(row?.oran);
      if (row?.__dataId && !Number.isNaN(rate)) map[row.__dataId] = rate;
    }
    vatRates.value = map;
  } catch {
    vatRates.value = {};
  } finally {
    vatRatesReady.value = true;
  }
}

function previewVat() {
  if (!dialogOpen.value || dialogLocked.value) return;
  const raw = dialogData.value.talepTutari;
  if (raw == null || raw === '' || Number.isNaN(Number(raw))) {
    dialogData.value.matrah = null;
    dialogData.value.kdvTutari = null;
    return;
  }
  const rateId = dialogData.value.kdvOranId;
  if (rateId && !vatRatesReady.value) return;
  const rate = rateId ? vatRates.value[rateId] ?? 0 : 0;
  const net = round2(Number(raw) / (1 + rate / 100));
  dialogData.value.matrah = net;
  dialogData.value.kdvTutari = round2(Number(raw) - net);
}

function openCreate() {
  dialogMode.value = 'create';
  dialogId.value = null;
  dialogLocked.value = false;
  dialogError.value = '';
  const data: Record<string, any> = { [props.config.linkField]: props.parentId };
  for (const field of editorFields.value) {
    if (field.defaultValue !== undefined && field.defaultValue !== null) data[field.name] = field.defaultValue;
    else if (field.fieldType === 'bool') data[field.name] = false;
    else if (field.isArray) data[field.name] = [];
    else data[field.name] = null;
  }
  data[props.config.linkField] = props.parentId;
  if (data.durum == null) data.durum = 'taslak';
  dialogData.value = data;
  dialogOpen.value = true;
  loadVatRates();
}

function openLine(row: any) {
  const rule = props.config.editWhen;
  dialogLocked.value = !!props.locked || (!!rule?.field && String(row?.[rule.field] ?? '') !== String(rule.equals ?? ''));
  dialogMode.value = 'edit';
  dialogId.value = row.__dataId;
  dialogError.value = '';
  const data: Record<string, any> = {};
  for (const field of editorFields.value) {
    data[field.name] = storedValue(field, row[field.name]);
  }
  data[props.config.linkField] = props.parentId;
  dialogData.value = data;
  dialogOpen.value = true;
  if (!dialogLocked.value) loadVatRates();
}

function isReadonly(name: string) {
  return dialogLocked.value || (props.config.readonlyFields || []).includes(name);
}

async function saveLine() {
  if (dialogLocked.value) return;
  dialogSaving.value = true;
  dialogError.value = '';
  try {
    const payload: Record<string, any> = { [props.config.linkField]: props.parentId };
    for (const field of editorFields.value) {
      if (field.fieldType === 'incremental') continue;
      let value = dialogData.value[field.name];
      if (field.isArray) payload[field.name] = Array.isArray(value) ? value : [];
      else if (value === '' && !field.mandatory) payload[field.name] = null;
      else payload[field.name] = value;
    }
    const base = `/api/v1/data/${encodeURIComponent(props.config.dataset)}`;
    if (dialogMode.value === 'create') await fetchFromDataGateway(base, 'POST', payload);
    else await fetchFromDataGateway(`${base}/${encodeURIComponent(dialogId.value || '')}`, 'PUT', payload);
    dialogOpen.value = false;
    await loadLines();
    emit('changed');
  } catch (error: any) {
    dialogError.value = error?.data?.error?.message || error?.message || 'Kalem yazılamadı.';
  } finally {
    dialogSaving.value = false;
  }
}
</script>

<template>
  <v-card variant="outlined" class="mt-2" rounded="lg">
    <v-card-title class="d-flex align-center pa-4">
      <span v-if="!hideTitle" class="text-h6">{{ title }}</span>
      <v-spacer />
      <v-btn v-if="canAdd" color="primary" variant="flat" @click="openCreate">
        <PlusIcon size="18" class="mr-2" />
        Yeni kalem
      </v-btn>
    </v-card-title>
    <v-card-text class="pt-0">
      <p v-if="!canAdd" class="text-body-2 text-medium-emphasis mb-3">
        Bu masraf taslak değil. Kalemler burada görünür. Yeni kalem taslak masrafa eklenir.
      </p>
      <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3">{{ errorText }}</v-alert>
      <div v-if="loading" class="text-body-2">Kalemler yükleniyor.</div>
      <p v-else-if="lines.length === 0" class="text-body-2 text-medium-emphasis mb-0">Bu masrafın kalemi yok.</p>
      <v-table v-else density="comfortable">
        <thead>
          <tr>
            <th v-for="column in config.columns || []" :key="column.field">{{ column.title || column.field }}</th>
            <th class="text-right">İşlem</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in lines" :key="row.__dataId">
            <td v-for="column in config.columns || []" :key="column.field">
              <template v-if="fileItems(row, column)">
                <span v-if="fileItems(row, column)!.length === 0" class="text-medium-emphasis">—</span>
                <div v-else class="d-flex flex-wrap ga-1">
                  <v-chip
                    v-for="(file, index) in fileItems(row, column)!.slice(0, 2)"
                    :key="index"
                    size="small"
                    variant="tonal"
                    color="primary"
                    class="cursor-pointer"
                    :title="fileLabel(file)"
                    @click.stop="openFilePreview(file)"
                  >
                    <v-icon icon="mdi-file" size="14" class="mr-1" />
                    <span class="text-truncate" style="max-width: 140px">{{ fileLabel(file) }}</span>
                  </v-chip>
                  <v-chip
                    v-if="fileItems(row, column)!.length > 2"
                    size="small"
                    variant="outlined"
                    class="cursor-pointer"
                    :title="'Kalan dosyalar kalemin içinde'"
                    @click.stop="openLine(row)"
                  >
                    +{{ fileItems(row, column)!.length - 2 }}
                  </v-chip>
                </div>
              </template>
              <template v-else>{{ cellText(row, column) }}</template>
            </td>
            <td class="text-right">
              <v-btn icon size="small" variant="text" :title="canAdd ? 'Düzenle' : 'Aç'" @click="openLine(row)">
                <EditIcon size="18" />
              </v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card-text>
  </v-card>

  <v-dialog v-model="dialogOpen" max-width="1040" persistent scrollable>
    <v-card>
      <v-card-title class="pa-4 bg-primary text-white">
        {{ dialogMode === 'create' ? 'Yeni kalem' : 'Kalem' }}
      </v-card-title>
      <v-card-text class="pa-5">
        <v-alert v-if="dialogLocked" type="info" variant="tonal" density="compact" class="mb-4">
          Bu kalem taslak değil. Onaydayken kalem değişmez.
        </v-alert>
        <v-alert v-if="dialogError" type="error" variant="tonal" density="compact" class="mb-4">{{ dialogError }}</v-alert>
        <div v-for="group in editorGroups" :key="group.name || 'alan'" class="mb-2">
          <h3 v-if="group.name" class="text-subtitle-1 font-weight-medium mb-2">{{ group.name }}</h3>
          <p v-if="group.name === 'Hesap'" class="text-body-2 text-medium-emphasis mb-3">
            Talep tutarı, fişte gördüğünüz KDV dahil toplamdır. Matrah, bu toplamdan KDV ayrıldıktan sonra kalan tutardır.
            KDV tutarı ise toplamın içindeki vergidir. Matrahı ve KDV tutarını siz yazmazsınız; talep tutarı ile oran değişince hesaplanır.
          </p>
          <v-row>
            <v-col v-for="field in group.fields" :key="field.name" cols="12" :md="columnSpan(field.name)">
              <DynamicFormField
                :field="field"
                v-model="dialogData[field.name]"
                :readonly="isReadonly(field.name)"
                :disabled="dialogSaving"
                :relation-config="config.relationFieldConfig?.[field.name]"
                :dataset-name="config.dataset"
                :form="editorForm"
                :text-widget="config.fieldLayout?.[field.name]?.textWidget"
              />
            </v-col>
          </v-row>
        </div>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="outlined" :disabled="dialogSaving" @click="dialogOpen = false">
          <XIcon size="18" class="mr-2" />
          Kapat
        </v-btn>
        <v-btn v-if="!dialogLocked" color="primary" variant="flat" :loading="dialogSaving" @click="saveLine">
          <CheckIcon size="18" class="mr-2" />
          Kaydet
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
