<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import DynamicFormField from '@/components/apps/automated-forms/DynamicFormField.vue';
import CrmActivityCalendar from '@/components/apps/automated-forms/CrmActivityCalendar.vue';
import LinkedDatasetDocuments from '@/components/apps/automated-forms/LinkedDatasetDocuments.vue';
import DiFilePreviewDialog from '@/components/apps/document-intelligence/DiFilePreviewDialog.vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import DiResourceEditorDialog from '@/components/apps/document-intelligence/DiResourceEditorDialog.vue';
import { useDatasetStore } from '@/stores/apps/dataset';
import { fetchFromDataGateway } from '@/services/apiService';
import {
  diCreateFolder,
  diDeleteResourceLink,
  diDownloadResource,
  diGetById,
  diGetChildren,
  diGetLinkedResourcesForDatasetRow,
} from '@/services/documentIntelligenceService';
import { DI_RESOURCE_TYPE, type DiLinkedResource, type DiResource } from '@/types/apps/documentIntelligence';
import { isDiOfficeEditable } from '@/utils/diFilePreview';
import { parseAfStaticSelectItems } from '@/utils/afFormFieldPresentation';
import { formatTrDisplayDate } from '@/utils/trDisplayDate';
import { normalizeDateTimeFieldValue } from '@/utils/localDateTime';
import { PlusIcon, EditIcon, XIcon, CheckIcon } from 'vue-tabler-icons';
import { useFieldLabel } from '@/composables/useFieldLabel';
import { openDiResourceInNewTab } from '@/utils/diResourceLink';
import { createCrmMeetingMinutes } from '@/utils/crmMeetingMinutes';
import { ocRichTextToPlainText, sanitizeOcRichHtml } from '@/utils/ocRichText';
import type { AfChoiceWidget, AfTextWidget } from '@/utils/afFormFieldPresentation';

const props = defineProps<{
  parentId: string;
  header: Record<string, unknown>;
  hideTitle?: boolean;
  locked?: boolean;
  userId?: string;
  formCode?: string;

  config: {
    dataset: string;
    linkField: string;
    title?: string;
    allowWhen?: { field: string; equals: string };
    editWhen?: { field: string; equals: string };
    lockWithHeader?: boolean;
    columns?: Array<{
      field: string;
      title?: string;
      displayField?: string;
      format?: string;
      chipColor?: string;
      chipVariant?: 'tonal' | 'outlined' | 'flat';
      colors?: Record<string, string>;
      labelFields?: string[];
      lookupDataset?: string;
    }>;
    visibleFields?: string[];
    readonlyFields?: string[];
    groupOrder?: string[];
    fieldLayout?: Record<string, {
      columnSpan?: number;
      group?: string;
      textWidget?: AfTextWidget;
      choiceWidget?: AfChoiceWidget;
      hint?: string;
      showWhen?: { field: string; equals: string };
    }>;
    relationFieldConfig?: Record<string, {
      idField?: string;
      displayField?: string;
      filterField?: string;
      filterFrom?: string;
      filter?: string;
      labelFields?: string[];
      subtitleField?: string;
      codeField?: string;
    }>;
    minutes?: {
      whenField: string;
      whenValue: string;
      doneField?: string;
      doneValue?: string;
      pageField: string;
      placeField?: string;
      peopleField?: string;
      accountField: string;
      folderName: string;
    };
    rejectReason?: { field: string; when?: { field: string; equals: string }; summaryTab?: string };
    key?: string;
    presentation?: 'table' | 'timeline';
    calendar?: boolean;
    sortField?: string;
    addLabel?: string;
    emptyText?: string;
    defaultsFromParent?: string[];
    userFields?: string[];
    documents?: {
      rootFolderId: string;
      assetField: string;
      assetLabelField: string;
      slipLabelField: string;
      idField: string;
      title?: string;
      hint?: string;
    };
  };
}>();

const emit = defineEmits<{
  changed: [];
  editing: [open: boolean];
  preview: [file: unknown];
  sharedReason: [text: string];
}>();

const datasetStore = useDatasetStore();
const { getConfigText, getOptionLabel } = useFieldLabel();
const nuxtApp = useNuxtApp();
const t = (key: string) => {
  const i18n = nuxtApp.vueApp.config.globalProperties.$i18n;
  return i18n?.t?.(key) || i18n?.global?.t?.(key) || key;
};
const textOf = (value?: string | null) => getConfigText(props.formCode, value);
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
const brandNames = ref<Record<string, string>>({});
const lookupNames = ref<Record<string, Record<string, string>>>({});
const deleteTarget = ref<any>(null);
const deleteBusy = ref(false);
const lineLinks = ref<Record<string, DiLinkedResource[]>>({});
const linkBusyId = ref<string | null>(null);
const linkPreviewBusyId = ref<string | null>(null);
const linkFilePreviewOpen = ref(false);
const linkFilePreviewResource = ref<DiResource | null>(null);
const linkEditorOpen = ref(false);
const linkEditorResource = ref<DiResource | null>(null);
const linkMarkdownOpen = ref(false);
const linkMarkdownResource = ref<DiResource | null>(null);

const title = computed(() => textOf(props.config.title) || 'Kalemler');
const addLabel = computed(() => textOf(props.config.addLabel) || 'Yeni kalem');
const emptyText = computed(() => textOf(props.config.emptyText) || 'Bu masrafın kalemi yok.');
const isTimeline = computed(() => props.config.presentation === 'timeline');
const lineView = ref<'list' | 'calendar'>('list');
const openedAt = ref('');
const openedPostpone = ref(0);
const visibleLines = computed(() => {
  if (!isTimeline.value) return lines.value;
  const field = props.config.sortField || 'occurredAt';
  return [...lines.value].sort((a, b) => String(b?.[field] ?? '').localeCompare(String(a?.[field] ?? '')));
});
function headerClosed() {
  if (!props.config.lockWithHeader) return false;
  const rule = props.config.allowWhen;
  if (!rule?.field) return false;
  return String(props.header?.[rule.field] ?? '') !== String(rule.equals ?? '');
}

const canAdd = computed(() => {
  if (props.locked || headerClosed()) return false;
  const rule = props.config.allowWhen;
  if (!rule?.field) return true;
  return String(props.header?.[rule.field] ?? '') === String(rule.equals ?? '');
});

const configuredFields = computed(() => {
  const names = props.config.visibleFields || [];
  const fields = dataset.value?.fields || [];
  return names
    .map((name) => fields.find((field: { name: string }) => field.name === name))
    .filter(Boolean);
});

function fieldVisible(name: string) {
  if ((name === 'outcome' || name === 'score') && dialogData.value?.kind === 'email') return false;
  const rule = props.config.fieldLayout?.[name]?.showWhen;
  if (!rule?.field) return true;
  return String(dialogData.value?.[rule.field] ?? '') === String(rule.equals ?? '');
}

const emailStatusChoices = [
  { value: 'planned', title: 'Gönderilmedi' },
  { value: 'done', title: 'Gönderildi' },
  { value: 'cancelled', title: 'İptal' },
];

const editorFields = computed(() =>
  configuredFields.value.filter((field: { name: string }) =>
    (field.name !== props.config.rejectReason?.field || lineRejected(dialogData.value)) && fieldVisible(field.name)
  )
);

function relationId(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (value && typeof value === 'object' && !Array.isArray(value)) {
    const row = value as Record<string, unknown>;
    return String(row.__dataId || row.dataId || row.id || '').trim();
  }
  return '';
}

function takenAssetIds(): string[] {
  const current = dialogId.value || '';
  return lines.value
    .filter((row) => String(row?.__dataId || '') !== current)
    .map((row) => relationId(row?.demirbasId))
    .filter(Boolean);
}

function relationConfigFor(name: string) {
  const config = props.config.relationFieldConfig?.[name];
  if (!config) return undefined;
  let next = config;
  const source = config.filterFrom;
  const field = config.filterField;
  if (source && field) {
    const value = String(dialogData.value?.[source] ?? '').trim();
    next = { ...config, filter: `${field}:eq:${value || '__none__'}` };
  }
  if (name !== 'demirbasId') return next;
  const taken = takenAssetIds();
  if (!taken.length) return next;
  const base = next.filter?.trim();
  const exclude = `__dataId:nin:[${taken.join(',')}]`;
  return { ...next, filter: base ? `${base},${exclude}` : exclude };
}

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

watch(dialogOpen, (open) => {
  if (!open) void loadLineLinks();
});

function linkLabel(item: DiLinkedResource): string {
  return item.title?.trim() || item.name?.trim() || item.resourceId;
}

function linksFor(row: any): DiLinkedResource[] {
  const id = String(row?.__dataId || '').trim();
  return id ? lineLinks.value[id] || [] : [];
}

async function loadLineLinks() {
  if (!props.config.documents) {
    lineLinks.value = {};
    return;
  }
  const dataset = props.config.dataset;
  const entries = await Promise.all(
    lines.value.map(async (row) => {
      const id = String(row?.__dataId || '').trim();
      if (!id) return ['', []] as const;
      try {
        const result = await diGetLinkedResourcesForDatasetRow(dataset, id);
        return [id, result.items] as const;
      } catch {
        return [id, []] as const;
      }
    }),
  );
  const next: Record<string, DiLinkedResource[]> = {};
  for (const [id, items] of entries) {
    if (id) next[id] = [...items];
  }
  lineLinks.value = next;
}

async function viewLineLink(item: DiLinkedResource) {
  const resourceId = item.resourceId?.trim();
  if (!resourceId) return;
  linkPreviewBusyId.value = item.linkId;
  errorText.value = '';
  try {
    const resource = await diGetById(resourceId);
    if (resource.type === DI_RESOURCE_TYPE.markdown) {
      linkMarkdownResource.value = resource;
      linkMarkdownOpen.value = true;
      return;
    }
    if (resource.type === DI_RESOURCE_TYPE.file && isDiOfficeEditable(resource)) {
      linkEditorResource.value = resource;
      linkEditorOpen.value = true;
      return;
    }
    linkFilePreviewResource.value = resource;
    linkFilePreviewOpen.value = true;
  } catch (error: any) {
    errorText.value = error?.message || 'Belge açılamadı.';
  } finally {
    linkPreviewBusyId.value = null;
  }
}

async function downloadLineLink(resource: DiResource) {
  const { blob, fileName } = await diDownloadResource(resource.id, resource.fileName || resource.name);
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName || resource.fileName || resource.name || 'dosya';
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}

async function removeLine(row: any) {
  const id = String(row?.__dataId || '').trim();
  if (!id || !canAdd.value) return;
  deleteBusy.value = true;
  errorText.value = '';
  try {
    for (const item of linksFor(row)) {
      const linkId = item.linkId?.trim();
      if (linkId) await diDeleteResourceLink(linkId);
    }
    await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(props.config.dataset)}/${encodeURIComponent(id)}`,
      'DELETE',
    );
    deleteTarget.value = null;
    await loadLines();
    emit('changed');
  } catch (error: any) {
    errorText.value = error?.message || 'Satır silinemedi.';
  } finally {
    deleteBusy.value = false;
  }
}

async function unlinkLineDocument(row: any, item: DiLinkedResource) {
  if (!canAdd.value) return;
  const lineId = String(row?.__dataId || '').trim();
  const linkId = item.linkId?.trim();
  if (!lineId || !linkId) return;
  linkBusyId.value = linkId;
  errorText.value = '';
  try {
    await diDeleteResourceLink(linkId);
    lineLinks.value = {
      ...lineLinks.value,
      [lineId]: (lineLinks.value[lineId] || []).filter((link) => link.linkId !== linkId),
    };
  } catch (error: any) {
    errorText.value = error?.message || 'Belge bağı kaldırılamadı.';
  } finally {
    linkBusyId.value = null;
  }
}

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
    if ((props.config.columns || []).some((column) => column.labelFields?.includes('markaId'))) {
      await loadBrandNames();
    }
    const lookupDatasets = [...new Set(
      (props.config.columns || []).map((column) => column.lookupDataset).filter(Boolean),
    )] as string[];
    await Promise.all(lookupDatasets.map((name) => loadLookupNames(name)));
    await loadLineLinks();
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

function lineRejected(row: any) {
  const rule = props.config.rejectReason?.when;
  if (!rule?.field) return false;
  return String(row?.[rule.field] ?? '') === String(rule.equals ?? '');
}

function rejectText(row: any) {
  const name = props.config.rejectReason?.field;
  if (!name || !lineRejected(row)) return '';
  return String(row?.[name] ?? '').trim();
}

const sharedRejectReason = computed(() => {
  if (!props.config.rejectReason?.field) return '';
  const rejected = lines.value.filter((row) => lineRejected(row));
  if (!rejected.length) return '';
  const reasons = rejected.map((row) => rejectText(row));
  if (reasons.some((text) => !text)) return '';
  return reasons.every((text) => text === reasons[0]) ? reasons[0] : '';
});

watch(sharedRejectReason, (text) => emit('sharedReason', text), { immediate: true });

async function loadLookupNames(datasetName: string) {
  if (lookupNames.value[datasetName]) return;
  const rows = rowsOf(
    await fetchFromDataGateway(`/api/v1/data/${encodeURIComponent(datasetName)}?limit=500&expand=false`, 'GET'),
  );
  const map: Record<string, string> = {};
  for (const row of rows) {
    const id = String(row?.__dataId || row?.dataId || '').trim();
    const name = String(row?.ad || row?.name || row?.unvan || row?.kod || '').trim();
    if (id && name) map[id] = name;
  }
  lookupNames.value = { ...lookupNames.value, [datasetName]: map };
}

function cellRaw(row: any, field: string): unknown {
  if (!field.includes('.')) return row?.[field];
  let current: unknown = row;
  for (const part of field.split('.')) {
    if (!current || typeof current !== 'object') return undefined;
    current = (current as Record<string, unknown>)[part];
  }
  return current;
}

async function loadBrandNames() {
  if (Object.keys(brandNames.value).length) return;
  const rows = rowsOf(await fetchFromDataGateway('/api/v1/data/zimmet_markalar?limit=500&expand=false', 'GET'));
  const map: Record<string, string> = {};
  for (const row of rows) {
    const id = String(row?.__dataId || row?.dataId || '').trim();
    const name = String(row?.ad || '').trim();
    if (id && name) map[id] = name;
  }
  brandNames.value = map;
}

function relationPart(value: unknown): string {
  if (typeof value === 'string') {
    const text = value.trim();
    if (!text) return '';
    if (brandNames.value[text]) return brandNames.value[text];
    if (/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(text)) return '';
    if (/^[a-f0-9]{24}$/i.test(text)) return '';
    return text;
  }
  if (value && typeof value === 'object' && !Array.isArray(value)) {
    const row = value as Record<string, unknown>;
    for (const key of ['ad', 'name', 'unvan', 'title']) {
      if (typeof row[key] === 'string' && row[key].trim()) return row[key].trim();
    }
  }
  return '';
}

function cellText(row: any, column: { field: string; displayField?: string; format?: string; labelFields?: string[]; lookupDataset?: string }) {
  const field = fieldByName(column.field);
  const value = cellRaw(row, column.field);
  if (column.lookupDataset) {
    if (value && typeof value === 'object' && !Array.isArray(value)) {
      const named = (value as Record<string, unknown>).ad || (value as Record<string, unknown>).name;
      return named ? String(named) : '—';
    }
    const id = typeof value === 'string' ? value.trim() : '';
    return (id && lookupNames.value[column.lookupDataset]?.[id]) || '—';
  }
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
    return match ? getOptionLabel(props.config.dataset, column.field, match.value, match.label) : String(value);
  }
  if (Array.isArray(value) || field?.fieldType === 'persons') {
    const list = Array.isArray(value) ? value : [value];
    const text = list.map((item) => personLabel(item)).filter(Boolean).join(', ');
    return text || '—';
  }
  if (typeof value === 'object' && !Array.isArray(value)) {
    if (column.labelFields?.length) {
      const text = column.labelFields.map((name) => relationPart(value[name])).filter(Boolean).join(' ');
      if (text) return text;
    }
    const display = column.displayField || 'ad';
    return String(value[display] || value.ad || value.no || value.__dataId || '—');
  }
  const text = String(value);
  return /<[a-z][\s\S]*>/i.test(text) ? (ocRichTextToPlainText(text) || '—') : text;
}

function choiceChip(row: any, column: { field: string; colors?: Record<string, string> }) {
  const value = cellRaw(row, column.field);
  if (value == null || value === '') return null;
  const code = String(value);
  const field = fieldByName(column.field);
  const match = field?.fieldType === 'select'
    ? parseAfStaticSelectItems(field).find((item) => item.value === code)
    : undefined;
  const label = match
    ? getOptionLabel(props.config.dataset, column.field, match.value, match.label)
    : code;
  return { label, color: column.colors?.[code] || 'primary' };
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

function personIdOf(value: any): string {
  if (value == null || value === '') return '';
  if (typeof value === 'string') return value.trim();
  if (typeof value === 'object') return String(value.id || value.userId || value.__dataId || '').trim();
  return String(value).trim();
}

function personLabel(value: any): string {
  if (value == null || value === '') return '';
  if (typeof value !== 'object') return String(value).trim();
  const row = value as Record<string, unknown>;
  const display = row.displayName || row.DisplayName;
  if (typeof display === 'string' && display.trim()) return display.trim();
  const first = String(row.firstName || row.FirstName || '').trim();
  const last = String(row.lastName || row.LastName || '').trim();
  const name = `${first} ${last}`.trim();
  if (name) return name;
  return String(row.username || row.userName || row.name || row.__dataId || '').trim();
}

function storedValue(field: any, value: any) {
  if (field.fieldType === 'persons' && field.isArray) {
    const list = Array.isArray(value) ? value : value ? [value] : [];
    return list.map((item) => personIdOf(item)).filter(Boolean);
  }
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

function parentValue(name: string) {
  const value = props.header?.[name];
  if (value && typeof value === 'object' && !Array.isArray(value)) {
    const row = value as Record<string, unknown>;
    return row.__dataId || row.id || row.dataId || null;
  }
  return value ?? null;
}

function openCreate(at?: string) {
  dialogMode.value = 'create';
  dialogId.value = null;
  dialogLocked.value = false;
  dialogError.value = '';
  const data: Record<string, any> = { [props.config.linkField]: props.parentId };
  for (const field of configuredFields.value) {
    if (field.defaultValue !== undefined && field.defaultValue !== null) data[field.name] = field.defaultValue;
    else if (field.fieldType === 'bool') data[field.name] = false;
    else if (field.isArray) data[field.name] = [];
    else data[field.name] = null;
  }
  data[props.config.linkField] = props.parentId;
  for (const name of props.config.defaultsFromParent || []) {
    data[name] = parentValue(name);
  }
  if (props.userId) {
    for (const name of props.config.userFields || []) {
      if (data[name] == null || data[name] === '') data[name] = props.userId;
    }
  }
  if (data.durum == null && fieldByName('durum')) data.durum = 'taslak';
  if (typeof at === 'string' && at.trim()) data.occurredAt = at;
  if (fieldByName('status')) data.status = data.kind === 'meeting' || data.kind === 'email' ? 'planned' : (data.status || 'done');
  openedAt.value = typeof at === 'string' ? at : '';
  openedPostpone.value = 0;
  dialogData.value = data;
  dialogOpen.value = true;
  loadVatRates();
}

function openLine(row: any, viewOnly = false) {
  const rule = props.config.editWhen;
  dialogLocked.value = viewOnly || !!props.locked || headerClosed() || (!!rule?.field && String(row?.[rule.field] ?? '') !== String(rule.equals ?? ''));
  dialogMode.value = 'edit';
  dialogId.value = row.__dataId;
  dialogError.value = '';
  const data: Record<string, any> = {};
  for (const field of configuredFields.value) {
    data[field.name] = storedValue(field, row[field.name]);
  }
  data[props.config.linkField] = props.parentId;
  const pageField = props.config.minutes?.pageField;
  if (pageField) data[pageField] = row[pageField] ?? null;
  openedAt.value = String(row?.occurredAt || '');
  openedPostpone.value = Number(row?.postponeCount) || 0;
  if (fieldByName('fizikiDurum') && (data.fizikiDurum == null || data.fizikiDurum === '')) data.fizikiDurum = 'saglam';
  dialogData.value = data;
  dialogOpen.value = true;
  if (!dialogLocked.value) loadVatRates();
}

watch(() => dialogData.value.kind, (kind) => {
  if (!dialogOpen.value || dialogMode.value !== 'create' || !fieldByName('status')) return;
  dialogData.value.status = kind === 'meeting' || kind === 'email' ? 'planned' : 'done';
});

function statusLabel(row: any): string {
  const value = String(row?.status || '');
  if (String(row?.kind || '') === 'email') {
    if (value === 'done') return 'Gönderildi';
    if (value === 'planned') return 'Gönderilmedi';
  }
  const field = fieldByName('status');
  if (!field || !value) return '';
  const match = parseAfStaticSelectItems(field).find((item) => item.value === value);
  return match ? getOptionLabel(props.config.dataset, 'status', match.value, match.label) : value;
}

function optionLabel(row: any, name: string): string {
  const value = String(row?.[name] || '');
  const field = fieldByName(name);
  if (!field || !value) return '';
  const match = parseAfStaticSelectItems(field).find((item) => item.value === value);
  return match ? getOptionLabel(props.config.dataset, name, match.value, match.label) : value;
}

function postponeCount(row: any): number {
  const count = Number(row?.postponeCount);
  return Number.isFinite(count) && count > 0 ? count : 0;
}

function sameInstant(left: string, right: string): boolean {
  const a = Date.parse(left);
  const b = Date.parse(right);
  if (Number.isNaN(a) || Number.isNaN(b)) return left.trim() === right.trim();
  return Math.abs(a - b) < 60_000;
}

function statusColor(row: any): string {
  if (row?.status === 'planned') return 'info';
  if (row?.status === 'cancelled') return 'secondary';
  return 'success';
}

function timelineCaption(row: any) {
  const columns = (props.config.columns || []).slice(0, 2);
  return columns
    .map((column) => cellText(row, column))
    .filter((text) => text && text !== '—')
    .join(' · ');
}

function timelineBody(row: any) {
  const column = (props.config.columns || [])[2];
  return column ? cellText(row, column) : '';
}

function timelineHtml(row: any) {
  const column = (props.config.columns || [])[2];
  const raw = column ? row?.[column.field] : '';
  return typeof raw === 'string' ? raw : '';
}

function timelineIsRich(row: any) {
  return /<[a-z][\s\S]*>/i.test(timelineHtml(row));
}

function timelineRich(row: any) {
  return sanitizeOcRichHtml(timelineHtml(row));
}

function isReadonly(name: string) {
  return dialogLocked.value || (props.config.readonlyFields || []).includes(name);
}

const captureLines = computed(() => {
  const documents = props.config.documents;
  if (!documents || !dialogOpen.value || !dialogId.value) return [] as { label: string; value: string }[];
  const row = lines.value.find((item) => String(item?.__dataId || '') === dialogId.value);
  if (!row) return [];
  const result: { label: string; value: string }[] = [];
  const typeColumn = (props.config.columns || []).find((column) => column.field.endsWith('urunGrubuId'));
  if (typeColumn) {
    const typeName = cellText(row, typeColumn);
    if (typeName && typeName !== '—') result.push({ label: 'Ürün türü', value: typeName });
  }
  const asset = row[documents.assetField];
  if (asset && typeof asset === 'object') {
    const record = asset as Record<string, unknown>;
    const name = [relationPart(record.markaId), typeof record.model === 'string' ? record.model.trim() : ''].filter(Boolean).join(' ');
    if (name) result.push({ label: 'Demirbaş', value: name });
    const serial = typeof record.seriNo === 'string' ? record.seriNo.trim() : '';
    if (serial) result.push({ label: 'Seri no', value: serial });
    const assetNo = typeof record[documents.assetLabelField] === 'string' ? record[documents.assetLabelField].trim() : '';
    if (assetNo) result.push({ label: 'Demirbaş no', value: assetNo });
  }
  const slipNo = textValue(props.header?.[documents.slipLabelField]);
  if (slipNo) result.push({ label: 'Fiş no', value: slipNo });
  return result;
});

function textValue(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (value && typeof value === 'object') {
    const row = value as Record<string, unknown>;
    const id = row.__dataId ?? row.dataId ?? row.id;
    return typeof id === 'string' ? id.trim() : '';
  }
  return '';
}

function recordId(raw: unknown): string {
  const row = Array.isArray(raw) ? raw[0] : raw;
  if (!row || typeof row !== 'object') return '';
  const direct = textValue((row as Record<string, unknown>).__dataId ?? (row as Record<string, unknown>).dataId);
  if (direct) return direct;
  for (const key of ['data', 'item', 'result']) {
    const nested = (row as Record<string, unknown>)[key];
    if (nested && typeof nested === 'object') {
      const id = recordId(nested);
      if (id) return id;
    }
  }
  return '';
}

function minutesIdOf(row: any): string {
  return textValue(row?.[props.config.minutes?.pageField || '']);
}

async function childFolder(parentId: string, name: string): Promise<string> {
  const listed = await diGetChildren(parentId, { limit: 500 });
  const found = listed.items.find(
    (item) => item.type === DI_RESOURCE_TYPE.folder && item.name === name,
  );
  if (found?.id) return found.id;
  const created = await diCreateFolder({ name, parentId });
  if (!created.id) throw new Error('Klasör açılmadı.');
  return created.id;
}

async function prepareLineFolder(): Promise<string | null> {
  const documents = props.config.documents;
  const lineId = dialogId.value?.trim();
  if (!documents?.rootFolderId || !lineId) return null;
  const stored = String(dialogData.value[documents.idField] || '').trim();
  if (stored) {
    try {
      await diGetById(stored);
      return stored;
    } catch {
      // The stored folder is gone. Open it again.
    }
  }
  const assetId = textValue(dialogData.value[documents.assetField]);
  const slipNo = textValue(props.header?.[documents.slipLabelField]);
  if (!assetId || !slipNo) throw new Error('Belge klasörü için demirbaş ve fiş numarası gerekir.');
  const asset = await fetchFromDataGateway(
    `/api/v1/data/zimmet_demirbaslar/${encodeURIComponent(assetId)}?expand=false`,
    'GET',
  );
  const assetRow = (Array.isArray(asset) ? asset[0] : asset) as Record<string, unknown>;
  const nested = assetRow?.data && typeof assetRow.data === 'object' ? assetRow.data as Record<string, unknown> : assetRow;
  const assetNo = textValue(nested?.[documents.assetLabelField]);
  if (!assetNo) throw new Error('Demirbaş numarası okunamadı.');
  const assetFolder = await childFolder(documents.rootFolderId, assetNo);
  const slipFolder = await childFolder(assetFolder, slipNo);
  await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(props.config.dataset)}/${encodeURIComponent(lineId)}`,
    'PUT',
    { [documents.idField]: slipFolder },
  );
  dialogData.value[documents.idField] = slipFolder;
  return slipFolder;
}

async function saveLine() {
  if (dialogLocked.value) return;
  if (fieldByName('fizikiDurum')) {
    const condition = String(dialogData.value.fizikiDurum || '').trim();
    if (!condition) {
      dialogError.value = 'Fiziki durum seçin.';
      return;
    }
    const note = ocRichTextToPlainText(String(dialogData.value.durumNotu || ''));
    if ((condition === 'hasarli' || condition === 'eksik') && !note) {
      dialogError.value = 'Hasarlı veya eksik parçada durum notu yazın.';
      return;
    }
  }
  if (fieldByName('demirbasId')) {
    const assetId = relationId(dialogData.value.demirbasId);
    if (assetId && takenAssetIds().includes(assetId)) {
      dialogError.value = 'Bu demirbaş fişte zaten var.';
      return;
    }
  }
  dialogSaving.value = true;
  dialogError.value = '';
  try {
    const payload: Record<string, any> = { [props.config.linkField]: props.parentId };
    for (const field of editorFields.value) {
      if (field.fieldType === 'incremental') continue;
      let value = dialogData.value[field.name];
      if (field.isArray) payload[field.name] = Array.isArray(value) ? value : [];
      else if (value === '' && !field.mandatory) payload[field.name] = null;
      else if (field.fieldType === 'datetime' || field.fieldType === 'date') {
        const showTime = field.fieldType === 'datetime' && field.datetimeOptions?.showTime !== false;
        payload[field.name] = normalizeDateTimeFieldValue(value, showTime);
      }
      else payload[field.name] = value;
    }
    const minutes = props.config.minutes;
    if (minutes && payload[minutes.whenField] !== minutes.whenValue) {
      if (minutes.placeField) payload[minutes.placeField] = null;
      if (minutes.peopleField) payload[minutes.peopleField] = [];
      if (fieldByName('agenda')) payload.agenda = null;
    }
    if (fieldByName('outcome') && payload.status !== 'done') {
      payload.outcome = null;
      payload.score = null;
    }
    if (fieldByName('postponeCount')) {
      if (dialogMode.value === 'create') payload.postponeCount = 0;
      else if (payload.status === 'planned' && !sameInstant(String(payload.occurredAt || ''), openedAt.value)) {
        payload.postponeCount = openedPostpone.value + 1;
      }
    }
    const base = `/api/v1/data/${encodeURIComponent(props.config.dataset)}`;
    let savedId = dialogId.value || '';
    if (dialogMode.value === 'create') savedId = recordId(await fetchFromDataGateway(base, 'POST', payload));
    else await fetchFromDataGateway(`${base}/${encodeURIComponent(savedId)}`, 'PUT', payload);
    const pageField = minutes?.pageField || '';
    const done = !minutes?.doneField || payload[minutes.doneField] === (minutes.doneValue || 'done');
    const needsPage = !!minutes
      && payload[minutes.whenField] === minutes.whenValue
      && done
      && !textValue(dialogData.value[pageField]);
    if (needsPage && minutes && savedId) {
      try {
        const pageId = await createCrmMeetingMinutes({
          accountId: textValue(payload[minutes.accountField]),
          opportunityId: props.config.linkField === 'opportunityId' ? props.parentId : '',
          occurredAt: payload.occurredAt,
          place: payload[minutes.placeField || ''],
          body: payload.body,
          attendeeIds: payload[minutes.peopleField || ''],
          folderName: minutes.folderName,
        });
        await fetchFromDataGateway(`${base}/${encodeURIComponent(savedId)}`, 'PUT', { [pageField]: pageId });
      } catch {
        errorText.value = t('automated-forms.view.minutes.failed');
      }
    } else if (needsPage) {
      errorText.value = t('automated-forms.view.minutes.failed');
    }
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
      <v-btn-toggle
        v-if="config.calendar"
        v-model="lineView"
        mandatory
        density="compact"
        color="primary"
        variant="outlined"
        divided
        class="ml-4"
      >
        <v-btn value="list" size="small">Liste</v-btn>
        <v-btn value="calendar" size="small">Takvim</v-btn>
      </v-btn-toggle>
      <v-spacer />
      <v-btn v-if="canAdd" color="primary" variant="flat" @click="openCreate">
        <PlusIcon size="18" class="mr-2" />
        {{ addLabel }}
      </v-btn>
    </v-card-title>
    <v-card-text class="pt-0">
      <p v-if="!canAdd" class="text-body-2 text-medium-emphasis mb-3">
        Bu kayıt taslak değil. Satırlar burada görünür. Yeni satır yalnızca taslakken eklenir.
      </p>
      <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3">{{ errorText }}</v-alert>
      <div v-if="loading" class="text-body-2">Kalemler yükleniyor.</div>
      <CrmActivityCalendar
        v-else-if="config.calendar && lineView === 'calendar'"
        :rows="lines"
        @open="openLine"
        @create="openCreate"
      />
      <p v-else-if="visibleLines.length === 0" class="text-body-2 text-medium-emphasis mb-0">{{ emptyText }}</p>
      <div v-else-if="isTimeline">
        <v-card
          v-for="row in visibleLines"
          :key="row.__dataId"
          variant="tonal"
          class="mb-3"
          role="button"
          tabindex="0"
          @click="openLine(row)"
          @keydown.enter="openLine(row)"
        >
          <v-card-text class="py-3">
            <div class="d-flex align-center ga-2 mb-1">
              <div class="text-caption text-medium-emphasis">{{ timelineCaption(row) }}</div>
              <v-chip v-if="statusLabel(row)" size="x-small" variant="tonal" :color="statusColor(row)">{{ statusLabel(row) }}</v-chip>
              <v-chip v-if="postponeCount(row)" size="x-small" variant="tonal" color="warning">Ertelendi ×{{ postponeCount(row) }}</v-chip>
              <v-chip v-if="optionLabel(row, 'outcome')" size="x-small" variant="tonal">{{ optionLabel(row, 'outcome') }}</v-chip>
            </div>
            <div v-if="timelineIsRich(row)" class="text-body-2 crm-line-rich" v-html="timelineRich(row)" />
            <div v-else class="text-body-2" style="white-space: pre-wrap">{{ timelineBody(row) }}</div>
            <v-btn
              v-if="minutesIdOf(row)"
              class="mt-2"
              size="small"
              variant="tonal"
              color="primary"
              @click.stop="openDiResourceInNewTab(minutesIdOf(row))"
            >
              {{ t('automated-forms.view.minutes.open') }}
            </v-btn>
          </v-card-text>
        </v-card>
      </div>
      <v-table v-else density="comfortable">
        <thead>
          <tr>
            <th v-for="column in config.columns || []" :key="column.field">{{ textOf(column.title) || column.field }}</th>
            <th v-if="config.documents">{{ config.documents.title || 'Bağlı belgeler' }}</th>
            <th class="text-right">İşlem</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in visibleLines" :key="row.__dataId">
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
              <template v-else-if="column.field === config.rejectReason?.field">
                <span v-if="!rejectText(row)" class="text-medium-emphasis">—</span>
                <span v-else class="d-inline-block text-truncate" style="max-width: 220px" :title="rejectText(row)">{{ rejectText(row) }}</span>
              </template>
              <template v-else-if="column.format === 'choiceChip'">
                <span v-if="!choiceChip(row, column)" class="text-medium-emphasis">—</span>
                <v-chip v-else size="small" variant="tonal" :color="choiceChip(row, column)!.color">
                  {{ choiceChip(row, column)!.label }}
                </v-chip>
              </template>
              <template v-else-if="column.format === 'chip'">
                <span v-if="cellText(row, column) === '—'" class="text-medium-emphasis">—</span>
                <v-chip
                  v-else
                  size="small"
                  :variant="column.chipVariant || 'tonal'"
                  :color="column.chipColor || 'primary'"
                >
                  {{ cellText(row, column) }}
                </v-chip>
              </template>
              <template v-else-if="column.format === 'truncate'">
                <span
                  class="d-inline-block text-truncate align-bottom"
                  style="max-width: 220px"
                  :title="cellText(row, column)"
                >{{ cellText(row, column) }}</span>
              </template>
              <template v-else>{{ cellText(row, column) }}</template>
            </td>
            <td v-if="config.documents">
              <span v-if="!linksFor(row).length" class="text-medium-emphasis">—</span>
              <div v-else class="d-flex flex-wrap ga-1 py-1">
                <v-chip
                  v-for="item in linksFor(row)"
                  :key="item.linkId"
                  size="small"
                  variant="tonal"
                  color="primary"
                  :closable="canAdd"
                  close-icon="mdi-link-variant-off"
                  @click:close="unlinkLineDocument(row, item)"
                >
                  <template #prepend>
                    <v-progress-circular
                      v-if="linkPreviewBusyId === item.linkId || linkBusyId === item.linkId"
                      indeterminate
                      size="14"
                      width="2"
                      class="mr-1"
                    />
                    <v-icon
                      v-else
                      icon="mdi-eye-outline"
                      size="16"
                      class="mr-1"
                      title="Görüntüle"
                      @click.stop="viewLineLink(item)"
                    />
                  </template>
                  <span class="text-truncate" style="max-width: 160px" title="Görüntüle" @click.stop="viewLineLink(item)">{{ linkLabel(item) }}</span>
                </v-chip>
              </div>
            </td>
            <td class="text-right text-no-wrap">
              <v-btn icon size="small" variant="text" title="Görüntüle" @click="openLine(row, true)">
                <v-icon icon="mdi-eye-outline" size="18" />
              </v-btn>
              <v-btn v-if="canAdd" icon size="small" variant="text" title="Düzenle" @click="openLine(row)">
                <EditIcon size="18" />
              </v-btn>
              <v-btn v-if="canAdd" icon size="small" variant="text" color="error" title="Sil" @click="deleteTarget = row">
                <v-icon icon="mdi-delete-outline" size="18" />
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
        {{ dialogMode === 'create' ? addLabel : title }}
      </v-card-title>
      <v-card-text class="pa-5">
        <v-alert v-if="dialogLocked" type="info" variant="tonal" density="compact" class="mb-4">
          Bu satır kilitli. Taslak olmayan kayıtta satır değişmez.
        </v-alert>
        <v-alert v-if="dialogError" type="error" variant="tonal" density="compact" class="mb-4">{{ dialogError }}</v-alert>
        <div v-for="group in editorGroups" :key="group.name || 'alan'" class="mb-2">
          <h3 v-if="group.name" class="text-subtitle-1 font-weight-medium mb-2">{{ textOf(group.name) }}</h3>
          <p v-if="group.name === 'Hesap'" class="text-body-2 text-medium-emphasis mb-3">
            Talep tutarı, fişte gördüğünüz KDV dahil toplamdır. Matrah, bu toplamdan KDV ayrıldıktan sonra kalan tutardır.
            KDV tutarı ise toplamın içindeki vergidir. Matrahı ve KDV tutarını siz yazmazsınız; talep tutarı ile oran değişince hesaplanır.
          </p>
          <v-row>
            <v-col v-for="field in group.fields" :key="field.name" cols="12" :md="columnSpan(field.name)">
              <v-select
                v-if="field.name === 'status' && dialogData.kind === 'email'"
                v-model="dialogData.status"
                :items="emailStatusChoices"
                item-title="title"
                item-value="value"
                label="Hal"
                variant="outlined"
                density="comfortable"
                hide-details="auto"
                :disabled="dialogSaving || isReadonly(field.name)"
              />
              <DynamicFormField
                v-else
                :field="field"
                v-model="dialogData[field.name]"
                :readonly="isReadonly(field.name)"
                :disabled="dialogSaving"
                :relation-config="relationConfigFor(field.name)"
                :dataset-name="config.dataset"
                :form="editorForm"
                :text-widget="config.fieldLayout?.[field.name]?.textWidget"
                :choice-widget="config.fieldLayout?.[field.name]?.choiceWidget"
              />
            </v-col>
          </v-row>
        </div>
        <v-card
          v-if="config.documents && dialogMode === 'edit' && dialogId"
          variant="outlined"
          class="mt-4"
          rounded="lg"
        >
          <v-card-title class="text-subtitle-1">{{ config.documents.title || 'Bağlı belgeler' }}</v-card-title>
          <v-card-text>
            <LinkedDatasetDocuments
              :dataset-name="config.dataset"
              :data-id="dialogId"
              :can-edit="!dialogLocked"
              :hint="config.documents.hint || ''"
              :root-folder-id="config.documents.rootFolderId"
              :prepare-root="prepareLineFolder"
              :capture-lines="captureLines"
            />
          </v-card-text>
        </v-card>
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
  <v-dialog v-model="deleteTarget" max-width="420">
    <v-card rounded="lg">
      <v-card-title class="text-h6">Satır silinsin mi?</v-card-title>
      <v-card-text>
        Demirbaş depoda kalır. Satırdaki belge bağları kalkar; dosyalar kütüphanede durur.
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="text" :disabled="deleteBusy" @click="deleteTarget = null">Vazgeç</v-btn>
        <v-btn color="error" variant="flat" :loading="deleteBusy" @click="removeLine(deleteTarget)">Sil</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
  <DiFilePreviewDialog
    v-model="linkFilePreviewOpen"
    :resource="linkFilePreviewResource"
    @download="downloadLineLink"
  />
  <DiMarkdownPreviewDialog v-model="linkMarkdownOpen" :resource="linkMarkdownResource" />
  <DiResourceEditorDialog v-model="linkEditorOpen" :resource="linkEditorResource" />
</template>

<style scoped>
.crm-line-rich :deep(p) {
  margin: 0 0 0.35em;
}

.crm-line-rich :deep(p:last-child) {
  margin-bottom: 0;
}

.crm-line-rich :deep(ul),
.crm-line-rich :deep(ol) {
  margin: 0.2em 0;
  padding-left: 1.25rem;
}
</style>
