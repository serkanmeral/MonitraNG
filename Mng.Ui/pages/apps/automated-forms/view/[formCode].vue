<script setup lang="ts">
import { ref, onMounted, onBeforeUnmount, computed, watch, nextTick, inject, type Ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import DynamicFormField from '@/components/apps/automated-forms/DynamicFormField.vue';
import AfListExpandPanel from '@/components/apps/automated-forms/AfListExpandPanel.vue';
import OcRichTextEditor from '@/components/apps/operation-core/OcRichTextEditor.client.vue';
import AfListFilters from '@/components/apps/automated-forms/AfListFilters.vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import {
  afListFiltersToQueryString,
  resolveAfFilterKind,
  type AfFilterColumn,
  type AfListFilter,
  type AfListFilterKind,
} from '@/utils/afListFilters';
import { searchFieldKey, slipFilterFromSearch, type AfListSearchField } from '@/utils/afListSearch';
import { isFieldVisibleForValues, parseAfStaticSelectItems } from '@/utils/afFormFieldPresentation';
import { ocListDatasetPage } from '@/services/operationCoreService';
import { useAutomatedFormsStore, type AfDataAction } from '@/stores/apps/automatedForms';
import { useDatasetStore } from '@/stores/apps/dataset';
import { useUserStore } from '@/stores/apps/user';
import { useAuthStore } from '@/stores/auth';
import { fetchFromDataGateway, fetchBlobFromDataGateway, getDataGatewayProxyUrl } from '@/services/apiService';
import { diCreateFolder, diGetById, diGetChildren } from '@/services/documentIntelligenceService';
import { DI_RESOURCE_TYPE } from '@/types/apps/documentIntelligence';
import { afRecordFolderName } from '@/utils/afRecordFolder';
import { publishCrmAccountLogo } from '@/utils/crmAccountLibrary';
import { promoteAccountIfStageWon } from '@/utils/crmQuickEntry';
import CrmQuickEntryDialog from '@/components/apps/automated-forms/CrmQuickEntryDialog.vue';
import { schedulerGetUserJobExecutions, schedulerListUserJobs } from '@/services/schedulerService';
import type { SchedulerJob, SchedulerJobExecution } from '@/types/apps/scheduler';
import { formatScheduleTime, parseScheduleSummary } from '@/utils/ocScheduleCron';
import { normalizeDateTimeFieldValue } from '@/utils/localDateTime';
import { FileCodeIcon, PlusIcon, RefreshIcon, EditIcon, TrashIcon, EyeIcon, XIcon, CheckIcon, DownloadIcon } from 'vue-tabler-icons';
import { useFieldLabel } from '@/composables/useFieldLabel';
import { usePagePermissions } from '@/composables/usePagePermissions';
import AfListCards, { type AfListCardModel } from '@/components/apps/automated-forms/AfListCards.vue';
import AfListBoard from '@/components/apps/automated-forms/AfListBoard.vue';
import {
  afListPresentation,
  afListViewReportId,
  isAfReportListView,
  normalizeAfCardTemplate,
  normalizeAfListView,
  resolveAfCardSlots,
  type AfListPresentation,
} from '@/utils/afListView';
import ReportingRunnerView from '@/components/apps/reporting/ReportingRunnerView.vue';
import LinkedDatasetDocuments from '@/components/apps/automated-forms/LinkedDatasetDocuments.vue';
import AfRecordLines from '@/components/apps/automated-forms/AfRecordLines.vue';
import { stockEnvanterGiris } from '@/composables/useEnvanterGirisStock';
import { deliverEnvanterTeslim } from '@/composables/useEnvanterTeslim';
import { loadEnvanterAyarlar, seesAllEnvanterRecords } from '@/composables/useEnvanterAyarlar';
import { userHasManagerRole } from '@/utils/authRoles';
import AfEmbeddedDatasetList, { type AfEmbeddedListState } from '@/components/apps/automated-forms/AfEmbeddedDatasetList.vue';
import CrmRecordLibrary from '@/components/apps/automated-forms/CrmRecordLibrary.vue';
import AfApprovalDialog from '@/components/apps/automated-forms/AfApprovalDialog.vue';
import EnvanterImzaDialog from '@/components/apps/automated-forms/EnvanterImzaDialog.vue';
import EnvanterTutanakDialog from '@/components/apps/automated-forms/EnvanterTutanakDialog.vue';
import AfSlipTutanakChip from '@/components/apps/automated-forms/AfSlipTutanakChip.vue';
import AfPaymentDialog from '@/components/apps/automated-forms/AfPaymentDialog.vue';
import { REPORTING_EMBED_SHARE_PATH } from '@/utils/reportingShareLink';
import { formatTrDisplayDate } from '@/utils/trDisplayDate';
import { afChromeLabel, afChromeTone, type AfEmbeddedChrome } from '@/composables/useAfEmbeddedChrome';
import { grcDurumLabel } from '@/composables/useGrcIc';

const { getFieldLabel, getOptionLabel, getConfigText } = useFieldLabel();
const { canCreate, canUpdate, canDelete, canExport } = usePagePermissions();

// Get i18n instance for legacy mode
const nuxtApp = useNuxtApp();
const i18n = nuxtApp.vueApp.config.globalProperties.$i18n;
const embeddedChrome = inject<Ref<AfEmbeddedChrome> | null>('afEmbeddedChrome', null);

function chromeMessage(locale: string, key: string): string | null {
  const bag = i18n as {
    messages?: Record<string, unknown> | { value?: Record<string, unknown> };
    getLocaleMessage?: (code: string) => unknown;
    global?: { messages?: Record<string, unknown> | { value?: Record<string, unknown> }; getLocaleMessage?: (code: string) => unknown };
  };
  const messages = (bag?.messages && 'value' in bag.messages ? bag.messages.value : bag?.messages)
    || (bag?.global?.messages && 'value' in bag.global.messages ? bag.global.messages.value : bag?.global?.messages);
  const root = (messages && typeof messages === 'object' ? (messages as Record<string, unknown>)[locale] : null)
    || bag?.getLocaleMessage?.(locale)
    || bag?.global?.getLocaleMessage?.(locale);
  if (!root || typeof root !== 'object') return null;
  let current: unknown = root;
  for (const part of key.split('.')) {
    if (!current || typeof current !== 'object') return null;
    current = (current as Record<string, unknown>)[part];
  }
  return typeof current === 'string' ? current : null;
}

const t = (key: string, params?: any) => {
  const locale = embeddedChrome?.value?.locale;
  if (locale) {
    const localized = chromeMessage(locale, key);
    if (localized) {
      if (!params || typeof params !== 'object') return localized;
      return localized.replace(/\{(\w+)\}/g, (_match, name: string) => String(params[name] ?? `{${name}}`));
    }
  }
  if (i18n && i18n.t) {
    return i18n.t(key, params);
  }
  if (i18n?.global?.t) {
    return i18n.global.t(key, params);
  }
  return key;
};

const route = useRoute();
const router = useRouter();
const formStore = useAutomatedFormsStore();
const datasetStore = useDatasetStore();
const userStore = useUserStore();
const authStore = useAuthStore();

const embeddedFormCode = inject<Ref<string> | null>('afEmbeddedFormCode', null);
const embeddedList = inject<Ref<AfEmbeddedListState> | null>('afEmbeddedList', null);
const formCode = computed(() => embeddedFormCode?.value || (route.params.formCode as string) || '');

// Form metadata
const form = ref<any>(null);
const dataset = ref<any>(null);
const cardsHidden = computed(() => Boolean(form.value?.listConfig?.hideCards || embeddedChrome?.value?.hideCards));
const chromeCloseInsteadOfDelete = computed(() => Boolean(embeddedChrome?.value?.closeInsteadOfDelete));
const chromeHideDelete = computed(() => Boolean(embeddedChrome?.value?.hideDelete || chromeCloseInsteadOfDelete.value));
const chromeHideCreate = computed(() => Boolean(embeddedChrome?.value?.hideCreate));
const chromeHideFormInfo = computed(() => Boolean(embeddedChrome?.value?.hideFormInfo));

const catalogDocumentScope = computed(() => {
  const scope = form.value?.formConfig?.documentScope;
  if (!scope || typeof scope !== 'object') return null;
  return scope as {
    rootFolderId?: string;
    allowUpload?: boolean;
    allowCreateFolder?: boolean;
    title?: string;
    hint?: string;
    relationTypes?: string[];
    recordFolder?: { idField?: string; nameFields?: string[] };
  };
});
const catalogDocumentRootId = computed(() => catalogDocumentScope.value?.rootFolderId?.trim() || null);
const catalogDocumentAllowUpload = computed(() => catalogDocumentScope.value?.allowUpload !== false);
const catalogDocumentAllowCreate = computed(() => catalogDocumentScope.value?.allowCreateFolder !== false);
const catalogDocumentTitle = computed(
  () => catalogDocumentScope.value?.title?.trim() || t('automated-forms.view.formDialog.linkedDocumentsTitle')
);
const catalogDocumentHint = computed(() => catalogDocumentScope.value?.hint?.trim() || '');
const catalogDocumentRelations = computed(() => {
  const types = catalogDocumentScope.value?.relationTypes?.map((item) => item.trim()).filter(Boolean) ?? [];
  return types.length ? types : ['reference', 'attachment'];
});
const loading = ref(false);
const errorMessage = ref('');
const actionMessage = ref('');
const actionRunning = ref(false);
const actionDialogOpen = ref(false);
const tutanakOpen = ref(false);
const tutanakSlipId = ref('');
const imzaOpen = ref(false);
const imzaSlipId = ref('');
const imzaRole = ref<'teslim_eden' | 'teslim_alan' | ''>('');
const verifyOpen = ref(false);
const verifyLoading = ref(false);
const verifyStatus = ref('');
const verifyMessage = ref('');
const verifyCode = ref('');
const actionDialog = ref<AfDataAction | null>(null);
const actionDialogLoading = ref(false);
const actionDialogDescription = ref('');
const actionDialogMode = ref('');
const actionDialogAfterWrite = ref(false);
const actionDialogSchedule = ref<{
  name: string;
  active: boolean;
  scheduleText: string;
  lastAt: string;
  status: string;
  result: string;
} | null>(null);
const actionDialogScheduleError = ref('');
const actionDialogError = ref('');
const actionDialogResult = ref('');
const actionDialogRanAt = ref('');
const actionDialogNote = ref('');
const expandedRowIds = ref<string[]>([]);

// Data items (for list view)
const dataItems = ref<any[]>([]);
const selectedItems = ref<any[]>([]);
const totalCount = ref(0);
const tableOptions = ref({
  page: 1,
  itemsPerPage: 10,
  sortBy: [] as Array<{ key: string; order: 'asc' | 'desc' }>,
});

// Liste filtreleri (gelişmiş — yalnızca filterable sütunlar)
const activeListFilters = ref<AfListFilter[]>([]);
const mineOnly = ref(false);
const teslimScopeLocked = ref(false);
const relationFilterOptions = ref<Record<string, { value: string; title: string }[]>>({});
/** Liste relation sütunları: fieldName → (__dataId → görünen etiket) */
const relationListLabelCache = ref<Record<string, Record<string, string>>>({});
const personLabelCache = ref<Record<string, string>>({});
const relationListColorCache = ref<Record<string, Record<string, string>>>({});
const relationBoardRows = ref<Record<string, { id: string; label: string; color: string; order: number }[]>>({});

// Search
const searchQuery = ref('');

// Form dialog state
const showFormDialog = ref(false);
const childLinesEditing = ref(false);
const activeFormTab = ref('');
const formDialogMode = ref<'create' | 'edit'>('create');
const formDialogReadOnly = ref(false);
const approvalOpen = ref(false);
const approvalId = ref('');
const paymentOpen = ref(false);
const paymentId = ref('');
const formDialogData = ref<Record<string, any>>({});
const formDialogError = ref('');
const formDialogSuccess = ref('');
const formDialogLoading = ref(false);
const formDialogRef = ref();
// Field-level error messages (field name -> error message array)
const fieldErrors = ref<Record<string, string[]>>({});

// Delete dialog state
const showDeleteDialog = ref(false);
const itemToDelete = ref<any>(null);
const deleteDialogLoading = ref(false);
const deleteDialogError = ref('');

// File preview dialog (liste hücresinden tıklanınca)
const showFilePreviewDialog = ref(false);
const filePreviewPath = ref<string | null>(null);
const filePreviewFileName = ref<string>('');
const filePreviewImageUrl = ref<string | null>(null);
const filePreviewObjectUrl = ref<string | null>(null);
const filePreviewLoading = ref(false);
const filePreviewIsImage = ref(false);
const filePreviewKind = ref<'image' | 'pdf' | 'other' | ''>('');

// Track which item is being edited (for update operation)
const currentEditingItemId = ref<string | null>(null);

function recordFolderConfig(): { idField: string; nameFields: string[] } | null {
  const folder = catalogDocumentScope.value?.recordFolder;
  if (!folder || typeof folder !== 'object') return null;
  const idField = String(folder.idField ?? '').trim();
  const nameFields = Array.isArray(folder.nameFields)
    ? folder.nameFields.map((item) => String(item).trim()).filter(Boolean)
    : [];
  if (!idField || nameFields.length === 0) return null;
  return { idField, nameFields };
}

let ensureFolderTask: Promise<string | null> | null = null;

async function ensureRecordFolder(): Promise<string | null> {
  const config = recordFolderConfig();
  const rootId = catalogDocumentRootId.value;
  const dataId = currentEditingItemId.value?.trim();
  const datasetName = form.value?.datasetName?.trim();
  if (!config || !rootId || !dataId || !datasetName) return null;

  const stored = String(formDialogData.value[config.idField] ?? '').trim();
  if (stored) {
    try {
      await diGetById(stored);
      return stored;
    } catch {
      // Stored folder is gone. Open a new one and keep the same record field.
    }
  }

  const name = afRecordFolderName(formDialogData.value, config.nameFields);
  if (!name) throw new Error('Klasör adı boş.');

  const listed = await diGetChildren(rootId, { limit: 500 });
  const found = listed.items.find(
    (item) => item.type === DI_RESOURCE_TYPE.folder && item.name === name
  );
  const createdId = found?.id || (await diCreateFolder({ name, parentId: rootId })).id;
  if (!createdId) throw new Error('Klasör açılmadı.');

  await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(datasetName)}/${encodeURIComponent(dataId)}`,
    'PUT',
    { [config.idField]: createdId }
  );
  formDialogData.value[config.idField] = createdId;
  return createdId;
}

function prepareRecordFolder(): Promise<string | null> {
  if (!recordFolderConfig()) return Promise.resolve(null);
  if (!ensureFolderTask) {
    ensureFolderTask = ensureRecordFolder().finally(() => {
      ensureFolderTask = null;
    });
  }
  return ensureFolderTask;
}

/** Rapor listesi modunda runner yenileme sayacı (CRUD sonrası). */
const reportRefreshToken = ref(0);

const useReportListView = computed(() => isAfReportListView(form.value?.listConfig));
const embeddedReportId = computed(() => afListViewReportId(form.value?.listConfig));
const listPresentation = ref<AfListPresentation>('table');

function bumpReportRefresh() {
  reportRefreshToken.value += 1;
}

// Page info
const page = computed(() => ({
  title: form.value?.formName || t('automated-forms.view.title'),
}));

const breadcrumbs = computed(() => [
  {
    text: t('automated-forms.breadcrumbs.home'),
    disabled: false,
    href: '/dashboards/analytical',
  },
  {
    text: t('automated-forms.breadcrumbs.automatedForms'),
    disabled: false,
    href: '/apps/automated-forms',
  },
  {
    text: page.value.title,
    disabled: true,
    href: '#',
  },
]);

// Load form and dataset
const loadForm = async () => {
  loading.value = true;
  errorMessage.value = '';
  
  try {
    // Load form metadata
    const loadedForm = await formStore.fetchFormByCode(formCode.value);
    if (!loadedForm) {
      errorMessage.value = t('automated-forms.form.messages.notFound');
      return;
    }
    form.value = loadedForm;
    
    // Load dataset
    const loadedDataset = await datasetStore.fetchDatasetByName(loadedForm.datasetName);
    if (!loadedDataset) {
      errorMessage.value = t('automated-forms.view.messages.loadError');
      return;
    }
    dataset.value = loadedDataset;

    await loadFilterLookupOptions();
    await loadRelationListLabels();

    const embed = embeddedList?.value;
    if (embed?.filters?.length) {
      activeListFilters.value = embed.filters.map((item) => ({ ...item }));
    }
    applyDefaultListFilters();
    if (!embed) await applyHubRouteQuery();

    const presentation = embed?.presentation || afListPresentation(loadedForm.listConfig);
    listPresentation.value = (loadedForm.listConfig?.hideCards || embeddedChrome?.value?.hideCards) && presentation === 'cards' ? 'table' : presentation;
    mineOnly.value = typeof embed?.mine === 'boolean' ? embed.mine : mineOnlyFromRoute(loadedForm);
    await applyTeslimScope();
    const defaultSortBy = loadedForm.listConfig?.defaultSortBy;
    if (defaultSortBy && tableOptions.value.sortBy.length === 0) {
      tableOptions.value.sortBy = [{
        key: defaultSortBy,
        order: loadedForm.listConfig?.defaultSortOrder === 'desc' ? 'desc' : 'asc',
      }];
    }
    
    // Load data items (skip when list surface is a report)
    if (!isAfReportListView(loadedForm.listConfig)) {
      await fetchDataItems();
    }
    
    // Mark initial load as complete
    isInitialLoad.value = false;
  } catch (error: any) {
    errorMessage.value = error.message || t('automated-forms.view.messages.loadError');
    isInitialLoad.value = false;
  } finally {
    loading.value = false;
  }
};

function searchFilterColumn(field: AfListSearchField): AfFilterColumn | null {
  const key = searchFieldKey(field);
  const source = field.source || (key === '__tutanak' ? 'tutanak' : 'slip');
  if (source === 'tutanak') {
    return {
      key,
      label: field.title || 'Tutanak',
      kind: 'select',
      operators: field.operators || ['eq'],
      selectItems: (field.items || [{ value: 'var', label: 'Var' }, { value: 'yok', label: 'Yok' }])
        .map((item) => ({ value: item.value, title: item.label })),
    };
  }
  if (source === 'slip') {
    const datasetField = dataset.value?.fields?.find((item: { name: string }) => item.name === field.field);
    if (!datasetField || !form.value) return null;
    const kind = resolveAfFilterKind(datasetField.fieldType);
    const entry: AfFilterColumn = {
      key,
      label: field.title || getFieldLabel(datasetField.name, datasetField, form.value, form.value.datasetName),
      kind,
      operators: field.operators,
    };
    if (kind === 'select') {
      entry.selectItems = parseAfStaticSelectItems(datasetField).map((item) => ({
        value: item.value,
        title: getOptionLabel(form.value!.datasetName, datasetField.name, item.value, item.label),
      }));
    }
    return entry;
  }
  const kind = (field.source === 'line' || field.source === 'asset')
    ? ((field.items?.length ? 'select' : field.dataset ? 'relation' : 'text') as AfListFilterKind)
    : 'text';
  return {
    key,
    label: field.title || field.field,
    kind,
    operators: field.operators,
    relationDataset: field.dataset,
    displayField: field.displayField || 'ad',
    selectItems: field.items?.map((item) => ({ value: item.value, title: item.label })),
  };
}

const filterableColumns = computed<AfFilterColumn[]>(() => {
  if (!dataset.value?.fields || !form.value) return [];

  const searchFields = form.value.listConfig?.search?.fields;
  if (searchFields?.length) {
    return searchFields
      .map((field) => searchFilterColumn(field))
      .filter((column): column is AfFilterColumn => Boolean(column));
  }

  const columnConfigs = form.value.listConfig?.columns || [];
  const cols: AfFilterColumn[] = [];

  for (const colConfig of columnConfigs) {
    if (!colConfig.filterable) continue;
    if (colConfig.fieldName === 'mailStatus') {
      cols.push({
        key: 'mailStatus',
        label: String(colConfig.title || 'E-posta'),
        kind: 'select',
        selectItems: mailStatusFilterItems(),
      });
      continue;
    }
    const field = dataset.value.fields.find((f: { name: string }) => f.name === colConfig.fieldName);
    if (!field || field.name.startsWith('__')) continue;

    const kind = resolveAfFilterKind(field.fieldType);
    const entry: AfFilterColumn = {
      key: field.name,
      label: getFieldLabel(field.name, field, form.value, form.value.datasetName),
      kind,
    };

    if (kind === 'select') {
      entry.selectItems = parseAfStaticSelectItems(field).map((item) => ({
        value: item.value,
        title: getOptionLabel(form.value.datasetName, field.name, item.value, item.label),
      }));
    }

    cols.push(entry);
  }

  return cols;
});

async function loadFilterLookupOptions() {
  if (!dataset.value?.fields || !form.value) return;

  const relationConfig = relationFieldMap();
  const nextRelation: Record<string, { value: string; title: string }[]> = {};

  for (const col of filterableColumns.value) {
    const field = dataset.value.fields.find((f: { name: string }) => f.name === col.key);
    const relationDataset = col.relationDataset || field?.relationDataset;
    if (!field && !relationDataset) continue;
    if (col.kind === 'relation' && relationDataset) {
      const idField = relationConfig[col.key]?.idField || '__dataId';
      const displayField = relationConfig[col.key]?.displayField || col.displayField || 'ad';
      try {
        const result = await ocListDatasetPage(relationDataset, { limit: 500 });
        nextRelation[col.key] = result.items
          .map((row) => {
            if (!row || typeof row !== 'object') return null;
            const o = row as Record<string, unknown>;
            const value = String(o[idField] ?? o.__dataId ?? '').trim();
            const title = String(o[displayField] ?? value).trim();
            return value && title ? { value, title } : null;
          })
          .filter((x): x is { value: string; title: string } => x != null);
      } catch {
        nextRelation[col.key] = [];
      }
    }
  }

  relationFilterOptions.value = nextRelation;
}

function getEffectiveListDisplayField(fieldName: string): string {
  const columnConfig = form.value?.listConfig?.columns?.find((c) => c.fieldName === fieldName);
  if (columnConfig?.displayField) return columnConfig.displayField;
  const relationConfig = getRelationConfig(fieldName);
  if (relationConfig?.displayField) return relationConfig.displayField;
  const field = dataset.value?.fields?.find((f: { name: string }) => f.name === fieldName);
  if (field?.relationField) return field.relationField;
  return 'unvan';
}

async function loadRelationListLabels() {
  if (!dataset.value?.fields || !form.value) return;

  const relationConfig = relationFieldMap();
  const configuredColumns = form.value.listConfig?.columns?.filter((c) => c.visible !== false) ?? [];
  const fieldNames = configuredColumns.length
    ? configuredColumns.map((c) => c.fieldName)
    : dataset.value.fields.map((f: { name: string }) => f.name);

  const next: Record<string, Record<string, string>> = {};
  const nextColors: Record<string, Record<string, string>> = {};
  const nextRows: Record<string, { id: string; label: string; color: string; order: number }[]> = {};

  for (const fieldName of fieldNames) {
    const field = dataset.value.fields.find((f: { name: string }) => f.name === fieldName);
    if (field?.fieldType !== 'relation' || !field.relationDataset) continue;

    const idField = relationConfig[fieldName]?.idField || '__dataId';
    const displayField = getEffectiveListDisplayField(fieldName);

    try {
      const result = await ocListDatasetPage(field.relationDataset, { limit: 2000 });
      const map: Record<string, string> = {};
      const colors: Record<string, string> = {};
      const rows: { id: string; label: string; color: string; order: number }[] = [];
      const allowedColors = new Set(['primary', 'secondary', 'info', 'success', 'warning', 'error']);
      for (const row of result.items) {
        if (!row || typeof row !== 'object') continue;
        const o = row as Record<string, unknown>;
        const id = String(o[idField] ?? o.__dataId ?? '').trim();
        const label = String(o[displayField] ?? o.name ?? id).trim();
        const color = String(o.color ?? '').trim();
        const order = Number(o.order);
        if (!id) continue;
        map[id] = label;
        if (allowedColors.has(color)) colors[id] = color;
        rows.push({ id, label, color: allowedColors.has(color) ? color : '', order: Number.isFinite(order) ? order : 0 });
      }
      next[fieldName] = map;
      nextColors[fieldName] = colors;
      nextRows[fieldName] = rows;
    } catch {
      next[fieldName] = {};
      nextColors[fieldName] = {};
      nextRows[fieldName] = [];
    }
  }

  relationListLabelCache.value = next;
  relationListColorCache.value = nextColors;
  relationBoardRows.value = nextRows;
}

function currentPersonId(): string {
  const info = authStore.userInfo;
  return String(info?.mng_person_id || info?.sub || '').trim();
}

function currentGroupText(): string {
  return (authStore.userGroups || []).map((group) => String(group).trim()).filter(Boolean).join(',');
}

function personKey(value: any): string {
  if (value == null || value === '') return '';
  if (typeof value === 'string') return value.trim();
  if (typeof value === 'object') return String(value.__dataId || value.id || value.userId || '').trim();
  return String(value).trim();
}

function mineFieldNames(config = form.value): string[] {
  if (teslimScopeLocked.value) return ['personelId', 'teslimEdenId'];
  const mine = config?.listConfig?.mine;
  const listed = Array.isArray(mine?.fields)
    ? mine.fields.map((item: unknown) => String(item ?? '').trim()).filter(Boolean)
    : [];
  if (listed.length) return listed;
  const field = String(mine?.field || '').trim();
  return field ? [field] : [];
}

function mineOnlyFromRoute(config = form.value): boolean {
  const raw = route.query.mine;
  const flag = String(Array.isArray(raw) ? raw[0] : raw ?? '').trim().toLowerCase();
  if (flag === '0' || flag === 'false' || flag === 'all') return false;
  if (flag === '1' || flag === 'true') return true;
  return config?.listConfig?.mine?.default === true;
}

function personKeys(value: any): string[] {
  if (value == null || value === '') return [];
  if (Array.isArray(value)) return value.flatMap((item) => personKeys(item));
  const key = personKey(value);
  return key ? [key] : [];
}

async function resolvePersonLabels(rows: any[]) {
  const fields = (dataset.value?.fields || [])
    .filter((field: any) => field.fieldType === 'person' || field.fieldType === 'persons')
    .map((field: any) => String(field.name));
  if (!fields.length || !rows.length) return;
  const missing = new Set<string>();
  for (const row of rows) {
    for (const field of fields) {
      for (const id of personKeys(row?.[field])) {
        if (id && !personLabelCache.value[id]) missing.add(id);
      }
    }
  }
  if (!missing.size) return;
  try {
    const users = await userStore.fetchUsersByIds([...missing]);
    const next = { ...personLabelCache.value };
    for (const user of users) {
      const label = [user.firstName, user.lastName].filter(Boolean).join(' ').trim()
        || user.username
        || user.email
        || '';
      if (!label) continue;
      for (const key of [user.id, user.userId, user.keycloakUserId]) {
        if (key) next[String(key)] = label;
      }
    }
    personLabelCache.value = next;
  } catch {
    // The id stays visible when the person lookup is unavailable.
  }
}

function rowMatchesMine(row: any): boolean {
  const personId = currentPersonId();
  if (!personId) return false;
  return mineFieldNames().some((field) => personKeys(row?.[field]).includes(personId));
}

function approvalInboxRow(row: any): boolean {
  const manager = personKey(row?.yoneticiId);
  if (manager) return manager === currentPersonId();
  const groups = (authStore.userGroups || []).map((group) => String(group).trim());
  return groups.includes('Yonetim');
}

function sortApprovalRows(rows: any[]) {
  const sort = tableOptions.value.sortBy?.[0];
  if (!sort?.key) return rows;
  const direction = sort.order === 'desc' ? -1 : 1;
  const key = sort.key;
  return [...rows].sort((left, right) => {
    const rawLeft = left?.[key];
    const rawRight = right?.[key];
    const leftNumber = Number(rawLeft);
    const rightNumber = Number(rawRight);
    if (Number.isFinite(leftNumber) && Number.isFinite(rightNumber) && typeof rawLeft !== 'object' && typeof rawRight !== 'object') {
      return (leftNumber - rightNumber) * direction;
    }
    const leftText = typeof rawLeft === 'object' && rawLeft ? personKey(rawLeft) || String(rawLeft.firstName || rawLeft.username || '') : String(rawLeft ?? '');
    const rightText = typeof rawRight === 'object' && rawRight ? personKey(rawRight) || String(rawRight.firstName || rawRight.username || '') : String(rawRight ?? '');
    return leftText.localeCompare(rightText, 'tr') * direction;
  });
}

function openApproval(item: any) {
  const row = rowRecord(item);
  approvalId.value = String(row?.__dataId || '');
  if (!approvalId.value) return;
  approvalOpen.value = true;
}

function openPayment(item: any) {
  const row = rowRecord(item);
  paymentId.value = String(row?.__dataId || '');
  if (!paymentId.value) return;
  paymentOpen.value = true;
}

function applyDefaultListFilters() {
  const raw = form.value?.listConfig?.defaultFilters;
  if (!Array.isArray(raw) || activeListFilters.value.length > 0) return;
  const next: AfListFilter[] = [];
  for (const item of raw) {
    if (!item || typeof item !== 'object') continue;
    const field = String(item.field || '').trim();
    const operator = String(item.operator || '').trim();
    let value = String(item.value ?? '').trim();
    if (!field || !operator) continue;
    if (value === '$user') value = currentPersonId();
    if (!value) continue;
    next.push({ field, operator, value });
  }
  activeListFilters.value = next;
}

function onListFiltersUpdate(filters: AfListFilter[]) {
  activeListFilters.value = filters;
  if (tableOptions.value.page !== 1) {
    tableOptions.value.page = 1;
  }
  totalCount.value = 0;
  fetchDataItems();
}

const headerFilterDraft = ref<Record<string, string>>({});
const mailStatusChoices = [
  { value: 'planned', title: 'Gönderilmedi' },
  { value: 'done', title: 'Gönderildi' },
];

function mailStatusFilterItems() {
  return [
    ...mailStatusChoices,
    { value: '__none__', title: 'Yok' },
  ];
}

function headerFilterOperator(kind: AfFilterColumn['kind']): string {
  return kind === 'text' ? 'contains' : 'eq';
}

function headerFilterValue(field: string): string {
  return activeListFilters.value.find((item) => item.field === field)?.value || '';
}

function seedHeaderFilter(field: string) {
  headerFilterDraft.value = { ...headerFilterDraft.value, [field]: headerFilterValue(field) };
}

function setHeaderFilter(field: string, kind: AfFilterColumn['kind'], value: string) {
  const trimmed = value.trim();
  headerFilterDraft.value = { ...headerFilterDraft.value, [field]: trimmed };
  const next = activeListFilters.value.filter((item) => item.field !== field);
  if (trimmed) next.push({ field, operator: headerFilterOperator(kind), value: trimmed });
  onListFiltersUpdate(next);
}

function filterColumnOf(field: string): AfFilterColumn | null {
  return filterableColumns.value.find((column) => column.key === field) || null;
}

function columnSortOrder(key: string): 'asc' | 'desc' | '' {
  const current = tableOptions.value.sortBy?.[0];
  if (!current || current.key !== key) return '';
  return current.order === 'desc' ? 'desc' : 'asc';
}

function sortLoadedRows(rows: any[]): any[] {
  const sort = tableOptions.value.sortBy?.[0];
  if (!sort?.key) return rows;
  const field = dataset.value?.fields?.find((item: { name?: string }) => item.name === sort.key);
  if (field?.fieldType !== 'relation') return rows;
  const direction = sort.order === 'desc' ? -1 : 1;
  const labels = relationListLabelCache.value[sort.key] || {};
  return [...rows].sort((left, right) => {
    const leftId = personKey(left?.[sort.key]);
    const rightId = personKey(right?.[sort.key]);
    const leftText = labels[leftId] || leftId;
    const rightText = labels[rightId] || rightId;
    return leftText.localeCompare(rightText, 'tr') * direction;
  });
}

function toggleColumnSort(key: string) {
  const order = columnSortOrder(key);
  tableOptions.value.sortBy = order === ''
    ? [{ key, order: 'asc' }]
    : order === 'asc'
      ? [{ key, order: 'desc' }]
      : [];
  if (tableOptions.value.page !== 1) tableOptions.value.page = 1;
  fetchDataItems();
}

// Get form fields (filtered and ordered by formConfig)
const formFields = computed(() => {
  if (!dataset.value || !dataset.value.fields || !form.value) return [];
  
  const fields = dataset.value.fields;
  const formConfig = form.value.formConfig;
  
  // If no formConfig, return all fields (except internal fields)
  if (!formConfig) {
    return fields.filter(f => !f.name.startsWith('__'));
  }
  
  // Filter by visibleFields if defined
  let filteredFields = fields;
  if (formConfig.visibleFields && formConfig.visibleFields.length > 0) {
    filteredFields = fields.filter(f => formConfig.visibleFields!.includes(f.name));
  }
  
  // Sort by fieldOrder if defined
  if (formConfig.fieldOrder && formConfig.fieldOrder.length > 0) {
    filteredFields = [...filteredFields].sort((a, b) => {
      const indexA = formConfig.fieldOrder!.indexOf(a.name);
      const indexB = formConfig.fieldOrder!.indexOf(b.name);
      if (indexA === -1 && indexB === -1) return 0;
      if (indexA === -1) return 1;
      if (indexB === -1) return -1;
      return indexA - indexB;
    });
  }
  
  return filteredFields;
});

const linesConfig = computed(() => form.value?.formConfig?.lines || null);
const relatedListConfigs = computed(() => {
  const config = form.value?.formConfig;
  if (!config) return [];
  if (Array.isArray(config.relatedLists) && config.relatedLists.length) return config.relatedLists;
  if (config.lines) return [config.lines];
  return [];
});
const usesRelatedLists = computed(
  () => Array.isArray(form.value?.formConfig?.relatedLists) && form.value.formConfig.relatedLists.length > 0
);

function listsForTab(tab: { lines?: boolean | string }) {
  if (!tab?.lines) return [];
  if (tab.lines === true) return relatedListConfigs.value;
  const key = String(tab.lines);
  return relatedListConfigs.value.filter((item: { key?: string }) => item.key === key);
}

function pendingListText(where: 'sekmede' | 'pencerede') {
  const custom = form.value?.formConfig?.lines?.pending;
  if (typeof custom === 'string' && custom.trim()) return custom.trim();
  if (usesRelatedLists.value) return 'Kayıt kaydedilince bu bölüm açılır.';
  return where === 'sekmede'
    ? 'Kalemler, masraf kaydedilince bu sekmede açılır.'
    : 'Kalemler, masraf kaydedilince bu pencerede açılır.';
}

const formTabs = computed(() => {
  const tabs = form.value?.formConfig?.tabs;
  if (!Array.isArray(tabs)) return [];
  return tabs.filter((tab: { title?: string }) => tab && String(tab.title || '').trim());
});
const formHasLinesTab = computed(() => formTabs.value.some((tab: { lines?: boolean }) => tab.lines));
const dialogSummary = computed(() => {
  const names: string[] = form.value?.formConfig?.summaryFields || [];
  return names
    .map((name) => ({ name, text: formatCellValue(formDialogData.value[name], name) }))
    .filter((item) => item.text && item.text !== '-');
});

const lineRejectSummary = ref('');

function onLibraryHub(id: string) {
  const field = form.value?.formConfig?.library?.idField;
  if (!field) return;
  formDialogData.value[field] = id;
}

function resetFormTab() {
  activeFormTab.value = formTabs.value[0]?.title || '';
  lineRejectSummary.value = '';
}

function groupsForTab(tab: { groups?: string[] }) {
  const names = new Set((tab.groups || []).map((name) => String(name)));
  return groupedFormFields.value.filter((group) => names.has(group.groupName));
}

async function onLinesChanged() {
  const dataId = currentEditingItemId.value;
  if (!dataId || !form.value) return;
  try {
    const response = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(dataId)}`,
      'GET'
    );
    const item = Array.isArray(response) ? response[0] : response;
    if (!item) return;
    for (const name of ['durum', 'talepTutari', 'onaylananTutar', 'reddedilenTutar', 'odemeDurumu', 'odenecekTutar', 'mahsupTutar']) {
      if (item[name] !== undefined) formDialogData.value[name] = item[name];
    }
    await fetchDataItems();
  } catch {
    // The line list already reloaded. Header totals refresh on the next open.
  }
}

const visibleFormFields = computed(() =>
  formFields.value.filter((field) =>
    isFieldVisibleForValues(form.value?.formConfig?.fieldLayout?.[field.name], formDialogData.value)
  )
);

function rowRecord(item: any) {
  if (item?.raw && item.raw.__dataId) return item.raw;
  return item;
}

function rowMatches(row: any, rule?: { field?: string; equals?: string }) {
  if (!rule?.field) return true;
  return String(row?.[rule.field] ?? '') === String(rule.equals ?? '');
}

const selectedRow = computed(() => {
  const first = selectedItems.value[0];
  if (!first) return null;
  if (typeof first === 'string') {
    return dataItems.value.find((item) => item.__dataId === first) || null;
  }
  return rowRecord(first);
});

function actionAllowed(action: AfDataAction) {
  if (form.value?.listConfig?.selection === 'none') return false;
  if (form.value?.listConfig?.selection !== 'single') return true;
  const row = selectedRow.value;
  if (!row) return false;
  return rowMatches(row, action.when);
}

const canUnlockDialog = computed(() =>
  formDialogReadOnly.value && rowMatches(formDialogData.value, form.value?.listConfig?.editWhen)
);

function rowColorFrom(fieldName: string, item: any): string {
  const column = form.value?.listConfig?.columns?.find((entry: { fieldName?: string }) => entry.fieldName === fieldName);
  const source = String(column?.colorFrom || '').trim();
  if (!source) return '';
  const color = String(rowRecord(item)?.[source] ?? '').trim();
  return ['primary', 'secondary', 'info', 'success', 'warning', 'error'].includes(color) ? color : '';
}

function embeddedPresets(): Record<string, unknown> | undefined {
  const presets = embeddedList?.value?.presets;
  if (!presets || !Object.keys(presets).length) return undefined;
  return { ...presets };
}

function openListedRow(item: any) {
  if (form.value?.listConfig?.approvalInbox) {
    openApproval(item);
    return;
  }
  if (form.value?.listConfig?.paymentInbox) {
    openPayment(item);
    return;
  }
  const readOnly = form.value?.listConfig?.openReadOnly !== false;
  void editItem(item, readOnly ? { readOnly: true } : undefined);
}

function isOpenColumn(fieldName: string): boolean {
  const single = String(form.value?.listConfig?.openField || '').trim();
  if (single && single === fieldName) return true;
  const many = form.value?.listConfig?.openFields;
  return Array.isArray(many) && many.map((item: unknown) => String(item ?? '').trim()).includes(fieldName);
}

function statusChip(fieldName: string, value: any) {
  const chromeFields = embeddedChrome?.value?.chipFields;
  if (chromeFields?.includes(fieldName) && value != null && value !== '') {
    const fallback = String(formatCellValue(value, fieldName) ?? '');
    const label = afChromeLabel(fieldName, value, fallback === '-' ? grcDurumLabel(value) : fallback);
    return {
      color: afChromeTone(fieldName, value, label),
      variant: 'tonal',
      label,
    };
  }
  const token = form.value?.listConfig?.statusChips?.[fieldName]?.[String(value ?? '')];
  if (!token || value == null || value === '') return null;
  const outlined = String(token).endsWith('-outline');
  return {
    color: outlined ? String(token).replace(/-outline$/, '') : String(token),
    variant: outlined ? 'outlined' : 'tonal',
    label: formatCellValue(value, fieldName),
  };
}

const isFormFieldReadonly = (fieldName: string): boolean => {
  if (formDialogReadOnly.value) return true;
  const formConfig = form.value?.formConfig;
  if (!formConfig) return false;
  if (formConfig.readonlyFields?.includes(fieldName)) return true;
  if (formDialogMode.value === 'edit' && formConfig.readonlyOnEditFields?.includes(fieldName)) {
    return true;
  }
  return false;
};

const mineField = computed(() => mineFieldNames().join(','));

const accountKindFilter = computed(() => {
  const current = activeListFilters.value.find((item) => item.field === 'kind' && item.operator === 'eq');
  return current?.value || 'all';
});

const quickEntryOpen = ref(false);

function setAccountKind(value: string | null) {
  const next = activeListFilters.value.filter((item) => item.field !== 'kind');
  if (value && value !== 'all') next.push({ field: 'kind', operator: 'eq', value });
  onListFiltersUpdate(next);
}

async function applyTeslimScope() {
  teslimScopeLocked.value = false;
  if (form.value?.datasetName !== 'zimmet_teslim_fisleri') return;
  if (userHasManagerRole(authStore.userInfo)) return;
  try {
    const settings = await loadEnvanterAyarlar();
    if (seesAllEnvanterRecords(settings.groups)) return;
  } catch (scopeError) {
    console.error('Teslim gorunurlugu okunamadi', scopeError);
  }
  teslimScopeLocked.value = true;
  mineOnly.value = true;
}

function toggleMine() {
  if (teslimScopeLocked.value) return;
  mineOnly.value = !mineOnly.value;
  if (tableOptions.value.page !== 1) tableOptions.value.page = 1;
  fetchDataItems();
}

const buildFilterString = (): string => {
  const locked = embeddedList?.value?.filters || [];
  const filters = [
    ...locked,
    ...activeListFilters.value.filter((item) => !locked.some((lock) => lock.field === item.field)),
  ];
  const fields = mineFieldNames();
  const personId = currentPersonId();
  if (mineOnly.value && fields.length === 1 && personId && !filters.some((item) => item.field === fields[0])) {
    filters.push({ field: fields[0], operator: 'eq', value: personId });
  }
  return afListFiltersToQueryString(filters);
};

async function resolveListFilter(): Promise<string> {
  const search = form.value?.listConfig?.search;
  const datasetName = form.value?.datasetName || '';
  if (!search?.fields?.length || !datasetName) return buildFilterString();
  const locked = embeddedList?.value?.filters || [];
  const filters = [
    ...locked,
    ...activeListFilters.value.filter((item) => !locked.some((lock) => lock.field === item.field)),
  ];
  const fields = mineFieldNames();
  const personId = currentPersonId();
  if (mineOnly.value && fields.length === 1 && personId && !filters.some((item) => item.field === fields[0])) {
    filters.push({ field: fields[0], operator: 'eq', value: personId });
  }
  return slipFilterFromSearch(filters, search, datasetName);
}

// Fetch data items from dataset
function searchableText(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value);
  if (Array.isArray(value)) return value.map(searchableText).join(' ');
  if (value && typeof value === 'object') {
    return Object.values(value as Record<string, unknown>).map(searchableText).join(' ');
  }
  return '';
}

function rowMatchesListFilter(row: any, filter: AfListFilter): boolean {
  const raw = row?.[filter.field];
  const expected = String(filter.value ?? '');
  if (filter.field.includes('.') || filter.field === '__tutanak' || filter.field === '__imza') return true;
  if (filter.field === 'mailStatus' && expected === '__none__') {
    return raw == null || raw === '';
  }
  const field = dataset.value?.fields?.find((item: { name?: string; fieldType?: string }) => item.name === filter.field);
  if (field?.fieldType === 'persons' || field?.fieldType === 'person') {
    const keys = personKeys(raw);
    if (filter.operator === 'eq') return keys.includes(expected);
    const label = keys.map((id) => personLabelCache.value[id] || id).join(' ');
    return label.toLocaleLowerCase('tr-TR').includes(expected.toLocaleLowerCase('tr-TR'));
  }
  const value = raw && typeof raw === 'object'
    ? String(raw.__dataId || raw.id || raw.name || '')
    : String(raw ?? '');
  if (filter.operator === 'contains') return value.toLocaleLowerCase('tr-TR').includes(expected.toLocaleLowerCase('tr-TR'));
  if (filter.operator === 'eq') return value === expected;
  return true;
}

function applyListQueryRows(rows: any[]) {
  let list = rows;
  if (mineOnly.value && mineFieldNames().length) {
    list = list.filter((row) => rowMatchesMine(row));
  }
  const search = form.value?.listConfig?.enableSearch ? searchQuery.value?.trim() : '';
  if (search) {
    const needle = search.toLocaleLowerCase('tr-TR');
    list = list.filter((row) => searchableText(row).toLocaleLowerCase('tr-TR').includes(needle));
  }
  if (activeListFilters.value.length) {
    list = list.filter((row) => activeListFilters.value.every((filter) => rowMatchesListFilter(row, filter)));
  }
  const sort = tableOptions.value.sortBy?.[0];
  if (sort?.key) {
    const direction = sort.order === 'desc' ? -1 : 1;
    const key = sort.key;
    list = [...list].sort((left, right) => {
      const a = left?.[key];
      const b = right?.[key];
      if (a == null && b == null) return 0;
      if (a == null) return 1;
      if (b == null) return -1;
      if (typeof a === 'number' && typeof b === 'number') return (a - b) * direction;
      return String(a).localeCompare(String(b), 'tr') * direction;
    });
    const field = dataset.value?.fields?.find((item: { name?: string; fieldType?: string }) => item.name === sort.key);
    if (field?.fieldType === 'relation') list = sortLoadedRows(list);
  }
  const pageNumber = tableOptions.value.page || 1;
  const pageSize = tableOptions.value.itemsPerPage || 10;
  totalCount.value = list.length;
  dataItems.value = list.slice((pageNumber - 1) * pageSize, pageNumber * pageSize);
}

const fetchDataItems = async () => {
  if (!form.value || !dataset.value) return;
  
  loading.value = true;
  try {
    const listQueryName = form.value.listConfig?.listQuery?.name;
    if (listQueryName) {
      const parameters = { ...(form.value.listConfig.listQuery.parameters || {}) };
      for (const [key, value] of Object.entries(parameters)) {
        if (value === '$now') parameters[key] = new Date().toISOString();
      }
      const response = await fetchFromDataGateway(
        `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/queries/${encodeURIComponent(listQueryName)}`,
        'POST',
        parameters
      );
      const source = Array.isArray(response) ? response : response?.data || response?.items || [];
      applyListQueryRows(Array.isArray(source) ? source : []);
      return;
    }

    const inboxFilter = form.value.listConfig?.approvalInbox
      ? 'durum:eq:onayda'
      : form.value.listConfig?.paymentInbox
        ? 'odemeDurumu:eq:odenecek'
        : '';
    if (inboxFilter) {
      const queryParams = new URLSearchParams();
      queryParams.append('skip', '0');
      queryParams.append('limit', '200');
      queryParams.append('expand', 'true');
      queryParams.append('filter', inboxFilter);
      const response = await fetchFromDataGateway(
        `/api/v1/data/${encodeURIComponent(form.value.datasetName)}?${queryParams.toString()}`,
        'GET'
      );
      const source = Array.isArray(response) ? response : response?.data || response?.items || [];
      const visible = (Array.isArray(source) ? source : []).filter((row) =>
        form.value?.listConfig?.approvalInbox ? approvalInboxRow(row) : true
      );
      const rows = sortApprovalRows(visible);
      const pageNumber = tableOptions.value.page || 1;
      const pageSize = tableOptions.value.itemsPerPage || 10;
      totalCount.value = rows.length;
      dataItems.value = rows.slice((pageNumber - 1) * pageSize, pageNumber * pageSize);
      return;
    }

    const pageNumber = tableOptions.value.page || 1;
    const pageSize = tableOptions.value.itemsPerPage || 10;
    const boardMode = listPresentation.value === 'board';
    const mineAcrossFields = mineOnly.value && mineFieldNames().length > 1;
    
    // Backend uses skip and limit, not pageNumber and pageSize.
    // A mine list with more than one person field is filtered after the page is loaded.
    const skip = boardMode || mineAcrossFields ? 0 : (pageNumber - 1) * pageSize;
    const limit = boardMode || mineAcrossFields ? 500 : pageSize;
    
    const queryParams = new URLSearchParams();
    queryParams.append('skip', skip.toString());
    queryParams.append('limit', limit.toString());
    if (boardMode || mineAcrossFields) queryParams.append('expand', 'true');
    
    // Add sorting if available (backend uses MongoDB style: "field1,-field2")
    if (tableOptions.value.sortBy && tableOptions.value.sortBy.length > 0) {
      const sort = tableOptions.value.sortBy[0];
      const sortDirection = sort.order === 'desc' ? '-' : '';
      queryParams.append('sort', `${sortDirection}${sort.key}`);
    }
    
    // Add filter if available
    const filterString = await resolveListFilter();
    if (filterString) {
      queryParams.append('filter', filterString);
    }
    
    // Add search if enabled and provided
    if (form.value.listConfig?.enableSearch && searchQuery.value && searchQuery.value.trim()) {
      queryParams.append('search', searchQuery.value.trim());
    }
    
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}?${queryParams.toString()}`;
    console.log('[AutomatedFormView] Fetching data from URL:', url);
    const response = await fetchFromDataGateway(url, 'GET');
    console.log('[AutomatedFormView] Response:', response);
    
    // API response format: Always array (QueryResultDto.Data is returned as array by controller)
    let itemsArray: any[] = [];
    
    if (Array.isArray(response)) {
      itemsArray = response;
    } else if (response?.data && Array.isArray(response.data)) {
      // If wrapped in data property
      itemsArray = response.data;
    } else if (response?.items && Array.isArray(response.items)) {
      // If wrapped in items property
      itemsArray = response.items;
    } else if (response?.Items && Array.isArray(response.Items)) {
      // If wrapped in Items property (capital I)
      itemsArray = response.Items;
    } else {
      itemsArray = [];
    }
    itemsArray = sortLoadedRows(itemsArray);
    
    if (mineAcrossFields) {
      const matched = itemsArray.filter((row) => rowMatchesMine(row));
      totalCount.value = matched.length;
      dataItems.value = boardMode
        ? matched
        : matched.slice((pageNumber - 1) * pageSize, pageNumber * pageSize);
    } else if (response && typeof response === 'object' && '_totalCount' in response) {
      totalCount.value = (response as any)._totalCount;
      dataItems.value = itemsArray;
    } else {
      // Fallback: estimate based on current page data
      const currentItemCount = itemsArray.length;
      const isLastPage = currentItemCount < pageSize;
      
      if (isLastPage) {
        // Last page: we can calculate exact totalCount
        totalCount.value = (pageNumber - 1) * pageSize + currentItemCount;
      } else {
        // Not last page: we estimate minimum totalCount
        totalCount.value = pageNumber * pageSize + 1;
      }
      dataItems.value = itemsArray;
    }
    
    console.log('[AutomatedFormView] Parsed items:', dataItems.value.length, 'Total:', totalCount.value, 'Page:', pageNumber);
  } catch (error: any) {
    console.error('Data items yüklenirken hata:', error);
    errorMessage.value = error.message || t('automated-forms.view.messages.dataLoadError');
    dataItems.value = [];
    totalCount.value = 0;
  } finally {
    try {
      await attachListCounts(dataItems.value);
    } catch (countError) {
      console.error('List count columns failed', countError);
    }
    await resolvePersonLabels(dataItems.value);
    loading.value = false;
  }
};

function rowDataId(row: any): string {
  return String(row?.__dataId || row?.dataId || row?.id || '');
}

const slipTutanak = ref<Record<string, { resourceId: string; name: string }>>({});
const slipImza = ref<Record<string, { resourceId: string; name: string }>>({});
const slipSignRoles = ref<Record<string, { eden: boolean; alan: boolean }>>({});
let slipTutanakGeneration = 0;

function slipDocOf(item: any, key: string) {
  const id = rowDataId(rowRecord(item));
  if (key === '__imza') return slipImza.value[id] || null;
  return slipTutanak.value[id] || null;
}

function openImza(item: any, role: 'teslim_eden' | 'teslim_alan') {
  imzaSlipId.value = rowDataId(rowRecord(item));
  imzaRole.value = role;
  imzaOpen.value = true;
}

function slipHasDeliverAction(item: any) {
  return dataActions.value.some((action) => rowMatches(rowRecord(item), action.when));
}

function slipHasSignatureActions(item: any) {
  return canSignRole(item, 'teslim_eden')
    || canSignRole(item, 'teslim_alan')
    || Boolean(slipImza.value[rowDataId(rowRecord(item))]);
}

function slipHasRecordActions(item: any) {
  return (canUpdate.value && rowMatches(rowRecord(item), form.value?.listConfig?.editWhen)) || Boolean(canDelete.value);
}

async function verifySignature(item: any) {
  const slipId = rowDataId(rowRecord(item));
  verifyOpen.value = true;
  verifyLoading.value = true;
  verifyStatus.value = '';
  verifyMessage.value = '';
  verifyCode.value = '';
  try {
    const result = await $fetch<{ status?: string; message?: string; code?: string }>(
      `/api/sign/verify?slipId=${encodeURIComponent(slipId)}`,
    );
    verifyStatus.value = String(result?.status || '');
    verifyMessage.value = String(result?.message || 'Doğrulama sonucu alınamadı.');
    verifyCode.value = String(result?.code || '');
  } catch (error: any) {
    verifyStatus.value = 'error';
    verifyMessage.value = String(error?.data?.message || error?.message || 'İmza doğrulanamadı.');
  } finally {
    verifyLoading.value = false;
  }
}

function canSignRole(item: any, role: 'teslim_eden' | 'teslim_alan'): boolean {
  const row = rowRecord(item);
  if (String(row?.durum || '') !== 'teslim_edildi') return false;
  const personId = currentPersonId();
  if (!personId) return false;
  const signed = slipSignRoles.value[rowDataId(row)];
  if (role === 'teslim_eden') {
    if (signed?.eden) return false;
    return personKeys(row?.teslimEdenId).includes(personId);
  }
  if (signed?.alan) return false;
  return personKeys(row?.personelId).includes(personId);
}

async function loadSlipTutanakColumn() {
  const config = form.value?.formConfig?.tutanak;
  const generation = ++slipTutanakGeneration;
  if (!config) {
    slipTutanak.value = {};
    slipImza.value = {};
    slipSignRoles.value = {};
    return;
  }
  const ids = dataItems.value.map((row) => rowDataId(row)).filter(Boolean);
  if (!ids.length) {
    slipTutanak.value = {};
    slipImza.value = {};
    slipSignRoles.value = {};
    return;
  }
  const filter = [
    'relationType:in:["tutanak","imza","imza_eden","imza_alan"]',
    `datasetName:eq:${config.slipDataset}`,
    `targetId:in:[${ids.map((id) => `"${id}"`).join(',')}]`,
  ].join(',');
  try {
    const payload = await fetchFromDataGateway(
      `/api/v1/data/dm_resource_links?filter=${encodeURIComponent(filter)}&limit=200&expand=false`,
      'GET',
    );
    const rows = Array.isArray(payload)
      ? payload
      : (Array.isArray(payload?.data) ? payload.data : (Array.isArray(payload?.items) ? payload.items : []));
    const tutanakBySlip: Record<string, string> = {};
    const imzaBySlip: Record<string, string> = {};
    const roles: Record<string, { eden: boolean; alan: boolean }> = {};
    for (const row of rows) {
      const slipId = String(row?.targetId || '').trim();
      const resourceId = String(row?.resourceId || '').trim();
      const relation = String(row?.relationType || '');
      if (!slipId) continue;
      const mark = roles[slipId] || { eden: false, alan: false };
      if (relation === 'imza_eden') mark.eden = true;
      if (relation === 'imza_alan') mark.alan = true;
      roles[slipId] = mark;
      if (relation === 'tutanak' && resourceId) tutanakBySlip[slipId] = resourceId;
      if (relation === 'imza' && resourceId) imzaBySlip[slipId] = resourceId;
    }
    const names = await Promise.all(
      [...new Set([...Object.values(tutanakBySlip), ...Object.values(imzaBySlip)])].map(async (resourceId) => {
        try {
          const resource = await diGetById(resourceId);
          return [resourceId, resource.name || resource.title || 'Tutanak'] as const;
        } catch {
          return [resourceId, 'Tutanak'] as const;
        }
      }),
    );
    if (generation !== slipTutanakGeneration) return;
    const nameOf = new Map(names);
    const nextTutanak: Record<string, { resourceId: string; name: string }> = {};
    const nextImza: Record<string, { resourceId: string; name: string }> = {};
    for (const [slipId, resourceId] of Object.entries(tutanakBySlip)) {
      nextTutanak[slipId] = { resourceId, name: nameOf.get(resourceId) || 'Tutanak' };
    }
    for (const [slipId, resourceId] of Object.entries(imzaBySlip)) {
      nextImza[slipId] = { resourceId, name: nameOf.get(resourceId) || 'İmzalı tutanak' };
    }
    slipTutanak.value = nextTutanak;
    slipImza.value = nextImza;
    slipSignRoles.value = roles;
  } catch {
    if (generation === slipTutanakGeneration) {
      slipTutanak.value = {};
      slipImza.value = {};
      slipSignRoles.value = {};
    }
  }
}

watch(dataItems, () => { void loadSlipTutanakColumn(); });

function relationObjectLabel(value: unknown, displayField: string): string {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return '';
  const record = value as Record<string, unknown>;
  const direct = record[displayField];
  if (direct != null && String(direct).trim()) return String(direct).trim();
  for (const key of ['unvan', 'ad', 'name', 'title', 'label', 'kod', 'ozet', 'tanim']) {
    const text = record[key];
    if (text != null && String(text).trim()) return String(text).trim();
  }
  return '';
}

function relationId(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value);
  if (value && typeof value === 'object') {
    const record = value as Record<string, unknown>;
    return String(record.__dataId || record.dataId || record.id || '');
  }
  return '';
}

async function attachListCounts(rows: any[]) {
  const columns = (form.value?.listConfig?.columns || []).filter((column: any) => column?.count?.dataset && column?.count?.field && column.visible !== false);
  if (!columns.length || !rows.length) return;
  await Promise.all(columns.map(async (column: any) => {
    const response = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(column.count.dataset)}?skip=0&limit=1000`,
      'GET'
    );
    const children = Array.isArray(response) ? response : response?.data || response?.items || [];
    const tally = new Map<string, number>();
    for (const child of children) {
      const id = relationId(child?.[column.count.field]);
      if (!id) continue;
      tally.set(id, (tally.get(id) || 0) + 1);
    }
    for (const row of rows) {
      row[column.fieldName] = tally.get(rowDataId(row)) || 0;
    }
  }));
}

async function clearOtherExclusiveFlags(savedId: string, dataToSend: Record<string, any>) {
  const names = form.value?.formConfig?.exclusiveTrue;
  if (!Array.isArray(names) || !savedId || !form.value?.datasetName) return;
  for (const fieldName of names) {
    if (dataToSend[fieldName] !== true) continue;
    const response = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(form.value.datasetName)}?skip=0&limit=200&filter=${encodeURIComponent(`${fieldName}:eq:true`)}`,
      'GET'
    );
    const rows = Array.isArray(response) ? response : response?.data || response?.items || [];
    for (const row of rows) {
      const id = rowDataId(row);
      if (!id || id === savedId) continue;
      await fetchFromDataGateway(
        `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(id)}`,
        'PUT',
        { [fieldName]: false }
      );
    }
  }
}

function boolIcon(fieldName: string, value: unknown): { icon: string; color: string; label: string } | null {
  const column = form.value?.listConfig?.columns?.find((item: any) => item.fieldName === fieldName);
  if (column?.format?.type !== 'boolIcon') return null;
  const on = value === true || value === 'true' || value === 1;
  const format = column.format;
  return {
    icon: on ? (format.trueIcon || 'mdi-check-circle') : (format.falseIcon || 'mdi-close-circle-outline'),
    color: on ? (format.trueColor || 'success') : (format.falseColor || 'grey'),
    label: on
      ? (format.trueLabel || t('automated-forms.view.cellFormat.yes'))
      : (format.falseLabel || t('automated-forms.view.cellFormat.no')),
  };
}

// Table headers (dynamic based on dataset fields and form config)
const tableHeaders = computed(() => {
  if (!dataset.value || !dataset.value.fields || !form.value) return [];
  
  const fields = dataset.value.fields;
  const listConfig = form.value.listConfig;
  const columnConfigs = listConfig?.columns || [];
  
  const headers: any[] = [];
  
  // Get visible columns from config, sorted by order
  const visibleColumns = columnConfigs
    .filter(col => col.visible)
    .sort((a, b) => a.order - b.order);
  if (form.value?.formConfig?.tutanak && !visibleColumns.some(col => col.fieldName === '__imza')) {
    const tutanakAt = visibleColumns.findIndex(col => col.fieldName === '__tutanak');
    visibleColumns.splice(tutanakAt >= 0 ? tutanakAt + 1 : visibleColumns.length, 0, {
      fieldName: '__imza',
      title: 'İmzalı tutanak',
      visible: true,
      order: 6,
      sortable: false,
      filterable: false,
    });
  }
  
  if (visibleColumns.length > 0) {
    // Use column configs
    visibleColumns.forEach(colConfig => {
      const field = fields.find(f => f.name === colConfig.fieldName);
      if (colConfig.fieldName === '__tutanak' || colConfig.fieldName === '__imza') {
        headers.push({
          title: String(colConfig.title || (colConfig.fieldName === '__imza' ? 'İmzalı tutanak' : 'Tutanak')),
          key: colConfig.fieldName,
          sortable: false,
          filterable: false,
          minWidth: '180px',
        });
        return;
      }
      if (colConfig.fieldName === 'mailStatus') {
        headers.push({
          title: String(colConfig.title || 'E-posta'),
          key: 'mailStatus',
          sortable: false,
          filterable: colConfig.filterable ?? false,
          filterKind: 'select',
          selectItems: mailStatusFilterItems(),
          minWidth: '180px',
        });
        return;
      }
      if (colConfig.count) {
        headers.push({
          title: String(colConfig.title || colConfig.fieldName),
          key: colConfig.fieldName,
          sortable: false,
          filterable: false,
          align: 'end',
          minWidth: '72px',
        });
        return;
      }
      if (field) {
        headers.push({
          title: colConfig.title || getFieldLabel(field.name, field, form.value, form.value?.datasetName),
          key: field.name,
          sortable: colConfig.sortable ?? true,
          filterable: colConfig.filterable ?? false,
          filterKind: resolveAfFilterKind(field.fieldType),
          align: colConfig.format?.type === 'boolIcon' ? 'center' : undefined,
          minWidth: colConfig.format?.type === 'boolIcon' ? '88px' : (field.name === 'accountId' || field.name === 'name' ? '220px' : '160px'),
        });
      }
    });
  } else {
    // Fallback: show all fields if no column config
    fields.forEach(field => {
      headers.push({
        title: getFieldLabel(field.name, field, form.value, form.value?.datasetName),
        key: field.name,
        sortable: true,
        filterable: false,
        minWidth: '160px',
      });
    });
  }
  
  // Add actions column only when user has update or delete permission
  if ((canUpdate.value || canDelete.value || form.value.formConfig?.tutanak) && !form.value.listConfig?.approvalInbox && !form.value.listConfig?.paymentInbox) {
    headers.push({
      title: t('automated-forms.view.table.headers.actions'),
      key: 'actions',
      sortable: false,
      filterable: false,
      align: 'end',
      minWidth: chromeCloseInsteadOfDelete.value ? '148px' : '110px',
      width: chromeCloseInsteadOfDelete.value ? '148px' : '110px',
    });
  }

  if (form.value.listConfig?.expand?.dataset) {
    headers.unshift({
      title: '',
      key: 'data-table-expand',
      sortable: false,
      filterable: false,
      width: 40,
      minWidth: '40px',
      maxWidth: '40px',
      headerProps: { class: 'af-expand-col' },
    });
  }
  
  return headers;
});

const sortableListColumns = computed(() =>
  tableHeaders.value
    .filter((header) => header.key !== 'actions' && header.sortable !== false)
    .map((header) => ({ title: header.title, value: header.key }))
);

const cardSortKey = computed({
  get: () => tableOptions.value.sortBy[0]?.key ?? null,
  set: (key: string | null) => {
    if (!key) {
      tableOptions.value.sortBy = [];
      return;
    }
    const order = tableOptions.value.sortBy[0]?.order ?? 'asc';
    tableOptions.value.sortBy = [{ key, order }];
  },
});

const cardSortOrder = computed({
  get: (): 'asc' | 'desc' => tableOptions.value.sortBy[0]?.order ?? 'asc',
  set: (order: 'asc' | 'desc') => {
    const key = tableOptions.value.sortBy[0]?.key;
    if (!key) return;
    tableOptions.value.sortBy = [{ key, order }];
  },
});

const cardLogoUrls = ref<Record<string, string>>({});
const cardLogoPending = new Set<string>();
const cardLogoBlobs: string[] = [];

function looksLikeLogo(text: string): boolean {
  return /\.(png|jpe?g|gif|webp)(\?|$)/i.test(text);
}

function cardImageSource(value: unknown): { path: string; remote: boolean; label: string } | null {
  if (typeof value === 'string') {
    const path = value.trim();
    if (!path) return null;
    if (path.startsWith('https://') || path.startsWith('http://')) return { path, remote: true, label: path };
    return looksLikeLogo(path) ? { path, remote: false, label: path } : null;
  }
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
  const row = value as Record<string, unknown>;
  const path = typeof row.path === 'string' ? row.path.trim() : '';
  if (!path) return null;
  const name = typeof row.file_name === 'string' ? row.file_name : '';
  const ext = typeof row.file_ext === 'string' ? row.file_ext : '';
  const label = `${name} ${ext} ${path}`;
  return looksLikeLogo(label) ? { path, remote: false, label } : null;
}

function logoMime(label: string): string {
  if (/\.png(\?|$)/i.test(label)) return 'image/png';
  if (/\.jpe?g(\?|$)/i.test(label)) return 'image/jpeg';
  if (/\.gif(\?|$)/i.test(label)) return 'image/gif';
  if (/\.webp(\?|$)/i.test(label)) return 'image/webp';
  return '';
}

function cardImageUrl(value: unknown): string | null {
  const source = cardImageSource(value);
  if (!source) return null;
  if (source.remote) return source.path;
  return cardLogoUrls.value[source.path] || null;
}

async function loadCardLogos() {
  const field = resolveAfCardSlots(
    normalizeAfListView(form.value?.listConfig?.listView).card,
    []
  ).imageField;
  if (!field) return;
  for (const item of dataItems.value) {
    const source = cardImageSource(item[field]);
    if (!source || source.remote || cardLogoUrls.value[source.path] || cardLogoPending.has(source.path)) continue;
    cardLogoPending.add(source.path);
    try {
      let blob = await fetchBlobFromDataGateway(
        `/api/v1/files/download?filePath=${encodeURIComponent(source.path)}`
      );
      if (!blob.type.startsWith('image/')) {
        const mime = logoMime(source.label);
        if (!mime) continue;
        blob = new Blob([await blob.arrayBuffer()], { type: mime });
      }
      const url = URL.createObjectURL(blob);
      cardLogoBlobs.push(url);
      cardLogoUrls.value = { ...cardLogoUrls.value, [source.path]: url };
    } catch {
      // The card keeps the initials when the file cannot be read.
    } finally {
      cardLogoPending.delete(source.path);
    }
  }
}

function savedRecordId(payload: unknown): string {
  const row = Array.isArray(payload) ? payload[0] : payload;
  if (!row || typeof row !== 'object') return '';
  const record = row as Record<string, unknown>;
  const nested = record.data && typeof record.data === 'object' && !Array.isArray(record.data)
    ? record.data as Record<string, unknown>
    : null;
  for (const source of [record, nested]) {
    if (!source) continue;
    const id = source.__dataId ?? source.dataId ?? source.id;
    if (typeof id === 'string' && id.trim()) return id.trim();
  }
  return '';
}

const rowMark = computed(() => {
  const card = normalizeAfCardTemplate(normalizeAfListView(form.value?.listConfig?.listView).card);
  const imageField = card.imageField || '';
  const titleField = card.titleFields.find((name) => name !== imageField) || '';
  if (!imageField || !titleField) return null;
  return { imageField, titleField };
});

function showsRowMark(fieldName: string): boolean {
  return rowMark.value?.titleField === fieldName;
}

function rowImageUrl(item: Record<string, unknown>): string | null {
  const field = rowMark.value?.imageField;
  return field ? cardImageUrl(item?.[field]) : null;
}

function rowInitials(item: Record<string, unknown>): string {
  const field = rowMark.value?.titleField;
  const title = field ? String(formatCellValue(item?.[field], field) || '') : '';
  return cardInitials(title);
}

function cardInitials(title: string): string {
  const parts = title.split(/\s+/).filter((part) => part && part !== '-');
  if (parts.length === 0) return '?';
  if (parts.length === 1) return parts[0].slice(0, 2).toLocaleUpperCase('tr-TR');
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toLocaleUpperCase('tr-TR');
}

const cardModels = computed<AfListCardModel[]>(() => {
  const visibleFields = tableHeaders.value
    .map((header) => header.key)
    .filter((key) => key !== 'actions' && key !== 'data-table-expand');
  const slots = resolveAfCardSlots(
    normalizeAfListView(form.value?.listConfig?.listView).card,
    visibleFields
  );
  const virtualFields = slots.virtualFields || [];
  const textOf = (value?: string | null) => getConfigText(form.value?.formCode, value);
  const labelOf = (fieldName: string) =>
    textOf(virtualFields.find((field) => field.name === fieldName)?.title) ||
    tableHeaders.value.find((header) => header.key === fieldName)?.title ||
    fieldName;
  const lineValue = (item: Record<string, unknown>, fieldName: string) => {
    const virtual = virtualFields.find((field) => field.name === fieldName);
    const raw = item[fieldName];
    if (virtual && (raw == null || raw === '')) return textOf(virtual.emptyText) || '-';
    const text = String(formatCellValue(raw, fieldName) ?? '-');
    const suffix = textOf(virtual?.suffix);
    return suffix && text !== '-' ? `${text}${suffix}` : text;
  };

  return dataItems.value.map((item) => {
    const title = slots.titleFields
      .map((fieldName) => formatCellValue(item[fieldName], fieldName))
      .filter((value) => value && value !== '-')
      .join(' ') || '-';
    const corner = slots.cornerField
      ? formatCellValue(item[slots.cornerField], slots.cornerField)
      : null;
    return {
      id: String(item.__dataId ?? item.dataId ?? title),
      title,
      initials: cardInitials(title),
      imageUrl: slots.imageField ? cardImageUrl(item[slots.imageField]) : null,
      lines: slots.lineFields.map((fieldName) => ({
        key: fieldName,
        label: labelOf(fieldName),
        value: lineValue(item, fieldName),
      })),
      corner: corner && corner !== '-' ? String(corner) : null,
      ...cardChildren(item, slots.childList),
      raw: item,
    };
  });
});

const CARD_CHIP_COLORS = new Set(['primary', 'secondary', 'info', 'success', 'warning', 'error']);

function cardMoney(value: unknown): string {
  if (value == null || value === '') return '';
  const number = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(number)) return '';
  return `${new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 }).format(number)} ₺`;
}

function cardChildren(item: Record<string, unknown>, childList?: { field: string; title: string; labelField: string; chipField?: string | null; colorField?: string | null; amountField?: string | null; idField: string; viewPath?: string | null; emptyText?: string | null } | null) {
  if (!childList) {
    return { childrenTitle: '', children: [], childrenEmpty: '', childViewPath: '' };
  }
  const rows = Array.isArray(item[childList.field]) ? item[childList.field] as Record<string, unknown>[] : [];
  return {
    childrenTitle: getConfigText(form.value?.formCode, childList.title),
    childrenEmpty: getConfigText(form.value?.formCode, childList.emptyText || ''),
    childViewPath: childList.viewPath || '',
    children: rows.map((row) => {
      const color = String(row[childList.colorField || ''] ?? '').trim();
      return {
        id: String(row[childList.idField] ?? '').trim(),
        label: String(row[childList.labelField] ?? '').trim() || '-',
        chip: String(row[childList.chipField || ''] ?? '').trim(),
        color: CARD_CHIP_COLORS.has(color) ? color : '',
        amount: cardMoney(row[childList.amountField || '']),
      };
    }),
  };
}

function openCardChild(payload: { path: string; id: string }) {
  if (!payload.path || !payload.id) return;
  void router.push({ path: payload.path, query: { editId: payload.id, mode: 'view' } });
}

// Server items length
const serverItemsLength = computed(() => totalCount.value);

// Computed properties for pagination
const currentPage = computed({
  get: () => tableOptions.value.page,
  set: (value) => {
    tableOptions.value.page = value;
  }
});

const itemsPerPage = computed({
  get: () => tableOptions.value.itemsPerPage,
  set: (value) => {
    tableOptions.value.itemsPerPage = value;
    tableOptions.value.page = 1; // Reset to first page when itemsPerPage changes
  }
});

const totalPages = computed(() => {
  if (totalCount.value === 0) return 1;
  return Math.ceil(totalCount.value / tableOptions.value.itemsPerPage);
});

// Flag to prevent handler from triggering on initial load
const isInitialLoad = ref(true);

watch(
  () => String(Array.isArray(route.query.mine) ? route.query.mine[0] : route.query.mine ?? ''),
  (next, previous) => {
    if (isInitialLoad.value || next === previous || embeddedList?.value || teslimScopeLocked.value) return;
    mineOnly.value = mineOnlyFromRoute(form.value);
    if (tableOptions.value.page !== 1) tableOptions.value.page = 1;
    fetchDataItems();
  }
);

const listViewConfig = computed(() => normalizeAfListView(form.value?.listConfig?.listView));
const boardConfig = computed(() => listViewConfig.value.board);
const boardColumnColors = computed(() => {
  const fieldName = boardConfig.value?.groupField;
  const rows = fieldName ? relationBoardRows.value[fieldName] : undefined;
  if (rows?.some((row) => row.color)) {
    return Object.fromEntries(rows.filter((row) => row.color).map((row) => [row.id, row.color]));
  }
  const chips = fieldName ? form.value?.listConfig?.statusChips?.[fieldName] : null;
  return chips && typeof chips === 'object' ? chips as Record<string, string> : {};
});

const boardColumns = computed(() => {
  const fieldName = boardConfig.value?.groupField;
  if (!fieldName || !dataset.value?.fields) return [];
  const field = dataset.value.fields.find((item: { name?: string; fieldType?: string }) => item.name === fieldName);
  const rows = relationBoardRows.value[fieldName];
  if (field?.fieldType === 'relation' && rows?.length) {
    return [...rows]
      .sort((a, b) => a.order - b.order || a.label.localeCompare(b.label, 'tr'))
      .map((row) => ({ value: row.id, label: row.label }));
  }
  const datasetName = form.value?.datasetName || dataset.value?.name;
  return parseAfStaticSelectItems(field).map((item) => ({
    value: item.value,
    label: getOptionLabel(datasetName, fieldName, item.value, item.label),
  }));
});

async function onBoardMove(payload: { item: Record<string, unknown>; value: string }) {
  const config = boardConfig.value;
  const id = String(payload.item.__dataId || payload.item.dataId || '');
  if (!config || !id || !form.value) return;
  payload.item[config.groupField] = payload.value;
  try {
    await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(id)}`,
      'PUT',
      { [config.groupField]: payload.value }
    );
    if (form.value.datasetName === 'crm_opportunities' && config.groupField === 'stage') {
      try {
        await promoteAccountIfStageWon(payload.item.accountId, payload.value);
      } catch (promoteError) {
        console.error('CRM account promote failed', promoteError);
      }
    }
  } catch (error: any) {
    errorMessage.value = error?.message || t('automated-forms.view.messages.dataLoadError');
    await fetchDataItems();
  }
}

watch(listPresentation, (next, previous) => {
  if (isInitialLoad.value || next === previous) return;
  tableOptions.value.page = 1;
  fetchDataItems();
});

// Handle table options update (when user changes page or items per page via v-data-table)
const handleTableOptionsUpdate = (newOptions: any) => {
  // Update tableOptions with new values
  tableOptions.value = {
    ...tableOptions.value,
    ...newOptions,
  };
  
  // Skip initial load (handled in onMounted)
  if (isInitialLoad.value) {
    return;
  }
  
  // Fetch data items (will use updated tableOptions.value)
  fetchDataItems();
};

// Watch tableOptions.itemsPerPage for changes (when user changes items per page via custom select)
watch(
  () => tableOptions.value.itemsPerPage,
  async (newItemsPerPage, oldItemsPerPage) => {
    // Skip initial load (handled in onMounted)
    if (isInitialLoad.value) {
      return;
    }
    
    // Only fetch if itemsPerPage actually changed
    if (newItemsPerPage !== oldItemsPerPage && oldItemsPerPage !== undefined) {
      // Wait for next tick to ensure tableOptions.value is fully updated
      await nextTick();
      // Reset to first page when items per page changes
      tableOptions.value.page = 1;
      // Wait again after page reset
      await nextTick();
      fetchDataItems();
    }
  }
);

// Watch tableOptions.page for changes (when user changes page via pagination)
watch(
  () => tableOptions.value.page,
  async (newPage, oldPage) => {
    // Skip initial load (handled in onMounted)
    if (isInitialLoad.value) {
      return;
    }
    
    // Only fetch if page actually changed
    if (newPage !== oldPage && oldPage !== undefined) {
      // Wait for next tick to ensure tableOptions.value is fully updated
      await nextTick();
      fetchDataItems();
    }
  }
);

// Watch tableOptions.sortBy for changes (when user changes sorting)
watch(
  () => tableOptions.value.sortBy,
  async (newSortBy, oldSortBy) => {
    // Skip initial load (handled in onMounted)
    if (isInitialLoad.value) {
      return;
    }
    
    // Only fetch if sortBy actually changed
    if (JSON.stringify(newSortBy) !== JSON.stringify(oldSortBy) && oldSortBy !== undefined) {
      // Reset to first page when sorting changes
      if (tableOptions.value.page !== 1) {
        tableOptions.value.page = 1;
      }
      await nextTick();
      fetchDataItems();
    }
  },
  { deep: true }
);

// Watch search with debounce
let searchTimeout: ReturnType<typeof setTimeout> | null = null;
watch(
  () => searchQuery.value,
  () => {
    // Reset to first page when search changes
    if (tableOptions.value.page !== 1) {
      tableOptions.value.page = 1;
    }
    
    // Reset totalCount when search changes
    totalCount.value = 0;
    
    // Debounce search input (500ms)
    if (searchTimeout) {
      clearTimeout(searchTimeout);
    }
    searchTimeout = setTimeout(() => {
      fetchDataItems();
    }, 500);
  }
);

// Watch formCode route parameter - when route changes, reload form
watch(
  () => formCode.value,
  async (newFormCode, oldFormCode) => {
    // Only reload if formCode actually changed
    if (newFormCode && newFormCode !== oldFormCode) {
      console.log('[AutomatedFormView] FormCode changed:', { old: oldFormCode, new: newFormCode });
      
      // Reset state
      form.value = null;
      dataset.value = null;
      dataItems.value = [];
      activeListFilters.value = [];
      relationFilterOptions.value = {};
      relationListLabelCache.value = {};
      searchQuery.value = '';
      tableOptions.value.page = 1;
      
      // Clear current form in store to prevent cache issues
      formStore.resetCurrentForm();
      
      // Reload form
      await loadForm();
    }
  },
  { immediate: false }
);

// Keyboard shortcuts handler
const handleKeyboardShortcuts = (event: KeyboardEvent) => {
  // Only handle if form dialog is open
  if (!showFormDialog.value || childLinesEditing.value || formDialogReadOnly.value) return;
  
  // Prevent default for Enter key in form inputs
  if (event.key === 'Enter' && (event.target as HTMLElement)?.tagName === 'INPUT') {
    // Don't prevent default for text inputs (allow normal behavior)
    if ((event.target as HTMLInputElement)?.type === 'text' || 
        (event.target as HTMLInputElement)?.type === 'number') {
      return;
    }
  }
  
  // Enter key: Save form
  if (event.key === 'Enter' && !event.shiftKey && !event.ctrlKey && !event.altKey) {
    const target = event.target as HTMLElement;
    // Don't trigger if user is typing in an input/textarea
    if (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA' || target.isContentEditable) {
      return;
    }
    event.preventDefault();
    if (!formDialogLoading.value) {
      saveForm();
    }
  }
  
  // Esc key: Close dialog
  if (event.key === 'Escape') {
    if (!formDialogLoading.value) {
      closeFormDialog();
    }
  }
};

onMounted(async () => {
  await loadForm();
  // Add keyboard event listener
  window.addEventListener('keydown', handleKeyboardShortcuts);
});

onBeforeUnmount(() => {
  // Remove keyboard event listener
  window.removeEventListener('keydown', handleKeyboardShortcuts);
  for (const url of cardLogoBlobs) {
    try { URL.revokeObjectURL(url); } catch { /* already released */ }
  }
});

watch(dataItems, () => {
  void loadCardLogos();
});

// Refresh data
const refreshData = async () => {
  if (useReportListView.value) {
    bumpReportRefresh();
    return;
  }
  await fetchDataItems();
};

// Initialize form dialog data
const initializeFormDialogData = () => {
  if (!dataset.value || !dataset.value.fields) return {};
  
  const data: Record<string, any> = {};
  
  dataset.value.fields.forEach(field => {
    if (field.fieldType === 'incremental') {
      // Incremental fields are auto-generated, skip
      return;
    }
    
    if (field.defaultValue !== undefined && field.defaultValue !== null) {
      data[field.name] = field.defaultValue;
    } else if (field.fieldType === 'bool') {
      data[field.name] = false;
    } else if (field.fieldType === 'object') {
      data[field.name] = {};
    } else if (field.isArray) {
      data[field.name] = [];
    } else {
      data[field.name] = null;
    }

    const preset = form.value?.formConfig?.fieldDefaults?.[field.name];
    if (preset === '$user' && (data[field.name] == null || data[field.name] === '')) {
      const personId = currentPersonId();
      if (personId) data[field.name] = personId;
    }
  });
  
  return data;
};

// Open create dialog
const createNewItem = (preset?: Record<string, unknown>) => {
  if (!form.value || !dataset.value) return;
  
  formDialogReadOnly.value = false;
  formDialogMode.value = 'create';
  formDialogData.value = { ...initializeFormDialogData(), ...(preset ?? {}) };
  formDialogError.value = '';
  formDialogSuccess.value = '';
  fieldErrors.value = {}; // Clear field errors
  currentEditingItemId.value = null;
  resetFormTab();
  showFormDialog.value = true;
};

const dataActions = computed((): AfDataAction[] => form.value?.formConfig?.dataActions ?? []);
const toolbarActions = computed(() => (
  form.value?.listConfig?.selection === 'none' ? [] : dataActions.value
));

function resolveDataActionParameters(action: AfDataAction): Record<string, unknown> {
  const body: Record<string, unknown> = {};
  const now = new Date();
  for (const parameter of action.parameters ?? []) {
    if (!parameter.name) continue;
    if (parameter.source === 'today') {
      body[parameter.name] = new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate())).toISOString();
    } else if (parameter.source === 'now') {
      body[parameter.name] = now.toISOString();
    } else if (parameter.source === 'year') {
      body[parameter.name] = now.getFullYear();
    } else if (parameter.source === 'literal') {
      body[parameter.name] = parameter.value ?? '';
    } else if (parameter.source === 'user') {
      const personId = currentPersonId();
      if (!personId) {
        throw new Error(t('automated-forms.view.buttons.dataActionNeedRow'));
      }
      body[parameter.name] = personId;
    } else if (parameter.source === 'groups') {
      body[parameter.name] = currentGroupText();
    } else if (parameter.source === 'field') {
      const row = selectedRow.value;
      if (!row || !parameter.field) {
        throw new Error(t('automated-forms.view.buttons.dataActionNeedRow'));
      }
      const raw = row[parameter.field];
      if (raw === null || raw === undefined || raw === '') continue;
      body[parameter.name] = raw;
    }
  }
  return body;
}

function readActionError(error: unknown): string {
  const source = error as {
    data?: any;
    statusMessage?: string;
    message?: string;
  };
  const data = source?.data;
  const nested =
    data?.data?.error?.message ||
    data?.error?.message ||
    data?.statusMessage ||
    (typeof data?.message === 'string' ? data.message : '');
  const detail =
    data?.data?.error?.details?.innerException ||
    data?.error?.details?.innerException ||
    data?.error?.details?.message ||
    '';
  const message = [nested, typeof detail === 'string' ? detail : ''].filter(Boolean).join(' ');
  if (message.trim()) return message.trim();
  if (source?.statusMessage && !/internal server error/i.test(source.statusMessage)) return source.statusMessage;
  if (source?.message && !/^\[(GET|POST|PUT|DELETE)\]/.test(source.message)) return source.message;
  return t('automated-forms.view.buttons.dataActionFailed');
}

function describeActionCron(cron: string): string {
  const summary = parseScheduleSummary(cron);
  if (summary?.type === 'dailyAt') {
    return t('automated-forms.view.buttons.dataActionScheduleDaily', {
      time: formatScheduleTime(summary.hour, summary.minute),
    });
  }
  if (summary?.type === 'everyMinutes') {
    return t('automated-forms.view.buttons.dataActionScheduleEveryMinutes', { n: summary.n });
  }
  if (summary?.type === 'everyHours') {
    return t('automated-forms.view.buttons.dataActionScheduleEveryHours', { n: summary.n });
  }
  return cron;
}

function summarizeExecution(execution: SchedulerJobExecution | null | undefined): string {
  if (!execution) return '';
  if (execution.errorMessage) return execution.errorMessage;
  const body = execution.responseBody?.trim();
  if (body) {
    try {
      const parsed = JSON.parse(body) as Record<string, unknown>;
      if (parsed.written != null || parsed.Written != null) {
        return t('automated-forms.view.buttons.dataActionResult', {
          written: Number(parsed.written ?? parsed.Written ?? 0),
          skipped: Number(parsed.skipped ?? parsed.Skipped ?? 0),
          failed: Number(parsed.failed ?? parsed.Failed ?? 0),
        });
      }
    } catch {
      return body.length > 400 ? `${body.slice(0, 400)}…` : body;
    }
  }
  if (execution.responseCode) return String(execution.responseCode);
  return '';
}

function actionStatusLabel(status: string): string {
  if (status === 'success') return t('automated-forms.view.buttons.dataActionStatusSuccess');
  if (status === 'failed') return t('automated-forms.view.buttons.dataActionStatusFailed');
  return status;
}

const actionDialogParameters = computed(() => {
  const action = actionDialog.value;
  if (!action?.parameters?.length) return '';
  return action.parameters
    .map((parameter) => {
      if (parameter.source === 'today') return t('automated-forms.view.buttons.dataActionParamToday', { name: parameter.name });
      if (parameter.source === 'now') return t('automated-forms.view.buttons.dataActionParamNow', { name: parameter.name });
      if (parameter.source === 'year') return t('automated-forms.view.buttons.dataActionParamYear', { name: parameter.name });
      if (parameter.source === 'literal') {
        return t('automated-forms.view.buttons.dataActionParamLiteral', { name: parameter.name, value: parameter.value ?? '' });
      }
      if (parameter.source === 'user') return t('automated-forms.view.buttons.dataActionParamUser', { name: parameter.name });
      if (parameter.source === 'groups') return t('automated-forms.view.buttons.dataActionParamGroups', { name: parameter.name });
      if (parameter.source === 'field') {
        return t('automated-forms.view.buttons.dataActionParamField', { name: parameter.name, field: parameter.field ?? '' });
      }
      return parameter.name;
    })
    .join(' · ');
});

async function openDataAction(action: AfDataAction) {
  actionDialog.value = action;
  actionDialogOpen.value = true;
  actionDialogLoading.value = true;
  actionDialogDescription.value = '';
  actionDialogMode.value = '';
  actionDialogAfterWrite.value = false;
  actionDialogSchedule.value = null;
  actionDialogScheduleError.value = '';
  actionDialogError.value = '';
  actionDialogResult.value = '';
  actionDialogRanAt.value = '';
  actionDialogNote.value = '';
  try {
    if (action.handler === 'stogaAl') {
      actionDialogDescription.value = 'Seçili fişin her satırından bir demirbaş açılır. Depo boşsa varsayılan depo kullanılır. Açılmış satır yeniden yazılmaz.';
      return;
    }
    if (action.handler === 'teslimEt') {
      actionDialogDescription.value = 'Depodaki demirbaşlar seçilen personele teslim edilir ve kabul bekler. Kabul bu fişte tamamlanmaz.';
      actionDialogNote.value = String(selectedRow.value?.notlar || '');
      return;
    }
    const schemaPromise = action.dataset
      ? fetchFromDataGateway(`/api/v1/datasets/${encodeURIComponent(action.dataset)}`)
      : Promise.resolve(null);
    const jobsPromise = schedulerListUserJobs().catch((error: unknown) => {
      actionDialogScheduleError.value = readActionError(error);
      return [] as SchedulerJob[];
    });
    const [schema, jobs] = await Promise.all([schemaPromise, jobsPromise]);
    const stored = (schema?.queryActions ?? schema?.QueryActions ?? []) as Array<Record<string, unknown>>;
    const match = stored.find((item) => (item.name ?? item.Name) === action.action);
    actionDialogDescription.value = String(match?.description ?? match?.Description ?? '');
    actionDialogMode.value = String(match?.mode ?? match?.Mode ?? '');
    actionDialogAfterWrite.value = Boolean(match?.afterWrite ?? match?.AfterWrite);
    const needle = `/data/${action.dataset}/actions/${action.action}`.toLowerCase();
    const job = jobs.find((item) => item.endpointUrl.toLowerCase().includes(needle));
    if (job) {
      let last = job.lastExecution ?? null;
      if (!last?.executedAt && job.jobId) {
        const history = await schedulerGetUserJobExecutions(job.jobId, 1).catch(() => []);
        last = history[0] ?? null;
      }
      actionDialogSchedule.value = {
        name: job.name,
        active: job.isActive,
        scheduleText: describeActionCron(job.cronExpression),
        lastAt: last?.executedAt ? formatTrDisplayDate(last.executedAt) || last.executedAt : '',
        status: last?.status || '',
        result: summarizeExecution(last),
      };
    }
  } catch (error: unknown) {
    actionDialogError.value = readActionError(error);
  } finally {
    actionDialogLoading.value = false;
  }
}

async function runDataAction(action: AfDataAction) {
  if (!action.dataset || !action.action) return;
  actionRunning.value = true;
  actionDialogError.value = '';
  actionDialogResult.value = '';
  try {
    if (action.handler === 'stogaAl' || action.handler === 'teslimEt') {
      const row = selectedRow.value;
      const fisId = row ? rowDataId(row) : '';
      if (!fisId) throw new Error('Bir fiş seçin.');
      if (action.handler === 'teslimEt') {
        await fetchFromDataGateway(
          `/api/v1/data/zimmet_teslim_fisleri/${encodeURIComponent(fisId)}`,
          'PUT',
          { notlar: actionDialogNote.value || '' },
        );
      }
      actionDialogResult.value = action.handler === 'stogaAl'
        ? await stockEnvanterGiris(fisId)
        : await deliverEnvanterTeslim(fisId);
      actionDialogRanAt.value = new Date().toLocaleString('tr-TR', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
      });
      await refreshData();
      return;
    }
    const parameters = resolveDataActionParameters(action);
    const result = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(action.dataset)}/actions/${encodeURIComponent(action.action)}`,
      'POST',
      parameters
    );
    const written = Number(result?.written ?? result?.Written ?? 0);
    const skipped = Number(result?.skipped ?? result?.Skipped ?? 0);
    const failed = Number(result?.failed ?? result?.Failed ?? 0);
    actionDialogResult.value = t('automated-forms.view.buttons.dataActionResult', { written, skipped, failed });
    actionDialogRanAt.value = new Date().toLocaleString('tr-TR', {
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
    await refreshData();
  } catch (error: unknown) {
    actionDialogError.value = readActionError(error);
  } finally {
    actionRunning.value = false;
  }
}

/** Odak Siparis hub — parentPackageId / parentWorkItemId / editId query parametreleri */
async function applyHubRouteQuery() {
  const parentPackageId =
    typeof route.query.parentPackageId === 'string' ? route.query.parentPackageId.trim() : '';
  const parentWorkItemId =
    typeof route.query.parentWorkItemId === 'string' ? route.query.parentWorkItemId.trim() : '';
  const parentId = parentPackageId || parentWorkItemId;
  const parentField = parentPackageId ? 'parentPackageId' : 'parentWorkItemId';

  if (parentId) {
    activeListFilters.value = [{ field: parentField, operator: 'eq', value: parentId }];
  }

  const editId = typeof route.query.editId === 'string' ? route.query.editId.trim() : '';
  if (editId) {
    const readOnly = route.query.mode === 'view';
    await editItem({ __dataId: editId }, readOnly ? { readOnly: true } : undefined);
    return;
  }

  if (route.query.mode === 'create' && parentId) {
    createNewItem({ [parentField]: parentId });
  }
}

// Open edit dialog
const editItem = async (item: any, options?: { readOnly?: boolean }) => {
  if (!form.value || !dataset.value) return;
  const row = rowRecord(item);
  
  const editWhen = form.value.formConfig?.editWhen;
  const recordLocked = Boolean(
    editWhen?.field && String(row?.[editWhen.field] ?? '') !== String(editWhen.equals ?? ''),
  );
  formDialogReadOnly.value = !!options?.readOnly || recordLocked;
  formDialogMode.value = 'edit';
  formDialogError.value = '';
  formDialogSuccess.value = '';
  fieldErrors.value = {}; // Clear field errors
  currentEditingItemId.value = row.__dataId;
  resetFormTab();
  
  try {
    // Fetch full item data (with expand if needed)
    const dataId = row.__dataId;
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(dataId)}?expand=true`;
    const response = await fetchFromDataGateway(url, 'GET');
    
    // Backend always returns array (even for single item)
    // Extract the first item from array
    const itemData = Array.isArray(response) ? (response.length > 0 ? response[0] : {}) : response;
    
    // Initialize form data with fetched item (remove internal fields)
    const data: Record<string, any> = {};
    dataset.value.fields.forEach(field => {
      // Check if field exists in itemData
      if (itemData[field.name] !== undefined) {
        let fieldValue = itemData[field.name];
        
        // Handle relation fields: convert expanded objects to __dataId
        if (field.fieldType === 'relation') {
          if (field.isArray && Array.isArray(fieldValue)) {
            // Array relation: convert each object to __dataId
            fieldValue = fieldValue.map((item: any) => {
              if (typeof item === 'object' && item !== null) {
                return item.__dataId || item.id || item._id || item;
              }
              return item;
            });
          } else if (!field.isArray && typeof fieldValue === 'object' && fieldValue !== null) {
            // Single relation: convert object to __dataId
            fieldValue = fieldValue.__dataId || fieldValue.id || fieldValue._id || fieldValue;
          }
        }
        
        // Handle person fields: convert expanded objects to user ID
        // Priority: id (matches userStore.users[].id) > userId > __dataId > _id
        if (field.fieldType === 'persons') {
          if (field.isArray && Array.isArray(fieldValue)) {
            // Array person: convert each object to user ID
            fieldValue = fieldValue.map((item: any) => {
              if (typeof item === 'object' && item !== null) {
                return item.id || item.userId || item.__dataId || item._id || item;
              }
              return item;
            });
          } else if (!field.isArray && typeof fieldValue === 'object' && fieldValue !== null) {
            // Single person: convert object to user ID
            fieldValue = fieldValue.id || fieldValue.userId || fieldValue.__dataId || fieldValue._id || fieldValue;
          }
        }
        
        // Handle personGroup fields: convert expanded objects to group ID
        // Priority: id (matches groupStore.groups[].id) > groupId > __dataId > _id
        if (field.fieldType === 'personGroups') {
          if (field.isArray && Array.isArray(fieldValue)) {
            // Array personGroup: convert each object to group ID
            fieldValue = fieldValue.map((item: any) => {
              if (typeof item === 'object' && item !== null) {
                return item.id || item.groupId || item.__dataId || item._id || item;
              }
              return item;
            });
          } else if (!field.isArray && typeof fieldValue === 'object' && fieldValue !== null) {
            // Single personGroup: convert object to group ID
            fieldValue = fieldValue.id || fieldValue.groupId || fieldValue.__dataId || fieldValue._id || fieldValue;
          }
        }
        
        data[field.name] = fieldValue;
      } else if (field.defaultValue !== undefined && field.defaultValue !== null) {
        data[field.name] = field.defaultValue;
      } else if (field.fieldType === 'bool') {
        data[field.name] = false;
      } else if (field.fieldType === 'object') {
        data[field.name] = {};
      } else if (field.isArray) {
        data[field.name] = [];
      } else {
        data[field.name] = null;
      }
    });
    
    formDialogData.value = data;
    showFormDialog.value = true;
  } catch (error: any) {
    formDialogError.value = error.message || t('automated-forms.view.messages.itemLoadError');
    console.error('Error loading item for edit:', error);
  }
};

// Save form (create or update)
const saveForm = async () => {
  if (!form.value || !dataset.value || !formDialogRef.value) return;

  const editWhen = form.value.formConfig?.editWhen;
  if (
    formDialogMode.value === 'edit'
    && editWhen?.field
    && String(formDialogData.value[editWhen.field] ?? '') !== String(editWhen.equals ?? '')
  ) {
    formDialogError.value = t('automated-forms.view.messages.editLocked');
    return;
  }
  
  // Validate form
  const { valid } = await formDialogRef.value.validate();
  if (!valid) {
    // Show validation summary alert
    formDialogError.value = t('automated-forms.view.formDialog.validationSummary.message');
    return;
  }

  formDialogLoading.value = true;
  formDialogError.value = '';
  fieldErrors.value = {}; // Clear field errors
  
  try {
    // Prepare data to send (remove null values for optional fields, keep internal fields structure)
    const dataToSend: Record<string, any> = {};
    
    dataset.value.fields.forEach(field => {
      // Skip incremental fields in create mode
      if (field.fieldType === 'incremental' && formDialogMode.value === 'create') {
        return;
      }
      
      const value = formDialogData.value[field.name];
      
      // Only include field if it's not undefined
      if (value !== undefined) {
        // Handle array fields - always convert to array if field.isArray is true
        if (field.isArray) {
          if (value === null || value === undefined || value === '') {
            dataToSend[field.name] = [];
          } else if (Array.isArray(value)) {
            dataToSend[field.name] = value;
          } else {
            // Single value selected but field is array - convert to array
            dataToSend[field.name] = [value];
          }
        } else if (value === '' && !field.mandatory) {
          // Convert empty strings to null for optional fields
          dataToSend[field.name] = null;
        } else if (field.fieldType === 'datetime' || field.fieldType === 'date') {
          const showTime = field.fieldType === 'datetime' && field.datetimeOptions?.showTime !== false;
          dataToSend[field.name] = normalizeDateTimeFieldValue(value, showTime);
        } else {
          dataToSend[field.name] = value;
        }
      }
    });
    
    let savedId = currentEditingItemId.value || '';
    if (formDialogMode.value === 'create') {
      const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}`;
      savedId = savedRecordId(await fetchFromDataGateway(url, 'POST', dataToSend)) || savedId;
    } else {
      if (!currentEditingItemId.value) {
        throw new Error(t('automated-forms.view.messages.itemIdNotFound'));
      }
      
      const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(currentEditingItemId.value)}`;
      await fetchFromDataGateway(url, 'PUT', dataToSend);
    }
    try {
      await clearOtherExclusiveFlags(savedId, dataToSend);
    } catch (exclusiveError) {
      console.error('Exclusive flag clear failed', exclusiveError);
    }
    if (form.value.datasetName === 'crm_opportunities' && savedId && dataToSend.stage && dataToSend.accountId) {
      try {
        await promoteAccountIfStageWon(dataToSend.accountId, dataToSend.stage);
      } catch (promoteError) {
        console.error('CRM account promote failed', promoteError);
      }
    }
    if (form.value.datasetName === 'crm_accounts' && savedId && dataToSend.logo) {
      try {
        await publishCrmAccountLogo({
          accountId: savedId,
          accountName: String(dataToSend.name || formDialogData.value.name || ''),
          accountHubId: typeof dataToSend.diFolderId === 'string' ? dataToSend.diFolderId : null,
          logo: dataToSend.logo,
        });
      } catch (libraryError) {
        console.error('CRM logo library publish failed', libraryError);
      }
    }
    
    // Show success message and close dialog after delay
    formDialogSuccess.value = formDialogMode.value === 'create' 
      ? t('automated-forms.view.messages.createSuccess')
      : t('automated-forms.view.messages.updateSuccess');
    
    // Close dialog and refresh data after a short delay
    setTimeout(async () => {
      showFormDialog.value = false;
      formDialogSuccess.value = '';
      const returnTo =
        typeof route.query.returnTo === 'string' ? route.query.returnTo.trim() : '';
      const parentPackageId =
        typeof route.query.parentPackageId === 'string' ? route.query.parentPackageId.trim() : '';
      const parentWorkItemId =
        typeof route.query.parentWorkItemId === 'string' ? route.query.parentWorkItemId.trim() : '';
      const parentId = parentPackageId || parentWorkItemId;
      if (returnTo) {
        await router.push(returnTo);
        return;
      }
      if (parentPackageId) {
        await router.push(`/apps/odak-siparis/packages/${encodeURIComponent(parentPackageId)}?tab=lines`);
        return;
      }
      if (parentId) {
        await router.push(`/apps/odak-siparis/packages/${encodeURIComponent(parentId)}?tab=lines`);
        return;
      }
      if (useReportListView.value) {
        bumpReportRefresh();
      } else {
        await fetchDataItems();
      }
    }, 1500);
  } catch (error: any) {
    // Error logging removed - error parsing logic handles all cases
    
    // Clear previous field errors
    fieldErrors.value = {};
    
    // Parse error message from API response
    let errorMessage = '';
    const fieldErrorMap: Record<string, string[]> = {};
    
    // Helper function to extract field name from error message
    const extractFieldName = (message: string): string | null => {
        // Pattern: "field 'fieldName'" or "Field 'fieldName'" or "'fieldName'"
        const patterns = [
          /(?:field|Field)\s+['"]([^'"]+)['"]/i,
          /['"]([^'"]+)['"]\s+(?:field|Field)/i,
          /Incremental\s+field\s+['"]([^'"]+)['"]/i,
        ];
        
        for (const pattern of patterns) {
          const match = message.match(pattern);
          if (match && match[1]) {
            return match[1];
          }
        }
        return null;
      };
    
    // Try to parse validation errors from error.data
    // Priority: error.data.error.details.innerException > error.data.error.details.message > error.data.error.message > error.data.message > error.message > error.statusMessage
    
    // First, check if error.data itself is the error structure (from server route)
    // Backend response structure: { success: false, error: { code, message, details: { innerException, ... } } }
    // Nuxt server route wraps it: { url, statusCode, statusMessage, message, stack, data: { success: false, error: {...} } }
    let errorData = null;
    if (error?.data) {
      // Check if error.data has nested error structure: { success: false, error: {...} }
      if (error.data.error && typeof error.data.error === 'object') {
        errorData = error.data.error;
      } 
      // Check if error.data.data has the backend error structure (Nuxt server route wraps it)
      else if (error.data.data && error.data.data.error && typeof error.data.data.error === 'object') {
        errorData = error.data.data.error;
      }
      // Check if error.data itself is the error structure (nested)
      else if (error.data.success === false && error.data.error) {
        errorData = error.data.error;
      }
      // Check if error.data.data has success: false structure
      else if (error.data.data && error.data.data.success === false && error.data.data.error) {
        errorData = error.data.data.error;
      }
      // Check if error.data is a string (simple error message)
      else if (typeof error.data === 'string') {
        errorMessage = error.data;
      }
    }
    
    if (errorData) {
      
      // Check for validation error details (array format)
      if (errorData.details && Array.isArray(errorData.details) && errorData.details.length > 0) {
        // Separate dataset-level and field-level errors
        const datasetLevelErrors: string[] = [];
        
        // Group errors by field
        errorData.details.forEach((detail: any) => {
          const fieldName = detail.field || '';
          const message = detail.message || t('automated-forms.view.messages.validationError');
          
          // Handle dataset-level validation errors (_expression field)
          if (fieldName === '_expression') {
            // Dataset-level validation - collect for summary
            datasetLevelErrors.push(message);
            return; // Skip field mapping for dataset-level validations
          }
          
          // Get field label if field exists
          let fieldLabel = fieldName;
          if (fieldName && dataset.value?.fields) {
            const field = dataset.value.fields.find((f: any) => f.name === fieldName);
            if (field) {
              fieldLabel = getFieldLabel(fieldName, field, form.value, form.value?.datasetName);
            }
          }
          
          // Add to field error map
          if (fieldName) {
            if (!fieldErrorMap[fieldName]) {
              fieldErrorMap[fieldName] = [];
            }
            // Use field label in error message
            fieldErrorMap[fieldName].push(message.replace(`Field '${fieldName}'`, fieldLabel).replace(`'${fieldName}'`, fieldLabel));
          }
        });
        
        // Set field errors
        fieldErrors.value = fieldErrorMap;
        
        // Build summary message
        if (!errorMessage) {
          errorMessage = errorData.message || t('automated-forms.view.messages.validationError');
        }
        
        // Build detailed error message for summary
        const errorParts: string[] = [];
        
        // Add dataset-level validation errors
        if (datasetLevelErrors.length > 0) {
          errorParts.push(...datasetLevelErrors.map(msg => `• ${msg}`));
        }
        
        // Add field-level validation errors
        const fieldErrorsList = Object.entries(fieldErrorMap).map(([fieldName, messages]) => {
          const field = dataset.value?.fields?.find((f: any) => f.name === fieldName);
          const fieldLabel = field ? getFieldLabel(fieldName, field, form.value, form.value?.datasetName) : fieldName;
          return `• ${fieldLabel}: ${messages.join(', ')}`;
        });
        
        if (fieldErrorsList.length > 0) {
          errorParts.push(...fieldErrorsList);
        }
        
        if (errorParts.length > 0) {
          errorMessage = `${errorMessage}\n\n${errorParts.join('\n')}`;
        }
      } 
      // Check for error details (object format - e.g., CREATE_FAILED)
      else if (errorData.details && typeof errorData.details === 'object' && !Array.isArray(errorData.details)) {
        const detailsObj = errorData.details as any;
        // Priority: innerException > message > errorData.message
        const detailMessage = detailsObj.innerException || detailsObj.message || errorData.message || '';
        
        // Try to extract field name from error message
        const extractedFieldName = extractFieldName(detailMessage);
        
        if (extractedFieldName) {
          // Get field label if field exists
          let fieldLabel = extractedFieldName;
          if (dataset.value?.fields) {
            const field = dataset.value.fields.find((f: any) => f.name === extractedFieldName);
            if (field) {
              fieldLabel = getFieldLabel(extractedFieldName, field, form.value, form.value?.datasetName);
            }
          }
          
          // Add to field error map
          if (!fieldErrorMap[extractedFieldName]) {
            fieldErrorMap[extractedFieldName] = [];
          }
          // Replace field name with field label in message
          const formattedMessage = detailMessage
            .replace(`field '${extractedFieldName}'`, fieldLabel)
            .replace(`Field '${extractedFieldName}'`, fieldLabel)
            .replace(`'${extractedFieldName}'`, fieldLabel);
          fieldErrorMap[extractedFieldName].push(formattedMessage);
          
          // Set field errors
          fieldErrors.value = fieldErrorMap;
          
          // Build error message
          errorMessage = errorData.message || t('automated-forms.view.messages.validationError');
          const validationErrors = Object.entries(fieldErrorMap).map(([fieldName, messages]) => {
            const field = dataset.value?.fields?.find((f: any) => f.name === fieldName);
            const fieldLabel = field ? getFieldLabel(fieldName, field, form.value, form.value?.datasetName) : fieldName;
            return `• ${fieldLabel}: ${messages.join(', ')}`;
          }).join('\n');
          
          if (validationErrors) {
            errorMessage = `${errorMessage}\n\n${validationErrors}`;
          }
        } else {
          // No field name extracted, show as general error (use innerException if available)
          errorMessage = detailMessage || errorData.message || t('automated-forms.view.messages.validationError');
        }
      } 
      // Fallback to error message
      else if (errorData.message) {
        errorMessage = errorData.message;
      } else if (typeof errorData === 'string') {
        errorMessage = errorData;
      }
    } 
    // Check error.data.message (if error.data.error doesn't exist)
    else if (error?.data?.message) {
      errorMessage = error.data.message;
    }
    
    // If we still have generic messages or empty, try to extract from error.data structure
    // This handles cases where error.data.error exists but wasn't caught above
    if ((!errorMessage || 
         errorMessage === 'internal server error' || 
         errorMessage === 'Internal Server Error' ||
         errorMessage.toLowerCase() === 'internal server error') && 
        error?.data) {
      const data = error.data;
      // Try nested error structure (for CREATE_FAILED, etc.)
      // First check error.data.error
      if (data.error && typeof data.error === 'object' && data.error.details?.innerException) {
        const detailMessage = data.error.details.innerException;
        errorMessage = detailMessage;
        
        // Try to extract field name and map to field
        const extractedFieldName = extractFieldName(detailMessage);
        if (extractedFieldName && dataset.value?.fields) {
          const field = dataset.value.fields.find((f: any) => f.name === extractedFieldName);
          if (field) {
            const fieldLabel = getFieldLabel(extractedFieldName, field, form.value, form.value?.datasetName);
            if (!fieldErrorMap[extractedFieldName]) {
              fieldErrorMap[extractedFieldName] = [];
            }
            const formattedMessage = detailMessage
              .replace(`field '${extractedFieldName}'`, fieldLabel)
              .replace(`Field '${extractedFieldName}'`, fieldLabel)
              .replace(`'${extractedFieldName}'`, fieldLabel);
            fieldErrorMap[extractedFieldName].push(formattedMessage);
            fieldErrors.value = fieldErrorMap;
            
            // Build error message with field label
            errorMessage = data.error.message || t('automated-forms.view.messages.validationError');
            const validationErrors = Object.entries(fieldErrorMap).map(([fieldName, messages]) => {
              const f = dataset.value?.fields?.find((f: any) => f.name === fieldName);
              const fl = f ? getFieldLabel(fieldName, f, form.value, form.value?.datasetName) : fieldName;
              return `• ${fl}: ${messages.join(', ')}`;
            }).join('\n');
            if (validationErrors) {
              errorMessage = `${errorMessage}\n\n${validationErrors}`;
            }
          } else {
            errorMessage = detailMessage;
          }
        } else {
          errorMessage = detailMessage;
        }
      } 
      // Check error.data.data.error (Nuxt wrapped structure)
      else if (data.data && data.data.error && typeof data.data.error === 'object' && data.data.error.details?.innerException) {
        const detailMessage = data.data.error.details.innerException;
        errorMessage = detailMessage;
        
        // Try to extract field name and map to field
        const extractedFieldName = extractFieldName(detailMessage);
        if (extractedFieldName && dataset.value?.fields) {
          const field = dataset.value.fields.find((f: any) => f.name === extractedFieldName);
          if (field) {
            const fieldLabel = getFieldLabel(extractedFieldName, field, form.value, form.value?.datasetName);
            if (!fieldErrorMap[extractedFieldName]) {
              fieldErrorMap[extractedFieldName] = [];
            }
            const formattedMessage = detailMessage
              .replace(`field '${extractedFieldName}'`, fieldLabel)
              .replace(`Field '${extractedFieldName}'`, fieldLabel)
              .replace(`'${extractedFieldName}'`, fieldLabel);
            fieldErrorMap[extractedFieldName].push(formattedMessage);
            fieldErrors.value = fieldErrorMap;
            
            // Build error message with field label
            errorMessage = data.data.error.message || t('automated-forms.view.messages.validationError');
            const validationErrors = Object.entries(fieldErrorMap).map(([fieldName, messages]) => {
              const f = dataset.value?.fields?.find((f: any) => f.name === fieldName);
              const fl = f ? getFieldLabel(fieldName, f, form.value, form.value?.datasetName) : fieldName;
              return `• ${fl}: ${messages.join(', ')}`;
            }).join('\n');
            if (validationErrors) {
              errorMessage = `${errorMessage}\n\n${validationErrors}`;
            }
          } else {
            errorMessage = detailMessage;
          }
        } else {
          errorMessage = detailMessage;
        }
      }
      else if (data.error && typeof data.error === 'object' && data.error.details?.message) {
        errorMessage = data.error.details.message;
      } else if (data.data && data.data.error && typeof data.data.error === 'object' && data.data.error.details?.message) {
        errorMessage = data.data.error.details.message;
      } else if (data.error && typeof data.error === 'object' && data.error.message && 
                 data.error.message !== 'internal server error' && 
                 data.error.message !== 'Internal Server Error') {
        errorMessage = data.error.message;
      } else if (data.data && data.data.error && typeof data.data.error === 'object' && data.data.error.message && 
                 data.data.error.message !== 'internal server error' && 
                 data.data.error.message !== 'Internal Server Error') {
        errorMessage = data.data.error.message;
      } else if (typeof data === 'string') {
        errorMessage = data;
      }
    }
    
    // Check error.message (generic error message - should be last, and skip generic messages)
    if ((!errorMessage || 
         errorMessage === 'internal server error' || 
         errorMessage === 'Internal Server Error' ||
         errorMessage.toLowerCase() === 'internal server error') &&
        error?.message && 
        error.message !== 'internal server error' && 
        error.message !== 'Internal Server Error' &&
        error.message.toLowerCase() !== 'internal server error') {
      errorMessage = error.message;
    } 
    // Check error.statusMessage (should be last, and skip generic messages)
    else if ((!errorMessage || 
              errorMessage === 'internal server error' || 
              errorMessage === 'Internal Server Error' ||
              errorMessage.toLowerCase() === 'internal server error') &&
             error?.statusMessage && 
             error.statusMessage !== 'Internal Server Error' &&
             error.statusMessage.toLowerCase() !== 'internal server error') {
      errorMessage = error.statusMessage;
    }
    
    // Fallback to default message if still empty or generic
    if (!errorMessage || 
        errorMessage === 'internal server error' || 
        errorMessage === 'Internal Server Error' ||
        errorMessage.toLowerCase() === 'internal server error') {
      errorMessage = formDialogMode.value === 'create' 
        ? t('automated-forms.view.messages.createError') 
        : t('automated-forms.view.messages.updateError');
    }
    
    formDialogError.value = errorMessage;
  } finally {
    formDialogLoading.value = false;
  }
};

// Close form dialog
const closeFormDialog = () => {
  formDialogReadOnly.value = false;
  showFormDialog.value = false;
  formDialogData.value = {};
  formDialogError.value = '';
  formDialogSuccess.value = '';
  fieldErrors.value = {}; // Clear field errors
  currentEditingItemId.value = null;
};


// Open delete confirmation
const deleteItem = (item: any) => {
  itemToDelete.value = item;
  deleteDialogError.value = '';
  showDeleteDialog.value = true;
};

// Confirm delete
const confirmDelete = async () => {
  if (!form.value || !itemToDelete.value) return;
  
  deleteDialogLoading.value = true;
  deleteDialogError.value = '';
  
  try {
    const dataId = itemToDelete.value.__dataId;
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(dataId)}`;
    await fetchFromDataGateway(url, 'DELETE');
    
    // Close dialog and refresh data
    showDeleteDialog.value = false;
    itemToDelete.value = null;
    if (useReportListView.value) {
      bumpReportRefresh();
    } else {
      await fetchDataItems();
    }
  } catch (error: any) {
    deleteDialogError.value = error.message || t('automated-forms.view.messages.deleteError');
    console.error('Error deleting item:', error);
  } finally {
    deleteDialogLoading.value = false;
  }
};

// Close delete dialog
const closeDeleteDialog = () => {
  showDeleteDialog.value = false;
  itemToDelete.value = null;
  deleteDialogError.value = '';
};

const showCloseDialog = ref(false);
const itemToClose = ref<any>(null);
const closeDialogLoading = ref(false);
const closeDialogError = ref('');

function rowIsClosed(item: any): boolean {
  const durum = String(rowRecord(item)?.durum || '').trim();
  return durum === 'kapali' || durum === 'pasif';
}

function canCloseRow(item: any): boolean {
  return chromeCloseInsteadOfDelete.value && canUpdate.value && !rowIsClosed(item);
}

function canShowDelete(item: any): boolean {
  if (chromeHideDelete.value) return false;
  return Boolean(canDelete.value);
}

const closeItem = (item: any) => {
  itemToClose.value = item;
  closeDialogError.value = '';
  showCloseDialog.value = true;
};

const confirmClose = async () => {
  if (!form.value || !dataset.value || !itemToClose.value) return;
  closeDialogLoading.value = true;
  closeDialogError.value = '';
  try {
    const record = rowRecord(itemToClose.value);
    const dataId = record.__dataId;
    const dataToSend: Record<string, unknown> = {};
    for (const field of dataset.value.fields || []) {
      if (record[field.name] !== undefined) dataToSend[field.name] = record[field.name];
    }
    dataToSend.durum = 'kapali';
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}/${encodeURIComponent(dataId)}`;
    await fetchFromDataGateway(url, 'PUT', dataToSend);
    showCloseDialog.value = false;
    itemToClose.value = null;
    await fetchDataItems();
  } catch (error: any) {
    closeDialogError.value = error.message || t('automated-forms.view.messages.updateError');
  } finally {
    closeDialogLoading.value = false;
  }
};

const dismissCloseDialog = () => {
  showCloseDialog.value = false;
  itemToClose.value = null;
  closeDialogError.value = '';
};

type AfRelationFieldConfig = {
  idField?: string;
  displayField?: string;
  filter?: string;
  filterField?: string;
  filterFrom?: string;
};

// Seed files used relationConfig; the designer stores relationFieldConfig. Both are read.
function relationFieldMap(): Record<string, AfRelationFieldConfig> {
  const cfg = form.value?.formConfig as
    | {
        relationFieldConfig?: Record<string, AfRelationFieldConfig>;
        relationConfig?: Record<string, AfRelationFieldConfig>;
      }
    | undefined;
  if (!cfg) return {};
  return { ...(cfg.relationConfig ?? {}), ...(cfg.relationFieldConfig ?? {}) };
}

const getRelationConfig = (fieldName: string) => {
  const config = relationFieldMap()[fieldName];
  if (!config?.filterFrom || !config.filterField) return config;
  const selected = relationId(formDialogData.value?.[config.filterFrom]).trim();
  const typed = `${config.filterField}:eq:${selected || '__none__'}`;
  const extra = config.filter?.trim();
  return { ...config, filter: extra ? `${typed},${extra}` : typed };
};

watch(
  () => [currentEditingItemId.value, relationId(formDialogData.value?.urunGrubuId)] as const,
  (current, previous) => {
    if (!previous || !showFormDialog.value) return;
    const [id, type] = current;
    const [prevId, prevType] = previous;
    if (id !== prevId || !prevType || type === prevType) return;
    const fields = form.value?.formConfig?.visibleFields || [];
    if (!fields.includes('markaId') || !fields.includes('urunGrubuId')) return;
    formDialogData.value.markaId = null;
  }
);

// Get field column span from layout config
const getFieldColumnSpan = (fieldName: string) => {
  if (!form.value || !form.value.formConfig || !form.value.formConfig.fieldLayout) {
    // Default: 12 for object, 6 for others
    const field = dataset.value?.fields?.find(f => f.name === fieldName);
    return field?.fieldType === 'object' ? 12 : 6;
  }
  
  const layout = form.value.formConfig.fieldLayout[fieldName];
  if (layout && layout.columnSpan) {
    return layout.columnSpan;
  }
  
  // Default: 12 for object, 6 for others
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  return field?.fieldType === 'object' ? 12 : 6;
};

// Get responsive column span (for better mobile/tablet/desktop layout)
const getResponsiveColumnSpan = (fieldName: string) => {
  const span = getFieldColumnSpan(fieldName);
  // For better responsive behavior:
  // - On mobile (xs): always 12 (full width)
  // - On tablet (sm): use span if <= 6, otherwise 12
  // - On desktop (md+): use configured span
  return {
    xs: 12,
    sm: span <= 6 ? span : 12,
    md: span,
    lg: span,
  };
};

// Get field group from layout config
const getFieldGroup = (fieldName: string): string => {
  if (!form.value || !form.value.formConfig || !form.value.formConfig.fieldLayout) {
    return '';
  }
  
  const layout = form.value.formConfig.fieldLayout[fieldName];
  return layout?.group || '';
};

// Group form fields by their group; order groups by formConfig.groupOrder when present
const groupedFormFields = computed(() => {
  if (!visibleFormFields.value || visibleFormFields.value.length === 0) {
    return [];
  }
  
  const groups: { [groupName: string]: any[] } = {};
  const ungrouped: any[] = [];
  
  visibleFormFields.value.forEach(field => {
    const groupName = getFieldGroup(field.name);
    if (groupName && groupName.trim()) {
      if (!groups[groupName]) {
        groups[groupName] = [];
      }
      groups[groupName].push(field);
    } else {
      ungrouped.push(field);
    }
  });
  
  const groupOrder = form.value?.formConfig?.groupOrder;
  const result: Array<{ groupName: string; fields: any[] }> = [];
  
  if (groupOrder && Array.isArray(groupOrder) && groupOrder.length > 0) {
    // Explicit order: groups in groupOrder first (in that order), then remaining groups, then ungrouped
    const seen = new Set<string>();
    groupOrder.forEach(name => {
      const n = (name && String(name).trim()) || '';
      if (n && groups[n]) {
        result.push({ groupName: n, fields: groups[n] });
        seen.add(n);
      }
    });
    Object.keys(groups).forEach(groupName => {
      if (!seen.has(groupName)) {
        result.push({ groupName, fields: groups[groupName] });
      }
    });
  } else {
    // Legacy: order = first occurrence in visibleFormFields (fieldOrder)
    Object.keys(groups).forEach(groupName => {
      result.push({ groupName, fields: groups[groupName] });
    });
  }
  
  if (ungrouped.length > 0) {
    result.push({ groupName: '', fields: ungrouped });
  }
  
  return result;
});

// Format cell value
const formatCellValue = (value: any, fieldName: string) => {
  if (value === null || value === undefined) return '-';
  
  // Get field definition
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  const fieldType = field?.fieldType || 'text';
  
  // CRITICAL: Check if value is already a string "[object Object]" - this means it was incorrectly stringified
  if (typeof value === 'string' && value === '[object Object]') {
    // This shouldn't happen, but if it does, try to get the actual object
    // This is a fallback for edge cases
    return value;
  }
  
  // Check if there's a displayField configured for this column
  const columnConfig = form.value?.listConfig?.columns?.find(c => c.fieldName === fieldName);
  const displayField = columnConfig?.displayField;
  
  // CRITICAL: Check for arrays FIRST (before type-specific checks)
  // Arrays are handled separately in template with chips, but we still need to handle them here
  // for cases where they're not displayed as chips
  if (Array.isArray(value)) {
    // For array of objects, handle based on field type
    if (value.length > 0 && typeof value[0] === 'object') {
      if (fieldType === 'person' || fieldType === 'persons') {
        // For person arrays, show DisplayName (firstName + lastName combination)
        return value.map(v => {
          if (typeof v === 'object' && v !== null) {
            // Try DisplayName first
            if (v.DisplayName !== undefined && v.DisplayName !== null && v.DisplayName !== '') {
              return String(v.DisplayName);
            }
            if (v.displayName !== undefined && v.displayName !== null && v.displayName !== '') {
              return String(v.displayName);
            }
            // Build from firstName + lastName
            const firstName = v.firstName || v.FirstName || '';
            const lastName = v.lastName || v.LastName || '';
            if (firstName || lastName) {
              return `${firstName} ${lastName}`.trim();
            }
            // Fallback to username, email, or __dataId
            return v.username || v.userName || v.Username || v.email || v.Email || v.__dataId || JSON.stringify(v);
          }
          return String(v);
        }).join(', ');
      } else if (fieldType === 'personGroup' || fieldType === 'personGroups') {
        // For personGroup arrays, show group name
        return value.map(v => v.Name || v.name || v.groupName || v.__dataId || JSON.stringify(v)).join(', ');
      } else if (displayField) {
        // For other arrays with displayField
        return value.map(v => v[displayField] || JSON.stringify(v)).join(', ');
      }
    }
    return value.join(', ');
  }
  
  // Handle object/relation fields with displayField
  if ((fieldType === 'object' || fieldType === 'relation') && displayField && typeof value === 'object' && value !== null) {
    // If value is an object and displayField is specified, try to get that field
    if (value[displayField] !== undefined) {
      return String(value[displayField]);
    }
    // If displayField not found in object, fall back to JSON stringify
    return JSON.stringify(value);
  }
  
  if (fieldType === 'bool') {
    return value ? t('automated-forms.view.cellFormat.yes') : t('automated-forms.view.cellFormat.no');
  }
  
  // Handle file field type
  if (fieldType === 'file') {
    // For file fields, return a special marker so template can render download link
    // Return the file path(s) as-is, template will handle rendering
    if (Array.isArray(value)) {
      return value; // Array of file paths
    }
    return value; // Single file path
  }
  
  if (fieldType === 'date') {
    return formatTrDisplayDate(value) || value;
  }

  if (fieldType === 'datetime') {
    // Check if there's custom formatting configured for this column
    const columnConfig = form.value?.listConfig?.columns?.find(c => c.fieldName === fieldName);
    if (columnConfig?.format && columnConfig.format.type === 'date') {
      // Use custom date formatting
      try {
        const date = new Date(value);
        if (isNaN(date.getTime())) return value;
        
        // Simple date formatting
        const day = String(date.getDate()).padStart(2, '0');
        const month = String(date.getMonth() + 1).padStart(2, '0');
        const year = date.getFullYear();
        const monthNames = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
        const monthNamesShort = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];
        
        let formatted = columnConfig.format.dateFormat
          .replace('DD', day)
          .replace('MM', month)
          .replace('YYYY', String(year))
          .replace('MMM', monthNamesShort[date.getMonth()])
          .replace('MMMM', monthNames[date.getMonth()]);
        
        // Add time if showTime is enabled
        if (columnConfig.format.showTime) {
          const hours = String(date.getHours()).padStart(2, '0');
          const minutes = String(date.getMinutes()).padStart(2, '0');
          const seconds = String(date.getSeconds()).padStart(2, '0');
          
          const timeFormat = columnConfig.format.timeFormat || 'HH:mm';
          let timeString = timeFormat
            .replace('HH', hours)
            .replace('mm', minutes)
            .replace('ss', seconds);
          
          formatted = `${formatted} ${timeString}`;
        }
        
        return formatted;
      } catch (e) {
        // Fall back to default formatting if custom formatting fails
      }
    }
    
    // Default datetime formatting
    return formatTrDisplayDate(value) || value;
  }
  
  // CRITICAL: Check person and personGroup types BEFORE object type
  // Otherwise object type will catch them and return JSON.stringify
  // Support both singular (person, personGroup) and plural (persons, personGroups) field types
  if (fieldType === 'person' || fieldType === 'persons') {
    // For person fields, show DisplayName (firstName + lastName combination)
    // Check if value is an object (expanded person data)
    if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
      // PRIORITY 1: Try DisplayName first (if it exists as computed property)
      if (value.DisplayName !== undefined && value.DisplayName !== null && value.DisplayName !== '') {
        return String(value.DisplayName);
      }
      if (value.displayName !== undefined && value.displayName !== null && value.displayName !== '') {
        return String(value.displayName);
      }
      
      // PRIORITY 2: Build DisplayName from firstName + lastName
      const firstName = value.firstName || value.FirstName || '';
      const lastName = value.lastName || value.LastName || '';
      if (firstName || lastName) {
        return `${firstName} ${lastName}`.trim();
      }
      
      // PRIORITY 3: Fallback to username if available
      if (value.username !== undefined && value.username !== null && value.username !== '') {
        return String(value.username);
      }
      if (value.userName !== undefined && value.userName !== null && value.userName !== '') {
        return String(value.userName);
      }
      if (value.Username !== undefined && value.Username !== null && value.Username !== '') {
        return String(value.Username);
      }
      
      // PRIORITY 4: Fallback to email
      if (value.email !== undefined && value.email !== null && value.email !== '') {
        return String(value.email);
      }
      if (value.Email !== undefined && value.Email !== null && value.Email !== '') {
        return String(value.Email);
      }
      
      // Last fallback: __dataId
      if (value.__dataId) {
        return String(value.__dataId);
      }
      
      return JSON.stringify(value);
    }
    if (Array.isArray(value)) {
      return value
        .map((item) => (typeof item === 'string' ? personLabelCache.value[item] || item : String(item)))
        .join(', ');
    }
    if (typeof value === 'string') {
      return personLabelCache.value[value] || value;
    }
    return String(value);
  }
  
  if (fieldType === 'personGroup' || fieldType === 'personGroups') {
    // For personGroup fields, show group name
    // Check if value is an object (expanded group data)
    if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
      // Try Name first (case-sensitive, then case-insensitive)
      if (value.Name !== undefined && value.Name !== null) {
        return String(value.Name);
      }
      if (value.name !== undefined && value.name !== null) {
        return String(value.name);
      }
      // Fallback: try common field names
      const commonFields = ['GroupName', 'groupName', 'title', 'label'];
      for (const commonField of commonFields) {
        if (value[commonField] !== undefined && value[commonField] !== null) {
          return String(value[commonField]);
        }
      }
      // Last fallback: __dataId
      if (value.__dataId) {
        return String(value.__dataId);
      }
      // If still nothing found, return object keys for debugging
      const keys = Object.keys(value);
      if (keys.length > 0) {
        // Return first available property value
        return String(value[keys[0]]);
      }
      return JSON.stringify(value);
    }
    // If not an object or is array, return as string (arrays handled separately)
    if (Array.isArray(value)) {
      return value.join(', ');
    }
    // If value is a string, return as is (might be ID if expansion not done)
    if (typeof value === 'string') {
      return value;
    }
    // For other types, convert to string safely
    return String(value);
  }
  
  if (fieldType === 'object') {
    // If no displayField configured, show JSON
    return JSON.stringify(value);
  }
  
  if (fieldType === 'relation') {
    const effectiveDisplayField = getEffectiveListDisplayField(fieldName);
    const fromObject = relationObjectLabel(value, effectiveDisplayField);
    if (fromObject) return fromObject;

    const id = relationId(value).trim();
    if (id) {
      const cached = relationListLabelCache.value[fieldName]?.[id];
      if (cached && cached !== id) return cached;
      const sibling = dataItems.value.find((row) => rowDataId(row) === id);
      const siblingLabel = sibling?.[effectiveDisplayField];
      if (siblingLabel != null && String(siblingLabel).trim() && String(siblingLabel).trim() !== id) {
        return String(siblingLabel).trim();
      }
      return id;
    }
    return '-';
  }
  
  if (fieldType === 'select' && field) {
    const match = parseAfStaticSelectItems(field).find((item) => item.value === String(value));
    if (match) return getOptionLabel(dataset.value?.name, fieldName, match.value, match.label);
  }

  // Convert to string first
  let stringValue = String(value);
  
  // Apply formatting if configured (after all type-specific formatting)
  // Note: columnConfig is already defined above, reuse it
  if (columnConfig?.format && columnConfig.format.type && columnConfig.format.type !== 'none') {
    stringValue = applyFormatting(stringValue, columnConfig.format);
  }
  
  return stringValue;
};

// Get field type for a field name
const getFieldType = (fieldName: string): string => {
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  return field?.fieldType || 'text';
};

// Path from file value: legacy string or new format { path, file_name, file_ext, ... }
const getPathFromFileValue = (v: any): string | null => {
  if (v == null) return null;
  if (typeof v === 'string') return v.trim() || null;
  if (typeof v === 'object' && v && typeof v.path === 'string') return v.path.trim() || null;
  return null;
};

// Uzantıyı nokta ile ekler; zaten varsa eklemez
const withFileExtension = (baseName: string, fileExt?: string | null): string => {
  if (!fileExt || typeof fileExt !== 'string') return baseName;
  const ext = fileExt.startsWith('.') ? fileExt : `.${fileExt}`;
  return baseName.toLowerCase().endsWith(ext.toLowerCase()) ? baseName : baseName + ext;
};

// Display name: file_name + file_ext (veritabanındaki kayıtlı ad + uzantı)
const getFileName = (v: any): string => {
  if (!v) return '-';
  const base = (typeof v === 'object' && v.file_name) ? String(v.file_name) : (getPathFromFileValue(v)?.split('/').pop() || '-');
  return typeof v === 'object' && v ? withFileExtension(base, v.file_ext) : base;
};

function revokeFilePreviewObjectUrl() {
  if (filePreviewObjectUrl.value) {
    URL.revokeObjectURL(filePreviewObjectUrl.value);
    filePreviewObjectUrl.value = null;
  }
}

async function openFilePreview(fileValue: any) {
  const path = getPathFromFileValue(fileValue);
  if (!path) return;
  revokeFilePreviewObjectUrl();
  filePreviewPath.value = path;
  filePreviewFileName.value = getFileName(fileValue);
  filePreviewImageUrl.value = null;
  filePreviewLoading.value = true;
  filePreviewIsImage.value = false;
  filePreviewKind.value = '';
  showFilePreviewDialog.value = true;
  try {
    const metaRes = await fetchFromDataGateway(`/api/v1/files/metadata?filePath=${encodeURIComponent(path)}`, 'GET');
    const mime = metaRes?.data?.mimeType || 'application/octet-stream';
    const name = filePreviewFileName.value.toLowerCase();
    const kind = mime.startsWith('image/') || /\.(jpe?g|png|webp|gif)$/.test(name)
      ? 'image'
      : mime === 'application/pdf' || name.endsWith('.pdf')
        ? 'pdf'
        : 'other';
    filePreviewKind.value = kind;
    filePreviewIsImage.value = kind === 'image';
    if (kind === 'image' || kind === 'pdf') {
      const blob = await fetchBlobFromDataGateway(`/api/v1/files/download?filePath=${encodeURIComponent(path)}`);
      const typed = kind === 'pdf' && blob.type !== 'application/pdf'
        ? new Blob([await blob.arrayBuffer()], { type: 'application/pdf' })
        : blob;
      revokeFilePreviewObjectUrl();
      const url = URL.createObjectURL(typed);
      filePreviewObjectUrl.value = url;
      filePreviewImageUrl.value = url;
    }
  } catch (err) {
    console.error('Dosya önizleme yüklenemedi:', err);
  } finally {
    filePreviewLoading.value = false;
  }
}

function closeFilePreview() {
  showFilePreviewDialog.value = false;
  revokeFilePreviewObjectUrl();
  filePreviewPath.value = null;
  filePreviewFileName.value = '';
  filePreviewImageUrl.value = null;
  filePreviewIsImage.value = false;
  filePreviewKind.value = '';
}

async function downloadPreviewFile() {
  if (!filePreviewPath.value || !filePreviewFileName.value) return;
  try {
    const blob = await fetchBlobFromDataGateway(`/api/v1/files/download?filePath=${encodeURIComponent(filePreviewPath.value)}`);
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filePreviewFileName.value;
    a.click();
    URL.revokeObjectURL(url);
  } catch (err) {
    console.error('İndirme hatası:', err);
  }
}

watch(showFilePreviewDialog, (open) => {
  if (!open) {
    revokeFilePreviewObjectUrl();
    filePreviewPath.value = null;
    filePreviewFileName.value = '';
    filePreviewImageUrl.value = null;
    filePreviewIsImage.value = false;
    filePreviewKind.value = '';
  }
});

// Apply formatting to a value
const applyFormatting = (value: string, format: any): string => {
  if (!format || !format.type || format.type === 'none') {
    return value;
  }
  
  try {
    switch (format.type) {
      case 'regex':
        if (format.pattern && format.replacement !== undefined) {
          try {
            // Try to parse as regex pattern (e.g., "/pattern/flags" or just "pattern")
            let regex: RegExp;
            if (format.pattern.startsWith('/') && format.pattern.lastIndexOf('/') > 0) {
              // Full regex pattern: /pattern/flags
              const lastSlash = format.pattern.lastIndexOf('/');
              const pattern = format.pattern.substring(1, lastSlash);
              const flags = format.pattern.substring(lastSlash + 1);
              regex = new RegExp(pattern, flags);
            } else {
              // Simple pattern
              regex = new RegExp(format.pattern, 'g');
            }
            return value.replace(regex, format.replacement || '');
          } catch (e) {
            console.error('Invalid regex pattern:', format.pattern, e);
            return value;
          }
        }
        return value;
        
      case 'number':
        const numValue = parseFloat(value);
        if (isNaN(numValue)) return value;
        
        let formatted = numValue.toFixed(format.decimalPlaces ?? 2);
        
        if (format.thousandSeparator) {
          const parts = formatted.split('.');
          parts[0] = parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ',');
          formatted = parts.join('.');
        }
        
        return formatted;
        
      case 'currency':
        const currencyValue = parseFloat(value);
        if (isNaN(currencyValue)) return value;
        
        let currencyFormatted = currencyValue.toFixed(format.decimalPlaces ?? 2);
        
        if (format.thousandSeparator) {
          const parts = currencyFormatted.split('.');
          parts[0] = parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ',');
          currencyFormatted = parts.join('.');
        }
        
        const symbol = format.currencySymbol || '₺';
        return `${symbol} ${currencyFormatted}`;
        
      case 'date':
        if (!format.dateFormat) return value;
        
        try {
          const date = new Date(value);
          if (isNaN(date.getTime())) return value;
          
          // Simple date formatting (can be enhanced with a library like date-fns)
          const day = String(date.getDate()).padStart(2, '0');
          const month = String(date.getMonth() + 1).padStart(2, '0');
          const year = date.getFullYear();
          const monthNames = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
          const monthNamesShort = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];
          
          let formatted = format.dateFormat
            .replace('DD', day)
            .replace('MM', month)
            .replace('YYYY', String(year))
            .replace('MMM', monthNamesShort[date.getMonth()])
            .replace('MMMM', monthNames[date.getMonth()]);
          
          // Add time if showTime is enabled
          if (format.showTime) {
            const hours = String(date.getHours()).padStart(2, '0');
            const minutes = String(date.getMinutes()).padStart(2, '0');
            const seconds = String(date.getSeconds()).padStart(2, '0');
            
            const timeFormat = format.timeFormat || 'HH:mm';
            let timeString = timeFormat
              .replace('HH', hours)
              .replace('mm', minutes)
              .replace('ss', seconds);
            
            formatted = `${formatted} ${timeString}`;
          }
          
          return formatted;
        } catch (e) {
          return value;
        }
        
      case 'text-transform':
        if (format.textTransform === 'uppercase') {
          return value.toUpperCase();
        } else if (format.textTransform === 'lowercase') {
          return value.toLowerCase();
        } else if (format.textTransform === 'capitalize') {
          return value.charAt(0).toUpperCase() + value.slice(1).toLowerCase();
        }
        return value;
        
      case 'color':
        // Simple color formatting - return value as is, color will be applied via style binding
        return value;
        
      case 'conditional-color':
        // Conditional color formatting - return value as is, color will be applied via style binding
        return value;
        
      default:
        return value;
    }
  } catch (error) {
    console.error('Error applying formatting:', error);
    return value;
  }
};

// Check if field is an array relation field
const isArrayRelationField = (fieldName: string): boolean => {
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  return field?.fieldType === 'relation' && field?.isArray === true;
};

// Check if field is an array person field
const isArrayPersonField = (fieldName: string): boolean => {
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  return (field?.fieldType === 'person' || field?.fieldType === 'persons') && field?.isArray === true;
};

// Check if field is an array personGroup field
const isArrayPersonGroupField = (fieldName: string): boolean => {
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  return (field?.fieldType === 'personGroup' || field?.fieldType === 'personGroups') && field?.isArray === true;
};

// Get array display style for a field
const getArrayDisplayStyle = (fieldName: string): string => {
  if (!form.value || !form.value.listConfig || !form.value.listConfig.columns) {
    return 'chip'; // Default if form not loaded
  }
  const columnConfig = form.value.listConfig.columns.find(c => c.fieldName === fieldName);
  if (!columnConfig) {
    return 'chip'; // Default if column config not found
  }
  return columnConfig.arrayDisplayStyle || 'chip';
};

// Get array separator for text-separator style
const getArraySeparator = (fieldName: string): string => {
  if (!form.value || !form.value.listConfig || !form.value.listConfig.columns) {
    return ' | '; // Default if form not loaded
  }
  const columnConfig = form.value.listConfig.columns.find(c => c.fieldName === fieldName);
  if (!columnConfig) {
    return ' | '; // Default if column config not found
  }
  return columnConfig.arraySeparator || ' | ';
};

// Get cell style based on color formatting
const getCellStyle = (value: any, fieldName: string, rowData?: any): Record<string, string> => {
  if (!form.value || !form.value.listConfig || !form.value.listConfig.columns) {
    return {};
  }
  
  const columnConfig = form.value.listConfig.columns.find(c => c.fieldName === fieldName);
  if (!columnConfig || !columnConfig.format) {
    return {};
  }
  
  const format = columnConfig.format;
  const style: Record<string, string> = {};
  
  // Simple color formatting
  if (format.type === 'color') {
    if (format.textColor) {
      if (format.textColor === 'custom' && format.customTextColor) {
        // Custom color from customTextColor field
        style.color = format.customTextColor;
      } else if (format.textColor.startsWith('#') || format.textColor.startsWith('rgb')) {
        // Direct color value (hex or rgb)
        style.color = format.textColor;
      } else {
        // Vuetify color name - try to use theme color
        const vuetifyColors: Record<string, string> = {
          primary: 'rgb(var(--v-theme-primary))',
          secondary: 'rgb(var(--v-theme-secondary))',
          success: 'rgb(var(--v-theme-success))',
          error: 'rgb(var(--v-theme-error))',
          warning: 'rgb(var(--v-theme-warning))',
          info: 'rgb(var(--v-theme-info))',
        };
        style.color = vuetifyColors[format.textColor] || format.textColor;
      }
    }
    
    if (format.backgroundColor) {
      if (format.backgroundColor === 'custom' && format.customBackgroundColor) {
        // Custom color from customBackgroundColor field
        style.backgroundColor = format.customBackgroundColor;
      } else if (format.backgroundColor.startsWith('#') || format.backgroundColor.startsWith('rgb')) {
        // Direct color value (hex or rgb)
        style.backgroundColor = format.backgroundColor;
      } else {
        // Vuetify color name - try to use theme color
        const vuetifyColors: Record<string, string> = {
          primary: 'rgb(var(--v-theme-primary))',
          secondary: 'rgb(var(--v-theme-secondary))',
          success: 'rgb(var(--v-theme-success))',
          error: 'rgb(var(--v-theme-error))',
          warning: 'rgb(var(--v-theme-warning))',
          info: 'rgb(var(--v-theme-info))',
        };
        style.backgroundColor = vuetifyColors[format.backgroundColor] || format.backgroundColor;
      }
    }
    
    return style;
  }
  
  // Conditional color formatting
  if (format.type === 'conditional-color' && format.conditions && format.conditions.length > 0) {
    // Check each condition
    for (const condition of format.conditions) {
      if (evaluateCondition(value, condition, fieldName, rowData)) {
        // Condition matches - apply colors
        if (condition.textColor) {
          if (condition.textColor === 'custom' && condition.customTextColor) {
            style.color = condition.customTextColor;
          } else if (condition.textColor.startsWith('#') || condition.textColor.startsWith('rgb')) {
            style.color = condition.textColor;
          } else {
            const vuetifyColors: Record<string, string> = {
              primary: 'rgb(var(--v-theme-primary))',
              secondary: 'rgb(var(--v-theme-secondary))',
              success: 'rgb(var(--v-theme-success))',
              error: 'rgb(var(--v-theme-error))',
              warning: 'rgb(var(--v-theme-warning))',
              info: 'rgb(var(--v-theme-info))',
            };
            style.color = vuetifyColors[condition.textColor] || condition.textColor;
          }
        }
        
        if (condition.backgroundColor) {
          if (condition.backgroundColor === 'custom' && condition.customBackgroundColor) {
            style.backgroundColor = condition.customBackgroundColor;
          } else if (condition.backgroundColor.startsWith('#') || condition.backgroundColor.startsWith('rgb')) {
            style.backgroundColor = condition.backgroundColor;
          } else {
            const vuetifyColors: Record<string, string> = {
              primary: 'rgb(var(--v-theme-primary))',
              secondary: 'rgb(var(--v-theme-secondary))',
              success: 'rgb(var(--v-theme-success))',
              error: 'rgb(var(--v-theme-error))',
              warning: 'rgb(var(--v-theme-warning))',
              info: 'rgb(var(--v-theme-info))',
            };
            style.backgroundColor = vuetifyColors[condition.backgroundColor] || condition.backgroundColor;
          }
        }
        
        return style; // Return first matching condition
      }
    }
    
    // No condition matched - use default colors
    if (format.defaultTextColor) {
      if (format.defaultTextColor === 'custom' && format.customDefaultTextColor) {
        style.color = format.customDefaultTextColor;
      } else if (format.defaultTextColor.startsWith('#') || format.defaultTextColor.startsWith('rgb')) {
        style.color = format.defaultTextColor;
      } else {
        const vuetifyColors: Record<string, string> = {
          primary: 'rgb(var(--v-theme-primary))',
          secondary: 'rgb(var(--v-theme-secondary))',
          success: 'rgb(var(--v-theme-success))',
          error: 'rgb(var(--v-theme-error))',
          warning: 'rgb(var(--v-theme-warning))',
          info: 'rgb(var(--v-theme-info))',
        };
        style.color = vuetifyColors[format.defaultTextColor] || format.defaultTextColor;
      }
    }
    
    if (format.defaultBackgroundColor) {
      if (format.defaultBackgroundColor === 'custom' && format.customDefaultBackgroundColor) {
        style.backgroundColor = format.customDefaultBackgroundColor;
      } else if (format.defaultBackgroundColor.startsWith('#') || format.defaultBackgroundColor.startsWith('rgb')) {
        style.backgroundColor = format.defaultBackgroundColor;
      } else {
        const vuetifyColors: Record<string, string> = {
          primary: 'rgb(var(--v-theme-primary))',
          secondary: 'rgb(var(--v-theme-secondary))',
          success: 'rgb(var(--v-theme-success))',
          error: 'rgb(var(--v-theme-error))',
          warning: 'rgb(var(--v-theme-warning))',
          info: 'rgb(var(--v-theme-info))',
        };
        style.backgroundColor = vuetifyColors[format.defaultBackgroundColor] || format.defaultBackgroundColor;
      }
    }
    
    return style;
  }
  
  return {};
};

// Evaluate condition for conditional color formatting
const evaluateCondition = (value: any, condition: any, currentFieldName: string, rowData?: any): boolean => {
  if (!condition || !condition.operator) {
    return false;
  }
  
  // Get the value to compare (from specified field or current field)
  let compareValue = value;
  if (condition.field && condition.field !== currentFieldName && rowData) {
    // Get value from another field in the same row
    compareValue = rowData[condition.field];
  }
  
  const conditionValue = condition.value;
  const operator = condition.operator;
  
  try {
    switch (operator) {
      case 'eq':
        return String(compareValue) === String(conditionValue);
      case 'ne':
        return String(compareValue) !== String(conditionValue);
      case 'gt':
        return Number(compareValue) > Number(conditionValue);
      case 'gte':
        return Number(compareValue) >= Number(conditionValue);
      case 'lt':
        return Number(compareValue) < Number(conditionValue);
      case 'lte':
        return Number(compareValue) <= Number(conditionValue);
      case 'contains':
        return String(compareValue).toLowerCase().includes(String(conditionValue).toLowerCase());
      case 'startsWith':
        return String(compareValue).toLowerCase().startsWith(String(conditionValue).toLowerCase());
      case 'endsWith':
        return String(compareValue).toLowerCase().endsWith(String(conditionValue).toLowerCase());
      case 'in':
        if (Array.isArray(conditionValue)) {
          return conditionValue.includes(compareValue);
        }
        return String(conditionValue).split(',').map(v => v.trim()).includes(String(compareValue));
      case 'notIn':
        if (Array.isArray(conditionValue)) {
          return !conditionValue.includes(compareValue);
        }
        return !String(conditionValue).split(',').map(v => v.trim()).includes(String(compareValue));
      default:
        return false;
    }
  } catch (error) {
    return false;
  }
};

// Get display value for array item (relation, person, personGroup field)
const CHIP_COLORS = new Set(['primary', 'secondary', 'info', 'success', 'warning', 'error']);

function relationChipColor(fieldName: string, value: any): string {
  if (value == null || value === '' || Array.isArray(value)) return '';
  const direct = typeof value === 'object' ? String(value.color || '').trim() : '';
  if (CHIP_COLORS.has(direct)) return direct;
  const id = typeof value === 'string' ? value.trim() : String(value.__dataId || value.id || '').trim();
  const cached = relationListColorCache.value[fieldName]?.[id] || '';
  return CHIP_COLORS.has(cached) ? cached : '';
}

function arrayChipColor(fieldName: string, arrayItem: any): string {
  const direct = arrayItem && typeof arrayItem === 'object' ? String(arrayItem.color || '').trim() : '';
  if (CHIP_COLORS.has(direct)) return direct;
  const id = typeof arrayItem === 'string'
    ? arrayItem.trim()
    : String(arrayItem?.__dataId || arrayItem?.id || '').trim();
  const cached = relationListColorCache.value[fieldName]?.[id] || '';
  return CHIP_COLORS.has(cached) ? cached : 'primary';
}

const getArrayItemDisplayValue = (arrayItem: any, fieldName: string): string => {
  if (!arrayItem || typeof arrayItem !== 'object') {
    const id = String(arrayItem || '').trim();
    return personLabelCache.value[id] || relationListLabelCache.value[fieldName]?.[id] || id || '-';
  }
  
  // Get field definition
  const field = dataset.value?.fields?.find(f => f.name === fieldName);
  const fieldType = field?.fieldType;
  
  // Handle person fields (support both singular and plural)
  if (fieldType === 'person' || fieldType === 'persons') {
    // PRIORITY 1: Try DisplayName first (if it exists as computed property)
    if (arrayItem.DisplayName !== undefined && arrayItem.DisplayName !== null && arrayItem.DisplayName !== '') {
      return String(arrayItem.DisplayName);
    }
    if (arrayItem.displayName !== undefined && arrayItem.displayName !== null && arrayItem.displayName !== '') {
      return String(arrayItem.displayName);
    }
    
    // PRIORITY 2: Build DisplayName from firstName + lastName
    const firstName = arrayItem.firstName || arrayItem.FirstName || '';
    const lastName = arrayItem.lastName || arrayItem.LastName || '';
    if (firstName || lastName) {
      return `${firstName} ${lastName}`.trim();
    }
    
    // PRIORITY 3: Fallback to username
    if (arrayItem.username !== undefined && arrayItem.username !== null && arrayItem.username !== '') {
      return String(arrayItem.username);
    }
    if (arrayItem.userName !== undefined && arrayItem.userName !== null && arrayItem.userName !== '') {
      return String(arrayItem.userName);
    }
    if (arrayItem.Username !== undefined && arrayItem.Username !== null && arrayItem.Username !== '') {
      return String(arrayItem.Username);
    }
    
    // PRIORITY 4: Fallback to email
    if (arrayItem.email !== undefined && arrayItem.email !== null && arrayItem.email !== '') {
      return String(arrayItem.email);
    }
    if (arrayItem.Email !== undefined && arrayItem.Email !== null && arrayItem.Email !== '') {
      return String(arrayItem.Email);
    }
    
    // Last fallback: __dataId
    if (arrayItem.__dataId) {
      return String(arrayItem.__dataId);
    }
  }
  
  // Handle personGroup fields (support both singular and plural)
  if (fieldType === 'personGroup' || fieldType === 'personGroups') {
    if (arrayItem.Name !== undefined) {
      return String(arrayItem.Name);
    }
    // Fallback: try common field names (case-insensitive)
    const commonFields = ['Name', 'name', 'GroupName', 'groupName', 'title', 'label'];
    for (const commonField of commonFields) {
      if (arrayItem[commonField] !== undefined) {
        return String(arrayItem[commonField]);
      }
    }
    // Last fallback: __dataId
    if (arrayItem.__dataId) {
      return String(arrayItem.__dataId);
    }
  }
  
  // Handle relation fields (existing logic)
  // Check if there's a displayField configured for this column
  const columnConfig = form.value?.listConfig?.columns?.find(c => c.fieldName === fieldName);
  const displayField = columnConfig?.displayField;
  
  // Try to use displayField from listConfig
  if (displayField && arrayItem[displayField] !== undefined) {
    return String(arrayItem[displayField]);
  }
  
  // Try to use displayField from formConfig relationFieldConfig
  const relationConfig = getRelationConfig(fieldName);
  if (relationConfig?.displayField && arrayItem[relationConfig.displayField] !== undefined) {
    return String(arrayItem[relationConfig.displayField]);
  }
  
  // Fallback: try common field names (name, title, label)
  const commonFields = ['name', 'title', 'label', 'text'];
  for (const commonField of commonFields) {
    if (arrayItem[commonField] !== undefined) {
      return String(arrayItem[commonField]);
    }
  }
  
  // Last fallback: use __dataId
  if (arrayItem.__dataId) {
    return String(arrayItem.__dataId);
  }
  
  // If nothing found, return a truncated JSON
  const jsonStr = JSON.stringify(arrayItem);
  return jsonStr.length > 30 ? jsonStr.substring(0, 30) + '...' : jsonStr;
};

// Export functions
const exportToJSON = async () => {
  if (!form.value || !dataset.value) return;
  
  try {
    loading.value = true;
    
    // Fetch all data (without pagination)
    const queryParams = new URLSearchParams();
    
    // Add filter if available
    const filterString = await resolveListFilter();
    if (filterString) {
      queryParams.append('filter', filterString);
    }
    
    // Add search if enabled and provided
    if (form.value.listConfig?.enableSearch && searchQuery.value && searchQuery.value.trim()) {
      queryParams.append('search', searchQuery.value.trim());
    }
    
    // Fetch all data (use a large limit or fetch without limit)
    queryParams.append('limit', '10000'); // Large limit to get all data
    
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}?${queryParams.toString()}`;
    const response = await fetchFromDataGateway(url, 'GET');
    
    let itemsArray: any[] = [];
    if (Array.isArray(response)) {
      itemsArray = response;
    } else {
      itemsArray = response.items || response.Items || [];
    }
    if (mineOnly.value && mineFieldNames().length > 1) {
      itemsArray = itemsArray.filter((row) => rowMatchesMine(row));
    }
    
    // Get visible columns (excluding actions)
    const visibleHeaders = tableHeaders.value.filter(h => h.key !== 'actions' && h.key !== 'data-table-expand');
    
    // Create export data with field names as keys
    const exportData = itemsArray.map(item => {
      const exportItem: any = {};
      visibleHeaders.forEach(header => {
        exportItem[header.key] = item[header.key] ?? null;
      });
      return exportItem;
    });
    
    // Create JSON blob
    const jsonString = JSON.stringify(exportData, null, 2);
    const blob = new Blob([jsonString], { type: 'application/json' });
    const url_blob = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url_blob;
    link.download = `${form.value.formCode || 'export'}_${new Date().toISOString().split('T')[0]}.json`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url_blob);
  } catch (error: any) {
    console.error('JSON export error:', error);
    errorMessage.value = error.message || t('automated-forms.view.messages.exportError');
  } finally {
    loading.value = false;
  }
};

const exportToCSV = async () => {
  if (!form.value || !dataset.value) return;
  
  try {
    loading.value = true;
    
    // Fetch all data (without pagination)
    const queryParams = new URLSearchParams();
    
    // Add filter if available
    const filterString = await resolveListFilter();
    if (filterString) {
      queryParams.append('filter', filterString);
    }
    
    // Add search if enabled and provided
    if (form.value.listConfig?.enableSearch && searchQuery.value && searchQuery.value.trim()) {
      queryParams.append('search', searchQuery.value.trim());
    }
    
    // Fetch all data (use a large limit or fetch without limit)
    queryParams.append('limit', '10000'); // Large limit to get all data
    
    const url = `/api/v1/data/${encodeURIComponent(form.value.datasetName)}?${queryParams.toString()}`;
    const response = await fetchFromDataGateway(url, 'GET');
    
    let itemsArray: any[] = [];
    if (Array.isArray(response)) {
      itemsArray = response;
    } else {
      itemsArray = response.items || response.Items || [];
    }
    if (mineOnly.value && mineFieldNames().length > 1) {
      itemsArray = itemsArray.filter((row) => rowMatchesMine(row));
    }
    
    // Get visible columns (excluding actions)
    const visibleHeaders = tableHeaders.value.filter(h => h.key !== 'actions' && h.key !== 'data-table-expand');
    
    // Helper function to escape CSV values
    const escapeCSV = (value: any): string => {
      if (value === null || value === undefined) {
        return '';
      }
      const stringValue = String(value);
      // If value contains comma, quote, or newline, wrap in quotes and escape quotes
      if (stringValue.includes(',') || stringValue.includes('"') || stringValue.includes('\n')) {
        return `"${stringValue.replace(/"/g, '""')}"`;
      }
      return stringValue;
    };
    
    // Create CSV header row (escape headers too)
    const headers = visibleHeaders.map(h => escapeCSV(h.title));
    const csvRows: string[] = [headers.join(',')];
    
    // Create CSV data rows
    itemsArray.forEach(item => {
      const row = visibleHeaders.map(header => {
        const value = item[header.key];
        return escapeCSV(value);
      });
      csvRows.push(row.join(','));
    });
    
    // Create CSV blob with UTF-8 BOM for Excel compatibility (Turkish characters)
    const csvString = csvRows.join('\n');
    // Add UTF-8 BOM for proper encoding in Excel
    const BOM = '\uFEFF';
    const csvWithBOM = BOM + csvString;
    const blob = new Blob([csvWithBOM], { type: 'text/csv;charset=utf-8;' });
    const url_blob = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url_blob;
    link.download = `${form.value.formCode || 'export'}_${new Date().toISOString().split('T')[0]}.csv`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url_blob);
  } catch (error: any) {
    console.error('CSV export error:', error);
    errorMessage.value = error.message || t('automated-forms.view.messages.exportError');
  } finally {
    loading.value = false;
  }
};

// Get form name with i18n support
const getFormName = (): string => {
  if (!form.value) return '';
  
  // Try i18n key first: automated-forms.forms.{formCode}.formName
  if (form.value.formCode) {
    const formNameKey = `automated-forms.forms.${form.value.formCode}.formName`;
    const translated = t(formNameKey);
    if (translated !== formNameKey) {
      return translated;
    }
  }
  
  // Fallback to form.formName
  return form.value.formName || '';
};

// Get form description with i18n support
const getFormDescription = (): string => {
  if (!form.value || !form.value.description) return '';
  
  // Try i18n key first: automated-forms.forms.{formCode}.description
  if (form.value.formCode) {
    const descriptionKey = `automated-forms.forms.${form.value.formCode}.description`;
    const translated = t(descriptionKey);
    if (translated !== descriptionKey) {
      return translated;
    }
  }
  
  // Fallback to form.description
  return form.value.description || '';
};
</script>

<template>
  <BaseBreadcrumb v-if="!embeddedFormCode" :title="page.title" :breadcrumbs="breadcrumbs" />
  
  <v-card :elevation="embeddedFormCode ? 0 : 10">
    <v-card-item class="af-automated-form-list-card-item">
      <!-- Toolbar -->
      <div class="d-flex justify-space-between align-center mb-4 flex-wrap ga-3">
        <div class="d-flex ga-3 align-center">
          <v-btn
            v-if="canCreate && !chromeHideCreate && !form?.listConfig?.approvalInbox && !form?.listConfig?.paymentInbox"
            color="primary"
            variant="flat"
            @click="createNewItem(embeddedPresets())"
            :disabled="loading || !form || !dataset"
          >
            <template #prepend>
              <PlusIcon size="18" />
            </template>
            {{ t('automated-forms.view.buttons.newRecord') }}
          </v-btn>

          <v-btn
            v-if="form?.datasetName === 'crm_accounts' && canCreate && !useReportListView"
            color="primary"
            variant="outlined"
            :disabled="loading || !form"
            @click="quickEntryOpen = true"
          >
            <template #prepend>
              <PlusIcon size="18" />
            </template>
            Hızlı kayıt
          </v-btn>

          <v-btn
            v-for="action in toolbarActions"
            :key="`${action.dataset}-${action.action}`"
            variant="outlined"
            :disabled="loading || actionRunning || !form || !actionAllowed(action)"
            @click="openDataAction(action)"
          >
            {{ action.label }}
          </v-btn>
          
          <v-btn
            icon
            variant="outlined"
            @click="refreshData"
            :disabled="loading"
            :loading="loading"
          >
            <RefreshIcon size="18" />
          </v-btn>
          
          <!-- Export Menu (hidden when no export permission) -->
          <v-menu v-if="canExport && form && dataset && !useReportListView">
            <template v-slot:activator="{ props }">
              <v-btn
                icon
                variant="outlined"
                v-bind="props"
                :disabled="loading || dataItems.length === 0"
              >
                <DownloadIcon size="18" />
              </v-btn>
            </template>
            <v-list>
              <v-list-item @click="exportToJSON">
                <template v-slot:prepend>
                  <v-icon>mdi-code-json</v-icon>
                </template>
                <v-list-item-title>{{ t('automated-forms.view.buttons.exportJSON') }}</v-list-item-title>
              </v-list-item>
              <v-list-item @click="exportToCSV">
                <template v-slot:prepend>
                  <v-icon>mdi-file-excel</v-icon>
                </template>
                <v-list-item-title>{{ t('automated-forms.view.buttons.exportCSV') }}</v-list-item-title>
              </v-list-item>
            </v-list>
          </v-menu>
        </div>
        
        <div class="d-flex ga-3 align-center flex-wrap">
          <v-btn-toggle
            v-if="form?.datasetName === 'crm_accounts' && !useReportListView"
            :model-value="accountKindFilter"
            mandatory
            density="compact"
            color="primary"
            variant="outlined"
            divided
            @update:model-value="setAccountKind"
          >
            <v-btn value="customer" size="small">Müşteriler</v-btn>
            <v-btn value="target" size="small">Hedefler</v-btn>
            <v-btn value="all" size="small">Tümü</v-btn>
          </v-btn-toggle>
          <!-- Search (if enabled) -->
          <v-text-field
            v-if="form && dataset && !useReportListView && form.listConfig?.enableSearch"
            v-model="searchQuery"
            prepend-inner-icon="mdi-magnify"
            :placeholder="t('automated-forms.view.search.placeholder')"
            variant="outlined"
            density="compact"
            clearable
            hide-details
            style="max-width: 300px; min-width: 200px;"
            class="flex-grow-0"
          ></v-text-field>
          <v-btn
            v-if="mineField && !teslimScopeLocked"
            size="small"
            :variant="mineOnly ? 'flat' : 'outlined'"
            :color="mineOnly ? 'primary' : undefined"
            @click="toggleMine"
          >
            {{ t('automated-forms.view.presentation.mine') }}
          </v-btn>
          <v-btn-toggle
            v-if="form && dataset && !useReportListView && (!cardsHidden || boardConfig)"
            v-model="listPresentation"
            mandatory
            density="compact"
            color="primary"
            variant="outlined"
            divided
          >
            <v-btn value="table" size="small">{{ t('automated-forms.view.presentation.table') }}</v-btn>
            <v-btn v-if="!cardsHidden" value="cards" size="small">{{ t('automated-forms.view.presentation.cards') }}</v-btn>
            <v-btn v-if="boardConfig" value="board" size="small">{{ t('automated-forms.view.presentation.board') }}</v-btn>
          </v-btn-toggle>
          <v-select
            v-if="form && dataset && !useReportListView && listPresentation === 'cards'"
            v-model="cardSortKey"
            :items="sortableListColumns"
            item-title="title"
            item-value="value"
            :label="t('automated-forms.view.presentation.sort')"
            density="compact"
            variant="outlined"
            hide-details
            style="min-width: 160px; max-width: 220px;"
          />
          <v-btn-toggle
            v-if="form && dataset && !useReportListView && listPresentation === 'cards' && cardSortKey"
            v-model="cardSortOrder"
            mandatory
            density="compact"
            color="primary"
            variant="outlined"
            divided
          >
            <v-btn value="asc" size="small">{{ t('automated-forms.view.presentation.ascending') }}</v-btn>
            <v-btn value="desc" size="small">{{ t('automated-forms.view.presentation.descending') }}</v-btn>
          </v-btn-toggle>
          
        </div>
      </div>
      
      <!-- Error Message -->
      <v-alert
        v-if="errorMessage"
        type="error"
        variant="tonal"
        density="compact"
        class="mb-4"
        closable
        @click:close="errorMessage = ''"
      >
        {{ errorMessage }}
      </v-alert>

      <v-alert
        v-if="actionMessage"
        type="success"
        variant="tonal"
        density="compact"
        class="mb-4"
        closable
        @click:close="actionMessage = ''"
      >
        {{ actionMessage }}
      </v-alert>
      
      <!-- Loading State -->
      <div v-if="loading && !form" class="text-center py-12">
        <v-progress-circular
          indeterminate
          color="primary"
          size="64"
        ></v-progress-circular>
        <p class="text-subtitle-1 mt-4 text-medium-emphasis">{{ t('automated-forms.view.loading') }}</p>
      </div>
      
      <!-- Form Info -->
      <div v-if="form && dataset && !chromeHideFormInfo" class="mb-4">
        <v-alert type="info" variant="tonal" density="compact" class="mb-4">
          <div class="d-flex align-center ga-2">
            <FileCodeIcon size="18" />
            <div class="flex-grow-1">
              <strong>{{ getFormName() }}</strong>
              <span v-if="getFormDescription()" class="text-caption ml-2">- {{ getFormDescription() }}</span>
            </div>
          </div>
        </v-alert>
      </div>
      
      <AfListFilters
        v-if="form && dataset && !useReportListView && filterableColumns.length > 0 && (listPresentation !== 'table' || form.listConfig?.search)"
        :columns="filterableColumns"
        :relation-options-by-key="relationFilterOptions"
        :initial-filters="activeListFilters"
        @update:filters="onListFiltersUpdate"
        @advanced-open="loadFilterLookupOptions"
      />

      
      <!-- Empty State -->
      <v-alert
        v-if="form && dataset && !useReportListView && listPresentation !== 'board' && !loading && dataItems.length === 0"
        type="info"
        variant="tonal"
        density="compact"
        class="mb-4"
      >
        <div class="d-flex align-center ga-2">
          <v-icon>mdi-information</v-icon>
          <div>
            <strong>{{ t('automated-forms.view.empty.title') }}</strong>
            <p class="text-caption mb-0 mt-1">
              {{ t('automated-forms.view.empty.description') }}
            </p>
          </div>
        </div>
      </v-alert>

      <!-- Report list surface -->
      <div v-if="form && dataset && useReportListView && embeddedReportId" class="af-report-list-surface">
        <ReportingRunnerView
          :key="embeddedReportId"
          :report-id="embeddedReportId"
          embedded
          :show-admin-tools="false"
          :share-base-path="REPORTING_EMBED_SHARE_PATH"
          :refresh-token="reportRefreshToken"
          af-row-actions
          :af-can-update="canUpdate"
          :af-can-delete="canDelete"
          @af-edit="editItem"
          @af-delete="deleteItem"
        />
      </div>
      <v-alert
        v-else-if="form && dataset && useReportListView && !embeddedReportId"
        type="warning"
        variant="tonal"
        density="compact"
        class="mb-4"
      >
        {{ t('automated-forms.form.listConfig.listView.reportPlaceholder') }}
      </v-alert>
      
      <v-progress-linear
        v-if="form && dataset && !useReportListView && listPresentation === 'cards' && loading"
        indeterminate
        color="primary"
        class="mb-4"
      />
      <v-progress-linear
        v-if="form && dataset && !useReportListView && listPresentation === 'board' && loading"
        indeterminate
        color="primary"
        class="mb-4"
      />
      <AfListBoard
        v-if="form && dataset && !useReportListView && listPresentation === 'board' && boardConfig"
        :items="dataItems"
        :columns="boardColumns"
        :group-field="boardConfig.groupField"
        :title-field="boardConfig.titleField"
        :amount-field="boardConfig.amountField"
        :subtitle-field="boardConfig.subtitleField"
        :column-colors="boardColumnColors"
        :other-label="t('automated-forms.view.presentation.other')"
        :editable="canUpdate"
        @edit="editItem"
        @move="onBoardMove"
      />

      <AfListCards
        v-if="form && dataset && !useReportListView && listPresentation === 'cards' && dataItems.length > 0"
        :items="cardModels"
        :can-update="canUpdate"
        :can-delete="canDelete"
        :edit-label="t('automated-forms.view.buttons.edit')"
        :delete-label="t('automated-forms.view.buttons.delete')"
        @edit="editItem"
        @delete="deleteItem"
        @open-child="openCardChild"
      />

      <!-- Data Table (yatay scroll: .af-automated-form-list-scroll) -->
      <div v-if="form && dataset && !useReportListView && listPresentation === 'table'" class="af-automated-form-list-scroll">
        <v-data-table
          v-model="selectedItems"
          v-model:expanded="expandedRowIds"
          v-model:options="tableOptions"
          :show-expand="Boolean(form?.listConfig?.expand?.dataset)"
          :expand-on-click="false"
          :show-select="form?.listConfig?.selection === 'single'"
          select-strategy="single"
          return-object
          :headers="tableHeaders"
          :items="dataItems"
          :loading="loading"
          :server-items-length="serverItemsLength"
          :items-per-page="tableOptions.itemsPerPage"
          :items-per-page-options="[10, 20, 50, 100]"
          item-value="__dataId"
          class="border rounded-md af-automated-form-list-table"
          hide-default-footer
          @update:options="handleTableOptionsUpdate"
        >
        <template
          v-for="header in tableHeaders.filter((item) => item.filterable && item.key !== 'actions')"
          :key="`header-${header.key}`"
          #[`header.${header.key}`]="{ column }"
        >
          <div class="d-inline-flex align-center ga-1">
            <button
              v-if="column.sortable !== false"
              type="button"
              class="af-header-sort"
              @click.stop="toggleColumnSort(header.key)"
            >
              <span>{{ column.title }}</span>
              <v-icon v-if="columnSortOrder(header.key) === 'asc'" size="16" icon="mdi-arrow-up" />
              <v-icon v-else-if="columnSortOrder(header.key) === 'desc'" size="16" icon="mdi-arrow-down" />
              <v-icon v-else size="16" icon="mdi-arrow-up" class="af-header-sort-idle" />
            </button>
            <span v-else>{{ column.title }}</span>
            <v-menu :close-on-content-click="false" location="bottom start">
              <template #activator="{ props: menuProps }">
                <v-btn
                  v-bind="menuProps"
                  icon
                  size="x-small"
                  variant="text"
                  :color="headerFilterValue(header.key) ? 'primary' : undefined"
                  @click.stop="seedHeaderFilter(header.key)"
                >
                  <v-icon size="16">mdi-filter-variant</v-icon>
                </v-btn>
              </template>
              <v-card min-width="240" class="pa-3" @click.stop>
                <v-autocomplete
                  v-if="header.filterKind === 'relation'"
                  :model-value="headerFilterDraft[header.key] || null"
                  :items="relationFilterOptions[header.key] || []"
                  item-title="title"
                  item-value="value"
                  :label="column.title"
                  density="compact"
                  variant="outlined"
                  hide-details
                  clearable
                  auto-select-first
                  @update:model-value="setHeaderFilter(header.key, 'relation', String($event || ''))"
                />
                <v-select
                  v-else-if="header.filterKind === 'select'"
                  :model-value="headerFilterDraft[header.key] || null"
                  :items="header.selectItems || filterColumnOf(header.key)?.selectItems || []"
                  item-title="title"
                  item-value="value"
                  :label="column.title"
                  density="compact"
                  variant="outlined"
                  hide-details
                  clearable
                  @update:model-value="setHeaderFilter(header.key, 'select', String($event || ''))"
                />
                <MngDirectoryPickerField
                  v-else-if="header.filterKind === 'person'"
                  :model-value="headerFilterDraft[header.key] || null"
                  entity="user"
                  :label="column.title"
                  density="compact"
                  variant="outlined"
                  hide-details
                  @update:model-value="setHeaderFilter(header.key, 'person', String($event || ''))"
                />
                <div v-else class="d-flex flex-column ga-2">
                  <v-text-field
                    v-model="headerFilterDraft[header.key]"
                    :label="column.title"
                    density="compact"
                    variant="outlined"
                    hide-details
                    clearable
                    @keydown.enter="setHeaderFilter(header.key, header.filterKind, headerFilterDraft[header.key] || '')"
                    @click:clear="setHeaderFilter(header.key, header.filterKind, '')"
                  />
                  <v-btn
                    size="small"
                    color="primary"
                    variant="flat"
                    @click="setHeaderFilter(header.key, header.filterKind, headerFilterDraft[header.key] || '')"
                  >
                    {{ t('operationCore.board.filters.apply') }}
                  </v-btn>
                </div>
              </v-card>
            </v-menu>
          </div>
        </template>
        <!-- Dynamic Field Columns -->
        <template 
          v-for="header in tableHeaders.filter(h => h.key !== 'actions' && h.key !== 'data-table-expand')" 
          :key="header.key"
          #[`item.${header.key}`]="{ value, item }"
        >
          <template v-if="header.key === '__tutanak' || header.key === '__imza'">
            <AfSlipTutanakChip
              v-if="slipDocOf(item, header.key)"
              :name="slipDocOf(item, header.key)?.name || ''"
              :resource-id="slipDocOf(item, header.key)?.resourceId || ''"
            />
          </template>
          <template v-else-if="header.key === 'mailStatus'">
            <span v-if="!rowRecord(item).mailActivityId" class="text-medium-emphasis">—</span>
            <v-chip v-else size="small" variant="tonal" :color="rowRecord(item).mailStatus === 'done' ? 'success' : 'warning'">
              {{ mailStatusChoices.find((choice) => choice.value === rowRecord(item).mailStatus)?.title || '—' }}
            </v-chip>
          </template>
          <!-- Array Relation/Person/PersonGroup Fields with Different Display Styles -->
          <template v-else-if="(isArrayRelationField(header.key) || isArrayPersonField(header.key) || isArrayPersonGroupField(header.key)) && Array.isArray(value)">
            <!-- Empty Array -->
            <span 
              v-if="value.length === 0"
              class="text-body-2 text-medium-emphasis"
            >
              -
            </span>
            
            <!-- Chip Style (default) -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'chip'"
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="small"
                variant="tonal"
                :color="arrayChipColor(header.key, arrayItem)"
                class="ma-0"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
            
            <!-- Badge Style -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'badge'"
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="x-small"
                variant="flat"
                color="primary"
                class="ma-0"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
            
            <!-- Pill Style -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'pill'"
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="small"
                variant="flat"
                color="primary"
                class="ma-0"
                rounded="pill"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
            
            <!-- Outlined Style -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'outlined'"
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="small"
                variant="outlined"
                color="primary"
                class="ma-0"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
            
            <!-- Tag Style -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'tag'"
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="small"
                variant="flat"
                color="secondary"
                class="ma-0"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
            
            <!-- Text Separator Style -->
            <span 
              v-else-if="getArrayDisplayStyle(header.key) === 'text-separator'"
              class="text-body-2"
            >
              {{ value.map(item => getArrayItemDisplayValue(item, header.key)).join(getArraySeparator(header.key)) }}
            </span>
            
            <!-- Comma Separated Style -->
            <span 
              v-else-if="getArrayDisplayStyle(header.key) === 'comma-separated'"
              class="text-body-2"
            >
              {{ value.map(item => getArrayItemDisplayValue(item, header.key)).join(', ') }}
            </span>
            
            <!-- List Style (vertical) -->
            <div 
              v-else-if="getArrayDisplayStyle(header.key) === 'list'"
              class="d-flex flex-column ga-1"
            >
              <div
                v-for="(arrayItem, index) in value"
                :key="index"
                class="text-body-2"
              >
                • {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </div>
            </div>
            
            <!-- Fallback: Default chip style if style not recognized -->
            <div 
              v-else
              class="d-flex flex-wrap ga-1"
            >
              <v-chip
                v-for="(arrayItem, index) in value"
                :key="index"
                size="small"
                variant="tonal"
                color="primary"
                class="ma-0"
              >
                {{ getArrayItemDisplayValue(arrayItem, header.key) }}
              </v-chip>
            </div>
          </template>
          <!-- File Fields (value: legacy path string or new { path, file_name, file_ext, file_size, ... }) -->
          <div 
            v-else-if="getFieldType(header.key) === 'file'"
            class="d-flex align-center ga-2"
          >
            <!-- Single File -->
            <template v-if="!Array.isArray(value) && value">
              <v-icon icon="mdi-file" size="18" color="primary"></v-icon>
              <span
                v-if="getPathFromFileValue(value)"
                role="button"
                class="text-primary text-decoration-underline text-body-2 cursor-pointer"
                @click.stop="openFilePreview(value)"
              >
                {{ getFileName(value) }}
              </span>
              <span v-else class="text-body-2">{{ getFileName(value) }}</span>
            </template>
            <!-- Array of Files -->
            <template v-else-if="Array.isArray(value) && value.length > 0">
              <div class="d-flex flex-wrap ga-1">
                <v-chip
                  v-for="(fileItem, idx) in value"
                  :key="idx"
                  size="small"
                  variant="tonal"
                  color="primary"
                  class="ma-0 cursor-pointer"
                  @click.stop="openFilePreview(fileItem)"
                >
                  <v-icon icon="mdi-file" size="14" class="mr-1"></v-icon>
                  <span v-if="getPathFromFileValue(fileItem)" class="text-primary">{{ getFileName(fileItem) }}</span>
                  <span v-else>{{ getFileName(fileItem) }}</span>
                </v-chip>
              </div>
            </template>
            <!-- No File -->
            <span v-else class="text-body-2 text-medium-emphasis">-</span>
          </div>
          
          <v-chip
            v-else-if="statusChip(header.key, value)"
            size="small"
            :color="statusChip(header.key, value).color"
            :variant="statusChip(header.key, value).variant"
          >
            {{ statusChip(header.key, value).label }}
          </v-chip>
          <v-chip
            v-else-if="relationChipColor(header.key, value)"
            size="small"
            variant="tonal"
            :color="relationChipColor(header.key, value)"
          >
            {{ formatCellValue(value, header.key) }}
          </v-chip>
          <v-chip
            v-else-if="rowColorFrom(header.key, item)"
            size="small"
            variant="tonal"
            :color="rowColorFrom(header.key, item)"
          >
            {{ formatCellValue(value, header.key) }}
          </v-chip>
          <v-icon
            v-else-if="boolIcon(header.key, value)"
            :icon="boolIcon(header.key, value).icon"
            :color="boolIcon(header.key, value).color"
            size="20"
            :title="boolIcon(header.key, value).label"
          />
          <span v-else-if="form?.listConfig?.approvalInbox && header.key === 'bekleyenAdet'" class="text-body-2">
            {{ Number(value || 0) }} kalem
          </span>
          <button
            v-else-if="isOpenColumn(header.key)"
            type="button"
            class="text-primary text-body-2 d-inline-flex align-center ga-2"
            style="background: none; border: 0; padding: 0; cursor: pointer;"
            @click.stop="openListedRow(item)"
          >
            <v-avatar v-if="showsRowMark(header.key) && rowImageUrl(rowRecord(item))" size="28" color="white">
              <v-img :src="rowImageUrl(rowRecord(item))" class="af-list-row-logo" />
            </v-avatar>
            <v-avatar v-else-if="showsRowMark(header.key)" size="28" color="primary" variant="tonal">
              <span class="af-list-row-initials">{{ rowInitials(rowRecord(item)) }}</span>
            </v-avatar>
            <span class="text-decoration-underline">{{ formatCellValue(value, header.key) }}</span>
          </button>
          <!-- Regular Fields -->
          <span 
            v-else 
            class="text-body-2 d-inline-flex align-center ga-2"
            :style="getCellStyle(value, header.key, item)"
          >
            <v-avatar v-if="showsRowMark(header.key) && rowImageUrl(rowRecord(item))" size="28" color="white">
              <v-img :src="rowImageUrl(rowRecord(item))" class="af-list-row-logo" />
            </v-avatar>
            <v-avatar v-else-if="showsRowMark(header.key)" size="28" color="primary" variant="tonal">
              <span class="af-list-row-initials">{{ rowInitials(rowRecord(item)) }}</span>
            </v-avatar>
            {{ formatCellValue(value, header.key) }}
          </span>
        </template>
        
        <template v-if="form?.listConfig?.expand" #expanded-row="{ columns, item }">
          <tr>
            <td :colspan="columns.length" class="pa-0">
              <AfListExpandPanel
                :parent-id="rowDataId(rowRecord(item))"
                :config="form.listConfig.expand"
                @preview="openFilePreview"
              />
            </td>
          </tr>
        </template>

        <!-- Actions Column (only rendered when canUpdate || canDelete via tableHeaders) -->
        <template v-slot:item.actions="{ item }">
          <div class="d-flex ga-2 justify-end">
            <v-menu v-if="form?.formConfig?.tutanak" location="bottom end">
              <template #activator="{ props: menuProps }">
                <v-btn v-bind="menuProps" icon size="small" variant="text" title="İşlemler">
                  <v-icon icon="mdi-dots-vertical" />
                </v-btn>
              </template>
              <v-list class="af-slip-menu" density="compact" min-width="248" nav>
                <template v-if="slipHasDeliverAction(item)">
                  <v-list-subheader>Teslim</v-list-subheader>
                  <template v-for="action in dataActions" :key="`${action.dataset}-${action.action}`">
                    <v-list-item
                      v-if="rowMatches(rowRecord(item), action.when)"
                      :title="action.label"
                      prepend-icon="mdi-package-variant-closed-check"
                      @click="selectedItems = [rowRecord(item)]; openDataAction(action)"
                    />
                  </template>
                </template>
                <v-divider v-if="slipHasDeliverAction(item)" class="my-1" />
                <v-list-subheader>Tutanak</v-list-subheader>
                <v-list-item
                  title="Zimmet tutanağı"
                  prepend-icon="mdi-file-document-outline"
                  @click="tutanakSlipId = rowDataId(rowRecord(item)); tutanakOpen = true"
                />
                <template v-if="slipHasSignatureActions(item)">
                  <v-divider class="my-1" />
                  <v-list-subheader>İmza</v-list-subheader>
                  <v-list-item
                    v-if="canSignRole(item, 'teslim_eden')"
                    title="Teslim eden imzası"
                    prepend-icon="mdi-pen"
                    @click="openImza(item, 'teslim_eden')"
                  />
                  <v-list-item
                    v-if="canSignRole(item, 'teslim_alan')"
                    title="Teslim alan imzası"
                    prepend-icon="mdi-draw"
                    @click="openImza(item, 'teslim_alan')"
                  />
                  <v-list-item
                    v-if="slipImza[rowDataId(rowRecord(item))]"
                    title="İmzayı doğrula"
                    prepend-icon="mdi-shield-check-outline"
                    @click="verifySignature(item)"
                  />
                </template>
                <template v-if="slipHasRecordActions(item)">
                  <v-divider class="my-1" />
                  <v-list-subheader>Kayıt</v-list-subheader>
                  <v-list-item
                    v-if="canUpdate && rowMatches(rowRecord(item), form?.listConfig?.editWhen)"
                    title="Düzenle"
                    prepend-icon="mdi-pencil-outline"
                    @click="editItem(item)"
                  />
                  <v-list-item
                    v-if="canCloseRow(item)"
                    title="Kapat"
                    prepend-icon="mdi-archive-outline"
                    @click="closeItem(item)"
                  />
                  <v-list-item
                    v-if="canShowDelete(item)"
                    title="Sil"
                    prepend-icon="mdi-trash-can-outline"
                    base-color="error"
                    @click="deleteItem(item)"
                  />
                </template>
              </v-list>
            </v-menu>
            <v-btn
              v-for="action in dataActions"
              v-show="!form?.formConfig?.tutanak && form?.listConfig?.selection === 'none' && rowMatches(rowRecord(item), action.when)"
              :key="`${action.dataset}-${action.action}`"
              size="small"
              variant="tonal"
              color="primary"
              class="text-none"
              @click="selectedItems = [rowRecord(item)]; openDataAction(action)"
            >
              {{ action.label }}
            </v-btn>
            <v-btn
              v-if="!form?.formConfig?.tutanak && canUpdate && rowMatches(rowRecord(item), form?.listConfig?.editWhen)"
              icon
              size="small"
              variant="text"
              @click="editItem(item)"
              :title="t('automated-forms.view.buttons.edit')"
            >
              <EditIcon size="18" />
            </v-btn>
            <v-btn
              v-if="canCloseRow(item)"
              size="small"
              variant="tonal"
              color="secondary"
              class="text-none"
              @click="closeItem(item)"
            >
              Kapat
            </v-btn>
            <v-btn
              v-if="!form?.formConfig?.tutanak && canShowDelete(item)"
              icon
              size="small"
              variant="text"
              color="error"
              @click="deleteItem(item)"
              :title="t('automated-forms.view.buttons.delete')"
            >
              <TrashIcon size="18" />
            </v-btn>
          </div>
        </template>
        </v-data-table>
      </div>
      
      <!-- Pagination -->
      <div v-if="form && dataset && !useReportListView && listPresentation !== 'board' && totalCount > 0" class="d-flex align-center justify-space-between mt-4 flex-wrap ga-3">
        <div class="d-flex align-center ga-3">
          <div class="text-caption text-medium-emphasis">
            {{ t('automated-forms.view.table.pagination.total') }} {{ totalCount }} {{ t('automated-forms.view.table.pagination.records') }}
            <span v-if="totalPages > 1" class="ml-2">
              ({{ t('automated-forms.view.table.pagination.page') }} {{ currentPage }} / {{ totalPages }})
            </span>
          </div>
        </div>
        <div class="d-flex align-center ga-3">
          <span class="text-caption text-medium-emphasis">{{ t('automated-forms.view.table.pagination.itemsPerPage') }}</span>
          <v-select
            v-model="itemsPerPage"
            :items="[10, 20, 50, 100]"
            density="compact"
            variant="outlined"
            hide-details
            style="max-width: 80px;"
          ></v-select>
          <v-pagination
            v-model="currentPage"
            :length="totalPages"
            :total-visible="7"
            density="compact"
          ></v-pagination>
        </div>
      </div>
    </v-card-item>
  </v-card>
  
  <!-- Create/Edit Form Dialog -->
  <v-dialog 
    v-model="showFormDialog" 
    max-width="1200px" 
    persistent 
    scrollable
  >
    <v-card class="overflow-hidden d-flex flex-column" elevation="8" style="max-height: 90vh;">
      <v-card-title class="pa-5 bg-primary text-white d-flex align-center">
        <FileCodeIcon class="mr-3" size="22" />
        <span class="text-h6 font-weight-medium">{{ formDialogMode === 'edit' ? t('automated-forms.view.formDialog.title.edit') : t('automated-forms.view.formDialog.title.create') }}</span>
        <v-chip
          v-for="item in dialogSummary"
          :key="item.name"
          size="small"
          variant="flat"
          color="white"
          class="text-primary font-weight-medium"
        >
          {{ item.text }}
        </v-chip>
      </v-card-title>
      
      <v-divider></v-divider>
      
      <v-card-text class="pa-6 bg-grey-lighten-5 flex-grow-1" style="overflow-y: auto;">
        <!-- Form Success -->
        <v-alert
          v-if="formDialogSuccess"
          type="success"
          variant="tonal"
          density="compact"
          class="mb-4"
          :icon="false"
        >
          <div class="d-flex align-center">
            <v-icon color="success" size="24" class="mr-3">mdi-check-circle</v-icon>
            <div>
              <div class="font-weight-medium">{{ formDialogSuccess }}</div>
            </div>
          </div>
        </v-alert>
        
        <!-- Form Error -->
        <v-alert
          v-if="formDialogError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-4"
          closable
          @click:close="formDialogError = ''"
        >
          <div style="white-space: pre-wrap;">{{ formDialogError }}</div>
        </v-alert>
        
        
        <v-form ref="formDialogRef" v-if="form && dataset">
          <template v-if="formTabs.length">
            <v-tabs v-model="activeFormTab" color="primary" class="mb-4">
              <v-tab v-for="tab in formTabs" :key="tab.title" :value="tab.title">{{ getConfigText(form?.formCode, tab.title) }}</v-tab>
            </v-tabs>
            <div v-for="tab in formTabs" :key="`panel-${tab.title}`" v-show="activeFormTab === tab.title">
              <template v-if="tab.lines">
                <template v-if="formDialogMode === 'edit' && currentEditingItemId">
                  <template v-for="list in listsForTab(tab)" :key="list.key || list.dataset">
                    <AfEmbeddedDatasetList
                      v-if="list.listForm?.formCode"
                      :form-code="list.listForm.formCode"
                      :link-field="list.linkField"
                      :parent-id="currentEditingItemId"
                      :presentation="list.listForm.presentation || 'table'"
                    />
                    <AfRecordLines
                      v-else
                      :parent-id="currentEditingItemId"
                      :header="formDialogData"
                      :config="list"
                      hide-title
                      :user-id="currentPersonId()"
                      :form-code="form.formCode"
                      :locked="formDialogReadOnly"
                      @changed="onLinesChanged"
                      @editing="childLinesEditing = $event"
                      @preview="openFilePreview"
                      @shared-reason="lineRejectSummary = $event"
                    />
                  </template>
                </template>
                <p v-else class="text-body-2 text-medium-emphasis">
                  {{ pendingListText('sekmede') }}
                </p>
              </template>
              <template v-else-if="tab.library && form.formConfig?.library">
                <CrmRecordLibrary
                  v-if="formDialogMode === 'edit' && currentEditingItemId"
                  :record-id="currentEditingItemId"
                  :header="formDialogData"
                  :library="form.formConfig.library"
                  @hub="onLibraryHub"
                />
                <p v-else class="text-body-2 text-medium-emphasis">
                  {{ t('automated-forms.view.library.pending') }}
                </p>
              </template>
              <template v-else>
                <v-alert
                  v-if="lineRejectSummary && tab.title === linesConfig?.rejectReason?.summaryTab"
                  type="error"
                  variant="tonal"
                  density="compact"
                  class="mb-4"
                  :icon="false"
                >
                  <div class="font-weight-medium">Red nedeni</div>
                  <div style="white-space: pre-wrap">{{ lineRejectSummary }}</div>
                </v-alert>
                <div
                  v-for="(group, groupIndex) in groupsForTab(tab)"
                  :key="`tab-${tab.title}-${groupIndex}`"
                  class="mb-6"
                >
                  <h3 v-if="group.groupName" class="text-subtitle-1 font-weight-medium mb-3">{{ getConfigText(form?.formCode, group.groupName) }}</h3>
                  <v-row>
                    <v-col
                      v-for="field in group.fields"
                      :key="field.name"
                      cols="12"
                      :md="getFieldColumnSpan(field.name)"
                      :lg="getFieldColumnSpan(field.name)"
                      class="mb-3"
                    >
                      <DynamicFormField
                        :field="field"
                        v-model="formDialogData[field.name]"
                        :readonly="isFormFieldReadonly(field.name)"
                        :disabled="formDialogLoading"
                        :error-messages="fieldErrors[field.name] || []"
                        :relation-config="getRelationConfig(field.name)"
                        :exclude-relation-id="formDialogMode === 'edit' ? currentEditingItemId : null"
                        :form="form"
                        :dataset-name="form?.datasetName"
                      />
                    </v-col>
                  </v-row>
                </div>
              </template>
            </div>
          </template>
          <!-- Grouped Fields -->
          <template v-else-if="groupedFormFields.length > 0">
            <div
              v-for="(group, groupIndex) in groupedFormFields"
              :key="`group-${groupIndex}`"
              class="mb-8"
            >
              <!-- Group Header (if group has a name) -->
              <div v-if="group.groupName" class="mb-5">
                <v-card
                  variant="tonal"
                  color="primary"
                  class="mb-4"
                  elevation="0"
                >
                  <v-card-text class="pa-3">
                    <div class="d-flex align-center ga-3">
                      <v-icon color="primary" size="24">mdi-folder-outline</v-icon>
                      <h3 class="text-h6 text-primary font-weight-medium mb-0">{{ getConfigText(form?.formCode, group.groupName) }}</h3>
                    </div>
                  </v-card-text>
                </v-card>
              </div>
              
              <!-- Group Fields -->
              <v-row>
                <v-col
                  v-for="field in group.fields"
                  :key="field.name"
                  cols="12"
                  :md="getFieldColumnSpan(field.name)"
                  :lg="getFieldColumnSpan(field.name)"
                  class="mb-3"
                >
                  <DynamicFormField
                    :field="field"
                    v-model="formDialogData[field.name]"
                    :readonly="isFormFieldReadonly(field.name)"
                    :disabled="formDialogLoading"
                    :error-messages="fieldErrors[field.name] || []"
                    :relation-config="getRelationConfig(field.name)"
                    :exclude-relation-id="formDialogMode === 'edit' ? currentEditingItemId : null"
                    :form="form"
                    :dataset-name="form?.datasetName"
                  />
                </v-col>
              </v-row>
            </div>
          </template>
          
          <!-- Fallback: Ungrouped Fields (if no grouping) -->
          <v-row v-else>
            <v-col
              v-for="field in visibleFormFields"
              :key="field.name"
              cols="12"
              :md="getFieldColumnSpan(field.name)"
              :lg="getFieldColumnSpan(field.name)"
              class="mb-3"
            >
              <DynamicFormField
                :field="field"
                v-model="formDialogData[field.name]"
                :readonly="isFormFieldReadonly(field.name)"
                :disabled="formDialogLoading"
                :error-messages="fieldErrors[field.name] || []"
                :relation-config="getRelationConfig(field.name)"
                :exclude-relation-id="formDialogMode === 'edit' ? currentEditingItemId : null"
                :form="form"
                :dataset-name="form?.datasetName"
              />
            </v-col>
          </v-row>
        </v-form>
        <template v-if="relatedListConfigs.length && !formHasLinesTab && formDialogMode === 'edit' && currentEditingItemId">
          <AfRecordLines
            v-for="list in relatedListConfigs"
            :key="list.key || list.dataset"
            :parent-id="currentEditingItemId"
            :header="formDialogData"
            :config="list"
            :user-id="currentPersonId()"
            :form-code="form.formCode"
            :locked="formDialogReadOnly"
            @changed="onLinesChanged"
            @editing="childLinesEditing = $event"
            @preview="openFilePreview"
            @shared-reason="lineRejectSummary = $event"
          />
        </template>
        <p v-else-if="relatedListConfigs.length && !formHasLinesTab && formDialogMode === 'create'" class="text-body-2 text-medium-emphasis mt-2">
          {{ pendingListText('pencerede') }}
        </p>
        <v-card
          v-if="formDialogMode === 'edit' && catalogDocumentRootId && currentEditingItemId"
          variant="outlined"
          class="mt-4"
          rounded="lg"
        >
          <v-card-title class="text-subtitle-1">{{ catalogDocumentTitle }}</v-card-title>
          <v-card-text>
            <LinkedDatasetDocuments
              :dataset-name="form?.datasetName"
              :data-id="currentEditingItemId"
              :can-edit="canUpdate"
              :hint="catalogDocumentHint"
              :relation-types="catalogDocumentRelations"
              :root-folder-id="catalogDocumentRootId"
              :allow-upload="catalogDocumentAllowUpload"
              :allow-create-folder="catalogDocumentAllowCreate"
              :prepare-root="recordFolderConfig() ? prepareRecordFolder : null"
            />
          </v-card-text>
        </v-card>
      </v-card-text>
      
      <v-divider></v-divider>
      
      <v-card-actions class="pa-5 bg-grey-lighten-5 flex-shrink-0" style="position: sticky; bottom: 0; z-index: 10; border-top: 1px solid rgba(var(--v-border-color), 0.12); box-shadow: 0 -2px 8px rgba(0,0,0,0.1);">
        <div class="text-caption text-medium-emphasis d-flex align-center">
          <v-icon size="16" class="mr-1">mdi-information-outline</v-icon>
          <span>{{ t('automated-forms.view.formDialog.keyboardShortcuts') }}</span>
        </div>
        <v-spacer />
        <v-btn
          color="default"
          variant="outlined"
          size="large"
          @click="closeFormDialog"
          :disabled="formDialogLoading"
          class="mr-3"
          rounded="lg"
        >
          <XIcon class="mr-2" size="18" />
          {{ t('automated-forms.view.buttons.cancel') }}
          <v-chip size="x-small" variant="flat" color="default" class="ml-2">Esc</v-chip>
        </v-btn>
        <v-btn
          v-if="canUnlockDialog"
          color="primary"
          variant="outlined"
          size="large"
          class="mr-3"
          rounded="lg"
          @click="formDialogReadOnly = false"
        >
          <EditIcon class="mr-2" size="18" />
          {{ t('automated-forms.view.buttons.edit') }}
        </v-btn>
        <v-btn
          v-if="!formDialogReadOnly"
          color="primary"
          variant="flat"
          size="large"
          @click="saveForm"
          :loading="formDialogLoading"
          rounded="lg"
          elevation="2"
        >
          <CheckIcon class="mr-2" size="18" />
          {{ formDialogMode === 'edit' ? t('automated-forms.view.buttons.update') : t('automated-forms.view.buttons.save') }}
          <v-chip size="x-small" variant="flat" color="primary" class="ml-2">Enter</v-chip>
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="actionDialogOpen" :max-width="actionDialog?.handler === 'teslimEt' ? 760 : 640">
    <v-card v-if="actionDialog">
      <v-card-title class="text-h6 pa-4">{{ actionDialog.label }}</v-card-title>
      <v-card-text>
        <div v-if="actionDialogLoading" class="d-flex align-center py-4">
          <v-progress-circular indeterminate size="24" width="2" class="mr-3" />
          {{ t('automated-forms.view.buttons.dataActionLoading') }}
        </div>
        <template v-else>
          <p class="text-body-1 mb-3">
            {{ actionDialogDescription || t('automated-forms.view.buttons.dataActionNoDescription') }}
          </p>
          <div v-if="actionDialog.handler === 'teslimEt'" class="mb-4">
            <div class="text-subtitle-2 mb-2">Teslim notu</div>
            <OcRichTextEditor v-model="actionDialogNote" :disabled="actionRunning || Boolean(actionDialogResult)" :min-height="140" />
          </div>
          <template v-if="!actionDialog.handler">
          <p v-if="actionDialogMode === 'atla'" class="text-body-2 text-medium-emphasis mb-2">
            {{ t('automated-forms.view.buttons.dataActionWriteModeSkip') }}
          </p>
          <p v-else-if="actionDialogMode === 'yenile'" class="text-body-2 text-medium-emphasis mb-2">
            {{ t('automated-forms.view.buttons.dataActionWriteModeRefresh') }}
          </p>
          <p v-if="actionDialogAfterWrite" class="text-body-2 text-medium-emphasis mb-2">
            {{ t('automated-forms.view.buttons.dataActionAfterWrite') }}
          </p>
          <p class="text-body-2 mb-4">
            <span class="font-weight-medium">{{ t('automated-forms.view.buttons.dataActionParameters') }}:</span>
            {{ actionDialogParameters || t('automated-forms.view.buttons.dataActionNoParameters') }}
          </p>

          <div class="text-subtitle-2 mb-2">{{ t('automated-forms.view.buttons.dataActionScheduleTitle') }}</div>
          <v-alert v-if="actionDialogScheduleError" type="warning" variant="tonal" density="compact" class="mb-3">
            {{ actionDialogScheduleError }}
          </v-alert>
          <template v-else-if="actionDialogSchedule">
            <p class="text-body-2 mb-1">
              {{ actionDialogSchedule.name }} · {{ actionDialogSchedule.scheduleText }} ·
              {{ actionDialogSchedule.active
                ? t('automated-forms.view.buttons.dataActionScheduleActive')
                : t('automated-forms.view.buttons.dataActionSchedulePassive') }}
            </p>
            <p class="text-body-2 mb-1">
              <span class="font-weight-medium">{{ t('automated-forms.view.buttons.dataActionLastRun') }}:</span>
              {{ actionDialogSchedule.lastAt || t('automated-forms.view.buttons.dataActionNeverRun') }}
            </p>
            <p v-if="actionDialogSchedule.status" class="text-body-2 mb-1">
              <span class="font-weight-medium">{{ t('automated-forms.view.buttons.dataActionStatus') }}:</span>
              {{ actionStatusLabel(actionDialogSchedule.status) }}
            </p>
            <p v-if="actionDialogSchedule.result" class="text-body-2 mb-3">
              <span class="font-weight-medium">{{ t('automated-forms.view.buttons.dataActionResultLabel') }}:</span>
              {{ actionDialogSchedule.result }}
            </p>
          </template>
          <p v-else class="text-body-2 text-medium-emphasis mb-3">
            {{ t('automated-forms.view.buttons.dataActionNotScheduled') }}
          </p>
          </template>

          <v-alert v-if="actionDialogResult" type="success" variant="tonal" density="compact" class="mb-3">
            {{ actionDialogResult }}
            <div v-if="actionDialogRanAt">{{ t('automated-forms.view.buttons.dataActionThisRun', { time: actionDialogRanAt }) }}</div>
          </v-alert>
          <v-alert v-if="actionDialogError" type="error" variant="tonal" density="compact">
            {{ actionDialogError }}
          </v-alert>
        </template>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="text" @click="actionDialogOpen = false">{{ t('automated-forms.view.buttons.close') }}</v-btn>
        <v-btn
          color="primary"
          variant="flat"
          :loading="actionRunning"
          :disabled="actionDialogLoading || actionRunning"
          @click="actionDialog && runDataAction(actionDialog)"
        >
          {{ t('automated-forms.view.buttons.dataActionRun') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="showCloseDialog" max-width="500px">
    <v-card>
      <v-card-title class="pa-4 bg-secondary text-white">
        Kapat
      </v-card-title>
      <v-card-text class="pa-6">
        <v-alert
          v-if="closeDialogError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-4"
          closable
          @click:close="closeDialogError = ''"
        >
          {{ closeDialogError }}
        </v-alert>
        <p v-if="!closeDialogError" class="text-subtitle-1">
          Bu satır kapatılır. Kod değişmez; eski kayıtlar aynı kodu okumaya devam eder.
        </p>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn
          color="default"
          variant="outlined"
          @click="dismissCloseDialog"
          :disabled="closeDialogLoading"
        >
          İptal
        </v-btn>
        <v-btn
          v-if="!closeDialogError"
          color="secondary"
          variant="flat"
          @click="confirmClose"
          :loading="closeDialogLoading"
        >
          Kapat
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
  
  <!-- Delete Confirmation Dialog -->
  <v-dialog v-model="showDeleteDialog" max-width="500px">
    <v-card>
      <v-card-title class="pa-4 bg-error text-white">
        <TrashIcon class="mr-2" size="20" />
        {{ t('automated-forms.view.deleteDialog.title') }}
      </v-card-title>
      <v-card-text class="pa-6">
        <!-- Error Message -->
        <v-alert
          v-if="deleteDialogError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-4"
          closable
          @click:close="deleteDialogError = ''"
        >
          {{ deleteDialogError }}
        </v-alert>
        
        <p v-if="!deleteDialogError" class="text-subtitle-1">
          {{ t('automated-forms.view.deleteDialog.message') }}
        </p>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn
          color="default"
          variant="outlined"
          @click="closeDeleteDialog"
          :disabled="deleteDialogLoading"
        >
          {{ deleteDialogError ? t('automated-forms.view.buttons.close') : t('automated-forms.view.buttons.cancel') }}
        </v-btn>
        <v-btn
          v-if="!deleteDialogError"
          color="error"
          variant="flat"
          @click="confirmDelete"
          :loading="deleteDialogLoading"
        >
          {{ t('automated-forms.view.deleteDialog.buttons.confirm') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <EnvanterTutanakDialog
    v-model="tutanakOpen"
    :slip-id="tutanakSlipId"
    :config="form?.formConfig?.tutanak || null"
    @changed="loadSlipTutanakColumn"
  />
  <EnvanterImzaDialog
    v-model="imzaOpen"
    :slip-id="imzaSlipId"
    :role="imzaRole"
    :config="form?.formConfig?.tutanak || null"
    @changed="loadSlipTutanakColumn"
  />
  <v-dialog v-model="verifyOpen" max-width="520">
    <v-card>
      <v-card-title class="pa-4">İmza doğrulaması</v-card-title>
      <v-card-text class="pa-4 pt-0">
        <div v-if="verifyLoading" class="d-flex align-center ga-3 py-2">
          <v-progress-circular indeterminate size="22" width="2" />
          <span>Tutanak yeniden kontrol ediliyor.</span>
        </div>
        <v-alert
          v-else
          :type="verifyStatus === 'valid' ? 'success' : verifyStatus === 'changed' ? 'warning' : 'info'"
          variant="tonal"
        >
          {{ verifyMessage }}
        </v-alert>
        <p v-if="!verifyLoading && verifyCode" class="text-caption mt-3 mb-0" style="word-break: break-all;">
          Kayıtlı doğrulama kodu: {{ verifyCode }}
        </p>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="text" @click="verifyOpen = false">Kapat</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
  <AfApprovalDialog
    :open="approvalOpen"
    :expense-id="approvalId"
    @close="approvalOpen = false"
    @changed="fetchDataItems"
    @preview="openFilePreview"
  />
  <AfPaymentDialog
    :open="paymentOpen"
    :expense-id="paymentId"
    @close="paymentOpen = false"
    @changed="fetchDataItems"
    @preview="openFilePreview"
  />

  <!-- Dosya önizleme modalı (liste dosya hücresine tıklanınca) -->
  <v-dialog v-model="showFilePreviewDialog" max-width="90vw" max-height="90vh" :z-index="4000" @click:outside="closeFilePreview">
    <v-card>
      <v-card-title class="d-flex justify-space-between align-center">
        <span>Dosya Önizleme – {{ filePreviewFileName }}</span>
        <v-btn icon variant="text" @click="closeFilePreview">
          <XIcon size="18" />
        </v-btn>
      </v-card-title>
      <v-card-text class="text-center pa-4" style="max-height: 80vh; overflow: auto;">
        <v-progress-circular v-if="filePreviewLoading" indeterminate color="primary" size="48" class="my-8" />
        <template v-else-if="filePreviewKind === 'image' && filePreviewImageUrl">
          <img
            :src="filePreviewImageUrl"
            alt="Önizleme"
            style="max-width: 100%; max-height: 70vh; object-fit: contain;"
          />
        </template>
        <iframe
          v-else-if="filePreviewKind === 'pdf' && filePreviewImageUrl"
          :src="filePreviewImageUrl"
          title="PDF önizleme"
          style="width: 100%; height: 70vh; border: 0;"
        />
        <template v-else-if="!filePreviewLoading && filePreviewPath">
          <v-icon icon="mdi-file-outline" size="80" color="grey" class="my-4"></v-icon>
          <div class="text-body-2 text-medium-emphasis mb-4">{{ filePreviewFileName }}</div>
          <div class="text-caption text-medium-emphasis">Bu dosya türü tarayıcıda önizlenemiyor. İndir butonunu kullanın.</div>
        </template>
        <div v-else-if="!filePreviewLoading" class="text-medium-emphasis py-8">Önizleme yüklenemedi.</div>
      </v-card-text>
      <v-divider />
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn
          v-if="filePreviewPath && filePreviewFileName"
          color="primary"
          variant="flat"
          @click="downloadPreviewFile"
        >
          <DownloadIcon size="18" class="mr-2" />
          İndir
        </v-btn>
        <v-btn variant="outlined" @click="closeFilePreview">Kapat</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
  <CrmQuickEntryDialog v-model="quickEntryOpen" @saved="refreshData" />
</template>

<style scoped>
.af-automated-form-list-card-item {
  min-width: 0;
  overflow: visible;
}

/*
 * Yatay scroll tek kaynak: .af-automated-form-list-scroll
 * Vuetify .v-table overflow:hidden scroll çubuğunu gizleyebiliyor; iç katmanlar visible bırakılır.
 */
.af-automated-form-list-scroll {
  display: block;
  width: 100%;
  max-width: 100%;
  min-width: 0;
  overflow-x: auto;
  overflow-y: visible;
  -webkit-overflow-scrolling: touch;
  padding-bottom: 2px;
}

.af-automated-form-list-scroll::-webkit-scrollbar {
  height: 10px;
}

.af-automated-form-list-scroll::-webkit-scrollbar-thumb {
  background: rgba(var(--v-theme-on-surface), 0.35);
  border-radius: 6px;
}

.af-automated-form-list-scroll::-webkit-scrollbar-track {
  background: rgba(var(--v-theme-on-surface), 0.08);
  border-radius: 6px;
}

.af-automated-form-list-table {
  display: block;
  width: 100%;
  min-width: 100%;
}

.af-automated-form-list-table :deep(.v-table),
.af-automated-form-list-table :deep(.v-table__wrapper) {
  overflow: visible !important;
  width: 100%;
}

.af-automated-form-list-table :deep(table) {
  /* Fill container when few columns; grow past 100% (via th min-width) when many → scroll. */
  width: 100% !important;
  min-width: 100% !important;
  table-layout: auto !important;
}

.af-header-sort {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  border: 0;
  background: transparent;
  color: inherit;
  font: inherit;
  cursor: pointer;
  padding: 0;
}

.af-header-sort-idle {
  opacity: 0.35;
}

.af-list-row-logo :deep(.v-img__img) {
  object-fit: contain;
  padding: 3px;
}

.af-list-row-initials {
  font-size: 11px;
  font-weight: 600;
  line-height: 1;
}

.af-automated-form-list-table :deep(th.v-data-table__th),
.af-automated-form-list-table :deep(td.v-data-table__td) {
  white-space: nowrap !important;
}

.af-automated-form-list-table :deep(thead th:not(:last-child)),
.af-automated-form-list-table :deep(tbody td:not(:last-child)) {
  min-width: 160px;
}

.af-automated-form-list-table :deep(th.af-expand-col),
.af-automated-form-list-table :deep(td.v-data-table__td--expanded-row) {
  width: 40px !important;
  min-width: 40px !important;
  max-width: 40px !important;
  padding-left: 4px !important;
  padding-right: 4px !important;
}

.af-automated-form-list-table :deep(thead th:last-child),
.af-automated-form-list-table :deep(tbody td:last-child) {
  min-width: 110px;
}

/* İşlemler sütunu (son sütun) sağa sabit — yatay scroll'da düzenle/sil hep görünür (OC board list ile aynı). */
.af-automated-form-list-table :deep(table) > thead > tr > th:last-child,
.af-automated-form-list-table :deep(table) > tbody > tr > td:last-child {
  position: sticky;
  right: 0;
  background: rgb(var(--v-theme-surface));
  box-shadow: -6px 0 6px -6px rgba(0, 0, 0, 0.18);
}

.af-automated-form-list-table :deep(table) > tbody > tr > td:last-child {
  z-index: 1;
}

.af-automated-form-list-table :deep(table) > thead > tr > th:last-child {
  z-index: 2;
}

.af-slip-menu :deep(.v-list-subheader) {
  min-height: 28px;
  padding-top: 6px;
  font-size: 0.68rem;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-transform: uppercase;
}

.af-slip-menu :deep(.v-list-item__prepend > .v-icon) {
  opacity: 0.9;
}
</style>
