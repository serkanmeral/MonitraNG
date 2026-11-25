<script setup lang="ts">
/**
 * Salt okunur rapor çalıştırıcı — katalog tanımından tablo + filtre + expand.
 */
import ReportingExpandPanel from '@/components/apps/reporting/ReportingExpandPanel.vue';
import ReportingParametersPanel from '@/components/apps/reporting/ReportingParametersPanel.vue';
import ReportingSummaryCards from '@/components/apps/reporting/ReportingSummaryCards.vue';
import ReportingSummaryFooter from '@/components/apps/reporting/ReportingSummaryFooter.vue';
import ReportingExportDialog from '@/components/apps/reporting/ReportingExportDialog.vue';
import AfListFilters from '@/components/apps/automated-forms/AfListFilters.vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { useReportingColumnAccess } from '@/composables/useReportingColumnAccess';
import {
  ReportingCatalogService,
  reportingDomainKey,
} from '@/services/reportingCatalogService';
import { fetchReportingPreview } from '@/services/reportingService';
import { useAuthStore } from '@/stores/auth';
import { useDatasetStore, type FieldDefinition } from '@/stores/apps/dataset';
import { draftFromReportDefinition } from '@/utils/reportingCatalogStorage';
import { canViewReportingReport } from '@/utils/reportingReportAccess';
import { cloneAfListFilters } from '@/utils/reportingDefaultFilters';
import {
  exportReportingRowsToCsv,
  exportReportingRowsToXlsx,
  listReportingExportColumnChoices,
  type ReportingExportFormat,
} from '@/utils/reportingExport';
import { fetchReportingExportRows, REPORTING_EXPORT_SOFT_CAP } from '@/utils/reportingExportFetch';
import { ODAK_DATA_TABLE_EXPAND_COLUMN } from '@/utils/odakSiparisConfig';
import {
  getListColumnCellStyle,
  isListColumnTextTruncated,
} from '@/utils/afListColumnFormat';
import type { OdakHubListConfig } from '@/utils/odakSiparisHubListConfig';
import type { AfListFilter } from '@/utils/afListFilters';
import { loadReportingRelationFilterOptions } from '@/utils/reportingRelationFilterOptions';
import {
  buildReportingFilterColumns,
  buildReportingListHeaders,
  columnConfigByField,
  isReportingBoolField,
  isReportingNumberField,
  normalizeReportingListConfig,
  parseReportingBoolValue,
  readReportingColumnValue,
  reportingCellRawForColumn,
  reportingDataTableRow,
  visibleReportingColumnKeys,
} from '@/utils/reportingListConfig';
import { emptyOdakFieldPoliciesBlob } from '@/utils/odakSiparisFieldPolicies';
import { reportingRowId, defaultReportingExpandConfigFromFields } from '@/utils/reportingExpandLayout';
import {
  emptyReportingSummaryConfig,
  fetchReportingSummary,
  reportingSummarySearchableTextFields,
  reportingSummaryShowCards,
  reportingSummaryShowFooter,
  type ReportingSummaryValues,
} from '@/utils/reportingSummary';
import type { ReportingSummaryConfig } from '@/types/apps/reporting';
import { ensureOdakEgitimParticipantsExpandTab } from '@/utils/reportingOdakEgitimExpandMigrations';
import {
  buildReportingRuntimeQuery,
  defaultReportingParameterValues,
  reportingParameterSearchText,
  reportingParametersReady,
} from '@/utils/reportingParameters';
import type { ReportingParameterValues } from '@/utils/reportingParameterValueKeys';
import { bootstrapReportingCatalog } from '@/utils/reportingCatalogBootstrap';
import { reportingCellDisplayValue } from '@/utils/reportingCellDisplay';
import { openReportingColumnLink } from '@/utils/reportingColumnLink';
import {
  buildReportingFiltersSummary,
  REPORTING_DOCUMENT_ROW_SOFT_CAP,
} from '@/utils/reportingDocumentBindings';
import {
  listReportingGeneratedDocuments,
  mapReportingRowsForDocumentTable,
  reportingDocumentFolderParentId,
  resolveReportingDiTemplateId,
} from '@/utils/reportingDocumentGenerate';
import {
  buildReportingDocumentTokenContext,
  resolveReportingDocumentName,
  resolveReportingGeneratedAt,
} from '@/utils/reportingDocumentTokens';
import { diGenerateFromTemplate } from '@/services/documentIntelligenceService';
import { openDiResourceInNewTab } from '@/utils/diResourceLink';
import { copyTextToClipboard } from '@/utils/clipboard';
import {
  buildReportingShareHref,
  REPORTING_BROWSE_SHARE_PATH,
} from '@/utils/reportingShareLink';
import type { DiResource } from '@/types/apps/documentIntelligence';
import type { ReportingDocumentBinding } from '@/types/apps/reporting';
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import {
  ArrowLeftIcon,
  DownloadIcon,
  ExternalLinkIcon,
  FileTextIcon,
  LinkIcon,
  RefreshIcon,
  PencilIcon,
  TrashIcon,
} from 'vue-tabler-icons';

const props = withDefaults(
  defineProps<{
    reportId: string;
    /** Browse layout: breadcrumb / kataloğa dön gizlenir. */
    embedded?: boolean;
    /** Designer + DG pipeline gibi admin araçları. */
    showAdminTools?: boolean;
    /** Paylaşım linki tabanı (browse veya embed). */
    shareBasePath?: string;
    /** Artınca rapor yeniden çalıştırılır (AF CRUD sonrası yenileme). */
    refreshToken?: number;
    /**
     * AF gömülü liste: satır Düzenle/Sil. Yalnızca Dynamic Form view açılışında true;
     * rapor browse/embed/designer runner'da false kalır.
     */
    afRowActions?: boolean;
    afCanUpdate?: boolean;
    afCanDelete?: boolean;
  }>(),
  {
    embedded: false,
    showAdminTools: true,
    shareBasePath: REPORTING_BROWSE_SHARE_PATH,
    refreshToken: 0,
    afRowActions: false,
    afCanUpdate: false,
    afCanDelete: false,
  }
);

const emit = defineEmits<{
  'af-edit': [row: Record<string, unknown>];
  'af-delete': [row: Record<string, unknown>];
}>();

const route = useRoute();
const router = useRouter();
const authStore = useAuthStore();
const datasetStore = useDatasetStore();

const nuxtApp = useNuxtApp();
const i18n = nuxtApp.vueApp.config.globalProperties.$i18n;
const t = (key: string, params?: Record<string, unknown>) => {
  if (i18n?.t) return i18n.t(key, params);
  if (i18n?.global?.t) return i18n.global.t(key, params);
  return key;
};

const catalogDomainKey = computed(() =>
  reportingDomainKey(authStore.userInfo?.domain_id, authStore.userInfo?.domain_name)
);

const catalogService = computed(() => new ReportingCatalogService(catalogDomainKey.value));

const report = computed(() => catalogService.value.getReport(props.reportId));
const accessDenied = ref(false);
const notFound = ref(false);

const title = ref('');
const description = ref('');
const datasetName = ref('');
const listConfig = ref(report.value?.listConfig ?? { columns: [] });
const expandConfig = ref(defaultReportingExpandConfigFromFields([]));
const summaryConfig = ref<ReportingSummaryConfig>(emptyReportingSummaryConfig());
const summaryValues = ref<ReportingSummaryValues>({});
const summaryLoading = ref(false);
const fieldPolicies = ref(emptyOdakFieldPoliciesBlob());
const defaultFilters = ref<AfListFilter[]>([]);
const reportParameters = ref(report.value?.parameters ?? []);
const parameterValues = ref<ReportingParameterValues>({});
const advancedFilters = ref<AfListFilter[]>([]);
const runtimeFiltersKey = ref(0);

const { canViewColumn } = useReportingColumnAccess(fieldPolicies);

const schemaFields = ref<FieldDefinition[]>([]);
const schemaLoading = ref(false);
const runLoading = ref(false);
const runRows = ref<Record<string, unknown>[]>([]);
const runTotal = ref(0);
const runError = ref<string | null>(null);
const dgQuery = ref<unknown>(null);
const dgRequestUrl = ref<string | null>(null);
/** When true, next run requests showQuery=true and shows the pipeline panel. */
const showDgQueryPanel = ref(false);
const dgQueryExpanded = ref<string | undefined>(undefined);
const exporting = ref(false);
const exportDialogOpen = ref(false);
const copyLinkBusy = ref(false);
const copyLinkMessage = ref('');
const copyLinkSnackbar = ref(false);
const documentsDialog = ref(false);
const documentsGenerating = ref(false);
const documentsError = ref('');
const documentsSuccess = ref('');
const lastGeneratedResourceId = ref<string | null>(null);
const generatedDocuments = ref<DiResource[]>([]);
const generatedDocumentsLoading = ref(false);
const generatedDocumentsError = ref('');
const tablePage = ref(1);
const itemsPerPage = ref(50);
const itemsPerPageOptions = [25, 50, 100];
const tableSortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([]);
const sortInitialized = ref(false);
const expandedIds = ref<string[]>([]);

const page = computed(() => ({ title: title.value || t('reporting.runner.title') }));
const breadcrumbs = computed(() => [
  { text: t('reporting.breadcrumbs.home'), disabled: false, href: '/' },
  { text: t('reporting.breadcrumbs.reporting'), disabled: false, href: '/apps/reporting' },
  { text: title.value || t('reporting.runner.title'), disabled: true, href: '#' },
]);

const filterColumns = computed(() =>
  buildReportingFilterColumns(listConfig.value, schemaFields.value ?? [], (field) => canViewColumn(field))
);

const relationOptionsByKey = ref<Record<string, { value: string; title: string }[]>>({});
watch(
  () => [filterColumns.value, schemaFields.value, listConfig.value.columns] as const,
  ([columns, fields, listColumns]) => {
    void loadReportingRelationFilterOptions(columns, fields ?? [], listColumns).then((options) => {
      relationOptionsByKey.value = options;
    });
  },
  { immediate: true }
);

/** Gelişmiş filtre paneli — rapor parametrelerinden bağımsız; filtrelenebilir sütun varsa gösterilir. */
const showAdvancedFilterPanel = computed(() => filterColumns.value.length > 0);

const tableHeaders = computed(() => {
  const headers = buildReportingListHeaders(listConfig.value, schemaFields.value ?? [], (field) =>
    canViewColumn(field)
  );
  if (props.reportId === 'rpt_izin_bakiye') {
    for (const header of headers) {
      if (isEndAlignedColumn(header.key)) header.align = 'end';
    }
  }
  const withExpand = expandConfig.value.enabled
    ? [{ ...ODAK_DATA_TABLE_EXPAND_COLUMN }, ...headers]
    : headers;
  if (
    props.afRowActions &&
    (props.afCanUpdate || props.afCanDelete)
  ) {
    return [
      ...withExpand,
      {
        title: t('automated-forms.view.table.headers.actions'),
        key: '__afActions',
        sortable: false,
        width: '100px',
        align: 'end' as const,
      },
    ];
  }
  return withExpand;
});

const showAfRowActionButtons = computed(
  () => props.afRowActions && (props.afCanUpdate || props.afCanDelete)
);

function onAfEditRow(item: Record<string, unknown>) {
  emit('af-edit', reportingDataTableRow(item));
}

function onAfDeleteRow(item: Record<string, unknown>) {
  emit('af-delete', reportingDataTableRow(item));
}

const tableItems = computed(() =>
  runRows.value.map((row, index) => ({
    ...row,
    __dataId: reportingRowId(row) || `run-row-${index}`,
  }))
);

const visibleColumns = computed(() =>
  visibleReportingColumnKeys(listConfig.value, (field) => canViewColumn(field))
);

const reportRunBindings = computed(() =>
  (report.value?.documentBindings ?? []).filter((b) => b.contextType === 'reportRun')
);

function cellRaw(item: Record<string, unknown>, listKey: string): string {
  const col = columnConfigByField(listConfig.value, listKey);
  if (col) return reportingCellRawForColumn(item, col);
  return reportingCellRawForColumn(item, { fieldName: listKey, visible: true, order: 0, sortable: false, filterable: false });
}

const columnTitleMap = computed(() => {
  const map: Record<string, string> = {};
  for (const h of tableHeaders.value) {
    if (h.key !== ODAK_DATA_TABLE_EXPAND_COLUMN.key) {
      map[h.key] = h.title;
    }
  }
  return map;
});

const exportColumnOptions = computed(() =>
  listReportingExportColumnChoices(listConfig.value, columnTitleMap.value, (field) =>
    canViewColumn(field)
  ).map((c) => ({ key: c.key, title: c.title }))
);

async function hydrateFromReport() {
  await bootstrapReportingCatalog(catalogDomainKey.value);
  const r = catalogService.value.getReport(props.reportId);
  if (!r) {
    notFound.value = true;
    return;
  }
  if (!canViewReportingReport(r.visibilityPolicies, authStore.userGroups)) {
    accessDenied.value = true;
    return;
  }
  const draft = draftFromReportDefinition(r);
  title.value = draft.title;
  description.value = draft.description ?? '';
  datasetName.value = draft.datasetName;
  listConfig.value = draft.listConfig;
  ensureIzinBalanceKidemColumn(listConfig.value);
  normalizeReportingListConfig(listConfig.value);

  const expandMigrated = ensureOdakEgitimParticipantsExpandTab(
    JSON.parse(JSON.stringify(draft.expand)) as typeof draft.expand,
    draft.datasetName
  );
  expandConfig.value = expandMigrated.expand;
  if (expandMigrated.changed) {
    void catalogService.value.saveReport({
      ...r,
      expand: expandMigrated.expand,
      updatedAt: new Date().toISOString(),
    });
  }

  summaryConfig.value = draft.summary ?? emptyReportingSummaryConfig();
  fieldPolicies.value = draft.fieldPolicies;
  defaultFilters.value = draft.defaultFilters;
  reportParameters.value = draft.parameters ?? [];
  parameterValues.value = defaultReportingParameterValues(reportParameters.value);

  // Deep link query → parametreler (personId → person; diğerleri param id)
  const nextParams = { ...parameterValues.value };
  for (const param of reportParameters.value) {
    const fromId = route.query[param.id];
    const fromPersonAlias =
      param.type === 'person' || param.id === 'person' ? route.query.personId : undefined;
    const raw = typeof fromId === 'string' && fromId.trim() ? fromId : fromPersonAlias;
    if (typeof raw === 'string' && raw.trim()) {
      nextParams[param.id] = raw.trim();
    }
  }
  parameterValues.value = nextParams;

  applyRuntimeFiltersFromDefaults();
}

function applyRuntimeFiltersFromDefaults() {
  advancedFilters.value = cloneAfListFilters(defaultFilters.value);
  runtimeFiltersKey.value += 1;
}

function applyDefaultSortFromConfig() {
  const field = listConfig.value.defaultSortBy?.trim();
  if (!field) {
    tableSortBy.value = [];
    return;
  }
  const col = listConfig.value.columns.find((c) => c.fieldName === field);
  if (!col?.sortable) {
    tableSortBy.value = [];
    return;
  }
  tableSortBy.value = [
    {
      key: field,
      order: listConfig.value.defaultSortOrder === 'asc' ? 'asc' : 'desc',
    },
  ];
}

function currentSortField(): string {
  const s = tableSortBy.value[0];
  if (!s?.key) return listConfig.value.defaultSortBy ?? '';
  const col = columnConfigByField(listConfig.value, s.key);
  if (col && !col.sortable) return listConfig.value.defaultSortBy ?? s.key;
  return s.key;
}

function currentSortDesc(): boolean {
  const s = tableSortBy.value[0];
  if (!s) return listConfig.value.defaultSortOrder !== 'asc';
  return s.order === 'desc';
}

function cellDisplay(raw: string, fieldName: string): string {
  const col = columnConfigByField(listConfig.value, fieldName);
  return reportingCellDisplayValue(raw, col);
}

function columnReportLink(fieldName: string) {
  return columnConfigByField(listConfig.value, fieldName)?.reportLink;
}

function onColumnLinkClick(fieldName: string, item: Record<string, unknown>) {
  const link = columnReportLink(fieldName);
  if (!link) return;
  openReportingColumnLink({
    link,
    row: reportingDataTableRow(item),
  });
}

function cellTitle(item: Record<string, unknown>, listKey: string): string | undefined {
  const col = columnConfigByField(listConfig.value, listKey);
  if (!col) return undefined;
  const full = cellRaw(item, listKey);
  return isListColumnTextTruncated(full, col?.format) ? full : undefined;
}

function cellStyle(fieldName: string, raw: string, row: Record<string, unknown>): Record<string, string> {
  const col = columnConfigByField(listConfig.value, fieldName);
  return getListColumnCellStyle(raw, fieldName, col?.format, row);
}

const balanceTable = computed(() => props.reportId === 'rpt_izin_bakiye');

function ensureIzinBalanceKidemColumn(config: OdakHubListConfig) {
  if (props.reportId !== 'rpt_izin_bakiye') return;
  if (config.columns.some((column) => column.fieldName === 'kidemYil' || column.derive?.kind === 'completedYears')) {
    return;
  }
  const hire = config.columns.find(
    (column) => column.fieldName === 'personelId' && column.relationDisplayField === 'iseGiris'
  );
  config.columns.push({
    fieldName: 'kidemYil',
    title: 'Kıdem',
    visible: true,
    order: (hire?.order ?? 4) + 0.5,
    sortable: false,
    filterable: false,
    width: 100,
    virtual: true,
    derive: { kind: 'completedYears', from: 'personelId.iseGiris' },
  });
}

function isBoolColumn(fieldName: string): boolean {
  return isReportingBoolField(schemaFields.value ?? [], fieldName);
}

function isYearsColumn(listKey: string): boolean {
  return columnConfigByField(listConfig.value, listKey)?.derive?.kind === 'completedYears';
}

function isNumberColumn(listKey: string): boolean {
  return isReportingNumberField(schemaFields.value ?? [], listKey);
}

function isEndAlignedColumn(listKey: string): boolean {
  return balanceTable.value && (isYearsColumn(listKey) || isNumberColumn(listKey));
}

function numberChipColor(raw: string): string {
  const parsed = Number(raw.replace(',', '.'));
  if (!Number.isFinite(parsed) || parsed === 0) return 'secondary';
  return parsed < 0 ? 'error' : 'success';
}

function boolCellValue(item: Record<string, unknown>, listKey: string): boolean | null {
  const col = columnConfigByField(listConfig.value, listKey);
  const raw = col ? readReportingColumnValue(item, col) : item[listKey];
  return parseReportingBoolValue(raw);
}

function runtimeQuery() {
  return buildReportingRuntimeQuery(
    reportParameters.value,
    parameterValues.value,
    defaultFilters.value,
    advancedFilters.value
  );
}

async function loadSchema() {
  const name = datasetName.value?.trim();
  if (!name) return;
  schemaLoading.value = true;
  runError.value = null;
  try {
    await authStore.ensureValidToken();
    const ds = await datasetStore.fetchDatasetByName(name);
    schemaFields.value = ds?.fields ?? [];
    applyDefaultSortFromConfig();
    sortInitialized.value = true;
  } catch (e: unknown) {
    schemaFields.value = [];
    runError.value = e instanceof Error ? e.message : t('reporting.errors.schemaLoad');
  } finally {
    schemaLoading.value = false;
  }
}

async function runReport() {
  if (!datasetName.value) {
    runError.value = t('reporting.errors.pickDataset');
    return;
  }
  if (!visibleColumns.value.length) {
    runError.value = t('reporting.errors.pickColumns');
    return;
  }
  if (!reportingParametersReady(reportParameters.value, parameterValues.value)) {
    runError.value = t('reporting.runner.parametersRequired');
    return;
  }

  runLoading.value = true;
  runError.value = null;
  try {
    await authStore.ensureValidToken();
    const skip = (tablePage.value - 1) * itemsPerPage.value;
    const query = runtimeQuery();
    const searchText = reportingParameterSearchText(reportParameters.value, parameterValues.value);
    const summaryPromise =
      summaryConfig.value.metrics.length && summaryConfig.value.placement !== 'none'
        ? (async () => {
            summaryLoading.value = true;
            try {
              summaryValues.value = await fetchReportingSummary({
                datasetName: datasetName.value,
                metrics: summaryConfig.value.metrics,
                filters: query.filters,
                mongoMatch: query.mongoMatch,
                search: searchText,
                textFieldNames: reportingSummarySearchableTextFields(schemaFields.value),
              });
            } catch {
              summaryValues.value = {};
            } finally {
              summaryLoading.value = false;
            }
          })()
        : Promise.resolve();

    const [result] = await Promise.all([
      fetchReportingPreview({
        datasetName: datasetName.value,
        listConfig: listConfig.value,
        expandConfig: expandConfig.value,
        canViewColumn: (field) => canViewColumn(field),
        advancedFilters: query.filters,
        mongoMatch: query.mongoMatch,
        search: searchText,
        sortField: currentSortField(),
        sortDesc: currentSortDesc(),
        skip,
        limit: itemsPerPage.value,
        expand: true,
        showQuery: showDgQueryPanel.value,
      }),
      summaryPromise,
    ]);
    runRows.value = result.rows;
    runTotal.value = result.totalCount;
    dgQuery.value = showDgQueryPanel.value ? (result.dgQuery ?? null) : null;
    dgRequestUrl.value = showDgQueryPanel.value ? (result.requestUrl ?? null) : null;
    expandedIds.value = [];
  } catch (e: unknown) {
    runRows.value = [];
    runTotal.value = 0;
    summaryValues.value = {};
    dgQuery.value = null;
    dgRequestUrl.value = null;
    runError.value = e instanceof Error ? e.message : t('reporting.errors.previewFailed');
  } finally {
    runLoading.value = false;
  }
}

async function onShowDgQueryPanelChange(enabled: boolean | null) {
  if (!enabled) {
    dgQuery.value = null;
    dgRequestUrl.value = null;
    dgQueryExpanded.value = undefined;
    return;
  }
  dgQueryExpanded.value = 'pipeline';
  if (dgQuery.value != null) return;
  if (
    reportingParametersReady(reportParameters.value, parameterValues.value) &&
    visibleColumns.value.length &&
    datasetName.value
  ) {
    await runReport();
  }
}

function onParametersRun(values: ReportingParameterValues) {
  parameterValues.value = values;
  if (tablePage.value !== 1) tablePage.value = 1;
  else void runReport();
}

const ADVANCED_FILTERS_DEBOUNCE_MS = 450;
let advancedFiltersRunTimer: ReturnType<typeof setTimeout> | null = null;

function scheduleAdvancedFiltersRun() {
  if (advancedFiltersRunTimer) clearTimeout(advancedFiltersRunTimer);
  advancedFiltersRunTimer = setTimeout(() => {
    advancedFiltersRunTimer = null;
    if (tablePage.value !== 1) tablePage.value = 1;
    else void runReport();
  }, ADVANCED_FILTERS_DEBOUNCE_MS);
}

function onAdvancedFiltersUpdate(filters: AfListFilter[]) {
  advancedFilters.value = filters;
  scheduleAdvancedFiltersRun();
}

function onTableOptions(options: {
  page: number;
  itemsPerPage: number;
  sortBy: { key: string; order: 'asc' | 'desc' }[];
}) {
  if (!sortInitialized.value) return;

  const pageChanged = options.page !== tablePage.value;
  const sizeChanged = options.itemsPerPage !== itemsPerPage.value;
  const sortChanged = JSON.stringify(options.sortBy) !== JSON.stringify(tableSortBy.value);

  tablePage.value = options.page;
  itemsPerPage.value = options.itemsPerPage;
  tableSortBy.value = options.sortBy ?? [];

  if (pageChanged || sizeChanged || sortChanged) {
    void runReport();
  }
}

function resetRuntimeFiltersToDefaults() {
  applyRuntimeFiltersFromDefaults();
  if (tablePage.value !== 1) tablePage.value = 1;
  else void runReport();
}

function goBackToCatalog() {
  const categoryId = report.value?.categoryId;
  void router.push({
    path: '/apps/reporting',
    query: categoryId ? { categoryId } : undefined,
  });
}

function openDesigner() {
  void router.push(`/apps/reporting/designer/${props.reportId}`);
}

async function copyShareLink() {
  const href = buildReportingShareHref({
    reportId: props.reportId,
    parameters: reportParameters.value,
    values: parameterValues.value,
    basePath: props.shareBasePath,
  });
  if (!href) {
    copyLinkMessage.value = t('reporting.runner.copyLinkFailed');
    copyLinkSnackbar.value = true;
    return;
  }
  copyLinkBusy.value = true;
  try {
    const ok = await copyTextToClipboard(href);
    copyLinkMessage.value = ok
      ? t('reporting.runner.copyLinkSuccess')
      : t('reporting.runner.copyLinkFailed');
    copyLinkSnackbar.value = true;
  } finally {
    copyLinkBusy.value = false;
  }
}

function openExportDialog() {
  if (!runRows.value.length && runTotal.value <= 0) return;
  exportDialogOpen.value = true;
}

async function onExportConfirm(payload: { format: ReportingExportFormat; columnKeys: string[] }) {
  if (!datasetName.value) return;
  if (!reportingParametersReady(reportParameters.value, parameterValues.value)) {
    runError.value = t('reporting.runner.parametersRequired');
    return;
  }

  exporting.value = true;
  try {
    await authStore.ensureValidToken();
    const query = runtimeQuery();
    const searchText = reportingParameterSearchText(reportParameters.value, parameterValues.value);
    const fetched = await fetchReportingExportRows({
      datasetName: datasetName.value,
      listConfig: listConfig.value,
      expandConfig: expandConfig.value,
      canViewColumn: (field) => canViewColumn(field),
      advancedFilters: query.filters,
      mongoMatch: query.mongoMatch,
      search: searchText,
      sortField: currentSortField(),
      sortDesc: currentSortDesc(),
      softCap: REPORTING_EXPORT_SOFT_CAP,
    });

    const safeName = title.value.replace(/[^\w\-]+/g, '_').slice(0, 48) || 'report';
    const opts = {
      columnKeys: payload.columnKeys,
      canViewColumn: (field: string) => canViewColumn(field),
    };
    if (payload.format === 'xlsx') {
      exportReportingRowsToXlsx(
        fetched.rows,
        listConfig.value,
        columnTitleMap.value,
        safeName,
        { ...opts, sheetName: safeName.slice(0, 31) || 'Report' }
      );
    } else {
      exportReportingRowsToCsv(fetched.rows, listConfig.value, columnTitleMap.value, safeName, opts);
    }
    exportDialogOpen.value = false;
  } catch (e: unknown) {
    runError.value = e instanceof Error ? e.message : t('reporting.export.failed');
  } finally {
    exporting.value = false;
  }
}

function openDocumentsDialog() {
  documentsError.value = '';
  documentsSuccess.value = '';
  generatedDocumentsError.value = '';
  lastGeneratedResourceId.value = null;
  documentsDialog.value = true;
  void loadGeneratedDocuments();
}

function openResourceInDi(resourceId: string | null | undefined) {
  openDiResourceInNewTab(resourceId);
}

function openGeneratedInDi() {
  openResourceInDi(lastGeneratedResourceId.value);
}

function formatDocumentCreatedAt(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString();
}

async function loadGeneratedDocuments() {
  generatedDocumentsLoading.value = true;
  generatedDocumentsError.value = '';
  try {
    await authStore.ensureValidToken();
    generatedDocuments.value = await listReportingGeneratedDocuments(props.reportId);
  } catch (e: unknown) {
    generatedDocuments.value = [];
    generatedDocumentsError.value =
      e instanceof Error ? e.message : t('reporting.runner.historyLoadFailed');
  } finally {
    generatedDocumentsLoading.value = false;
  }
}

async function generateReportDocument(binding: ReportingDocumentBinding) {
  if (!datasetName.value) {
    documentsError.value = t('reporting.errors.pickDataset');
    return;
  }
  if (!reportingParametersReady(reportParameters.value, parameterValues.value)) {
    documentsError.value = t('reporting.runner.parametersRequired');
    return;
  }

  documentsGenerating.value = true;
  documentsError.value = '';
  documentsSuccess.value = '';
  lastGeneratedResourceId.value = null;

  try {
    await authStore.ensureValidToken();
    const query = runtimeQuery();
    const searchText = reportingParameterSearchText(reportParameters.value, parameterValues.value);

    let preview = await fetchReportingPreview({
      datasetName: datasetName.value,
      listConfig: listConfig.value,
      expandConfig: expandConfig.value,
      canViewColumn: (field) => canViewColumn(field),
      advancedFilters: query.filters,
      mongoMatch: query.mongoMatch,
      search: searchText,
      sortField: currentSortField(),
      sortDesc: currentSortDesc(),
      skip: 0,
      limit: REPORTING_DOCUMENT_ROW_SOFT_CAP,
      expand: true,
    });

    if (preview.totalCount > REPORTING_DOCUMENT_ROW_SOFT_CAP) {
      const ok = window.confirm(
        t('reporting.runner.rowCapConfirm', {
          count: preview.totalCount,
          cap: REPORTING_DOCUMENT_ROW_SOFT_CAP,
        })
      );
      if (!ok) return;
      preview = await fetchReportingPreview({
        datasetName: datasetName.value,
        listConfig: listConfig.value,
        expandConfig: expandConfig.value,
        canViewColumn: (field) => canViewColumn(field),
        advancedFilters: query.filters,
        mongoMatch: query.mongoMatch,
        search: searchText,
        sortField: currentSortField(),
        sortDesc: currentSortDesc(),
        skip: 0,
        limit: Math.min(preview.totalCount, 10000),
        expand: true,
      });
    }

    const tableRows = mapReportingRowsForDocumentTable(preview.rows, listConfig.value);
    const filtersSummary = buildReportingFiltersSummary({
      parameters: reportParameters.value,
      parameterValues: parameterValues.value,
      advancedFilters: query.filters,
    });
    const now = new Date();
    const tokenCtx = buildReportingDocumentTokenContext({
      reportTitle: title.value || binding.label,
      binding,
      parameterValues: parameterValues.value,
      parameters: reportParameters.value,
      advancedFilters: query.filters,
      rowCount: tableRows.length,
      now,
    });
    const documentName = resolveReportingDocumentName(binding, tokenCtx);
    const generatedAt = resolveReportingGeneratedAt(binding, tokenCtx);
    const templateId = await resolveReportingDiTemplateId(binding);
    const parentFolderId = await reportingDocumentFolderParentId(props.reportId, binding);

    const result = await diGenerateFromTemplate(templateId, {
      parentFolderId,
      documentName,
      preserveMissingPlaceholders: true,
      overrides: {
        reportTitle: title.value || binding.label,
        filtersSummary,
        generatedAt,
        rowCount: String(tableRows.length),
      },
      tableOverrides: {
        rows: tableRows,
      },
    });

    lastGeneratedResourceId.value = result.resourceId || null;
    documentsSuccess.value = t('reporting.runner.generateSuccess', {
      fileName: result.fileName || documentName,
    });
    await loadGeneratedDocuments();
  } catch (e: unknown) {
    documentsError.value =
      e instanceof Error ? e.message : t('reporting.runner.generateFailed');
  } finally {
    documentsGenerating.value = false;
  }
}

watch(
  () => catalogDomainKey.value,
  () => {
    hydrateFromReport();
  }
);

watch(
  () => props.showAdminTools,
  (admin) => {
    if (!admin) {
      showDgQueryPanel.value = false;
      dgQuery.value = null;
      dgRequestUrl.value = null;
      dgQueryExpanded.value = undefined;
    }
  },
  { immediate: true }
);

watch(
  () => props.reportId,
  () => {
    void hydrateFromReport().then(() =>
      loadSchema().then(() => {
        if (reportingParametersReady(reportParameters.value, parameterValues.value)) {
          void runReport();
        }
      })
    );
  }
);

watch(
  () => props.refreshToken,
  (token, prev) => {
    if (token == null || token === prev) return;
    if (!reportingParametersReady(reportParameters.value, parameterValues.value)) return;
    void runReport();
  }
);

onMounted(async () => {
  await authStore.ensureValidToken();
  await hydrateFromReport();
  void loadSchema().then(() => {
    if (reportingParametersReady(reportParameters.value, parameterValues.value)) {
      void runReport();
    }
  });
});

onBeforeUnmount(() => {
  if (advancedFiltersRunTimer) clearTimeout(advancedFiltersRunTimer);
});
</script>

<template>
  <div>
    <BaseBreadcrumb v-if="!embedded" :title="page.title" :breadcrumbs="breadcrumbs" />

    <v-alert v-if="notFound" type="warning" variant="tonal" class="mb-4">
      {{ t('reporting.runner.notFound') }}
      <v-btn
        v-if="!embedded"
        class="ml-2"
        size="small"
        variant="text"
        @click="goBackToCatalog"
      >
        {{ t('reporting.catalog.backToList') }}
      </v-btn>
    </v-alert>

    <v-alert v-else-if="accessDenied" type="error" variant="tonal" class="mb-4">
      {{ t('reporting.errors.accessDenied') }}
      <v-btn
        v-if="!embedded"
        class="ml-2"
        size="small"
        variant="text"
        @click="goBackToCatalog"
      >
        {{ t('reporting.catalog.backToList') }}
      </v-btn>
    </v-alert>

    <template v-else>
      <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-2">
        <v-btn
          v-if="!embedded"
          variant="text"
          size="small"
          class="text-none px-0"
          @click="goBackToCatalog"
        >
          <ArrowLeftIcon size="16" class="mr-1" />
          {{ t('reporting.catalog.backToList') }}
        </v-btn>
        <div v-else class="text-subtitle-1 font-weight-medium text-truncate pe-2">
          {{ title || t('reporting.runner.title') }}
        </div>
        <div class="d-flex flex-wrap ga-2">
          <v-btn
            v-if="!reportParameters.length"
            color="primary"
            variant="tonal"
            size="small"
            class="text-none"
            :loading="runLoading"
            @click="runReport"
          >
            <RefreshIcon size="16" class="mr-1" />
            {{ t('reporting.actions.run') }}
          </v-btn>
          <v-btn
            v-if="showAdminTools"
            variant="tonal"
            size="small"
            class="text-none"
            @click="openDesigner"
          >
            <PencilIcon size="16" class="mr-1" />
            {{ t('reporting.runner.editDesign') }}
          </v-btn>
          <v-btn
            variant="tonal"
            size="small"
            class="text-none"
            :loading="copyLinkBusy"
            :title="t('reporting.runner.copyLinkHint')"
            @click="copyShareLink"
          >
            <LinkIcon size="16" class="mr-1" />
            {{ t('reporting.runner.copyLink') }}
          </v-btn>
          <v-btn
            variant="tonal"
            size="small"
            class="text-none"
            @click="openDocumentsDialog"
          >
            <FileTextIcon size="16" class="mr-1" />
            {{ t('reporting.runner.documents') }}
          </v-btn>
          <v-btn
            variant="tonal"
            size="small"
            class="text-none"
            :loading="exporting"
            :disabled="!runRows.length && runTotal <= 0"
            @click="openExportDialog"
          >
            <DownloadIcon size="16" class="mr-1" />
            {{ t('reporting.export.button') }}
          </v-btn>
        </div>
      </div>

      <p
        v-if="description"
        class="text-body-2 text-medium-emphasis mb-2 text-truncate"
        :title="description"
      >
        {{ description }}
      </p>

      <ReportingExportDialog
        v-model="exportDialogOpen"
        :columns="exportColumnOptions"
        :estimated-total="runTotal"
        :soft-cap="REPORTING_EXPORT_SOFT_CAP"
        :exporting="exporting"
        @confirm="onExportConfirm"
      />

      <v-snackbar v-model="copyLinkSnackbar" :timeout="2500" color="primary">
        {{ copyLinkMessage }}
      </v-snackbar>

      <v-dialog v-model="documentsDialog" max-width="780">
        <v-card>
          <v-card-title>{{ t('reporting.runner.documentsTitle') }}</v-card-title>
          <v-card-text>
            <p class="text-caption text-medium-emphasis mb-3">
              {{ t('reporting.runner.documentsHint') }}
            </p>
            <v-alert v-if="documentsError" type="error" variant="tonal" density="compact" class="mb-3">
              {{ documentsError }}
            </v-alert>
            <v-alert v-if="documentsSuccess" type="success" variant="tonal" density="compact" class="mb-3">
              {{ documentsSuccess }}
              <v-btn
                v-if="lastGeneratedResourceId"
                class="ml-2"
                size="small"
                variant="text"
                @click="openGeneratedInDi"
              >
                {{ t('reporting.runner.openInDi') }}
              </v-btn>
            </v-alert>

            <div class="text-subtitle-2 mb-2">{{ t('reporting.runner.templatesSection') }}</div>
            <v-alert
              v-if="!reportRunBindings.length"
              type="info"
              variant="tonal"
              density="compact"
              class="mb-4"
            >
              {{ t('reporting.runner.documentsEmpty') }}
            </v-alert>
            <v-list v-else density="compact" class="border rounded mb-4">
              <v-list-item v-for="b in reportRunBindings" :key="b.id">
                <v-list-item-title>{{ b.label }}</v-list-item-title>
                <v-list-item-subtitle>{{ b.templateCode || b.templateId }}</v-list-item-subtitle>
                <template #append>
                  <v-btn
                    size="small"
                    color="primary"
                    variant="tonal"
                    :loading="documentsGenerating"
                    :disabled="documentsGenerating"
                    @click="generateReportDocument(b)"
                  >
                    {{ t('reporting.runner.generate') }}
                  </v-btn>
                </template>
              </v-list-item>
            </v-list>
            <v-progress-linear
              v-if="documentsGenerating"
              indeterminate
              color="primary"
              class="mb-4"
            />

            <div class="d-flex align-center justify-space-between flex-wrap ga-2 mb-2">
              <div class="text-subtitle-2">{{ t('reporting.runner.historySection') }}</div>
              <v-btn
                size="small"
                variant="text"
                class="text-none"
                :loading="generatedDocumentsLoading"
                @click="loadGeneratedDocuments"
              >
                <RefreshIcon size="16" class="mr-1" />
                {{ t('reporting.runner.refreshHistory') }}
              </v-btn>
            </div>
            <v-alert
              v-if="generatedDocumentsError"
              type="warning"
              variant="tonal"
              density="compact"
              class="mb-3"
            >
              {{ generatedDocumentsError }}
            </v-alert>
            <v-progress-linear
              v-if="generatedDocumentsLoading"
              indeterminate
              color="primary"
              class="mb-3"
            />
            <v-alert
              v-else-if="!generatedDocuments.length"
              type="info"
              variant="tonal"
              density="compact"
            >
              {{ t('reporting.runner.historyEmpty') }}
            </v-alert>
            <v-table v-else density="compact" class="border rounded text-body-2">
              <thead>
                <tr>
                  <th>{{ t('reporting.runner.historyColDocument') }}</th>
                  <th>{{ t('reporting.runner.historyColTemplate') }}</th>
                  <th>{{ t('reporting.runner.historyColBy') }}</th>
                  <th>{{ t('reporting.runner.historyColAt') }}</th>
                  <th class="text-right">{{ t('reporting.runner.historyColActions') }}</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="doc in generatedDocuments" :key="doc.id">
                  <td class="text-break">{{ doc.name || doc.fileName || doc.id }}</td>
                  <td>{{ doc.templateCode || doc.templateId || '—' }}</td>
                  <td>{{ doc.createdBy || '—' }}</td>
                  <td class="text-no-wrap">{{ formatDocumentCreatedAt(doc.createdAt) }}</td>
                  <td class="text-right">
                    <v-btn
                      size="small"
                      variant="tonal"
                      class="text-none"
                      @click="openResourceInDi(doc.id)"
                    >
                      <ExternalLinkIcon size="14" class="mr-1" />
                      {{ t('reporting.runner.openInDi') }}
                    </v-btn>
                  </td>
                </tr>
              </tbody>
            </v-table>
          </v-card-text>
          <v-card-actions>
            <v-spacer />
            <v-btn variant="text" @click="documentsDialog = false">
              {{ t('reporting.actions.cancel') }}
            </v-btn>
          </v-card-actions>
        </v-card>
      </v-dialog>

      <ReportingParametersPanel
        v-model="parameterValues"
        :parameters="reportParameters"
        :disabled="runLoading"
        @run="onParametersRun"
      />

      <v-card elevation="0" class="border">
        <div v-if="showAdvancedFilterPanel" class="px-3 pt-3">
          <AfListFilters
            :key="runtimeFiltersKey"
            compact
            :columns="filterColumns"
            :relation-options-by-key="relationOptionsByKey"
            :initial-filters="cloneAfListFilters(advancedFilters)"
            :initial-panel-open="advancedFilters.length > 0"
            :compact-hint="t('reporting.runner.advancedFiltersHint')"
            @update:filters="onAdvancedFiltersUpdate"
          >
            <template #compact-append>
              <v-btn
                v-if="defaultFilters.length"
                size="small"
                variant="text"
                class="text-none"
                @click="resetRuntimeFiltersToDefaults"
              >
                {{ t('reporting.defaultFilters.applyToPreview') }}
              </v-btn>
            </template>
          </AfListFilters>
        </div>

        <v-card-text :class="showAdvancedFilterPanel ? 'pt-2' : undefined">
          <v-progress-linear v-if="schemaLoading" indeterminate color="primary" class="mb-3" />

          <v-alert v-if="runError" type="error" variant="tonal" class="mb-3">
            {{ runError }}
          </v-alert>

          <div
            v-if="showAdminTools && reportingParametersReady(reportParameters, parameterValues)"
            class="d-flex flex-wrap align-center ga-3 mb-3"
          >
            <v-switch
              v-model="showDgQueryPanel"
              :label="t('reporting.runner.showDgQuery')"
              color="primary"
              density="compact"
              hide-details
              :disabled="runLoading"
              @update:model-value="onShowDgQueryPanelChange"
            />
          </div>

          <v-expansion-panels
            v-if="showAdminTools && showDgQueryPanel && dgQuery != null"
            v-model="dgQueryExpanded"
            class="mb-3"
            variant="accordion"
          >
            <v-expansion-panel value="pipeline">
              <v-expansion-panel-title>{{ t('reporting.runner.dgQueryTitle') }}</v-expansion-panel-title>
              <v-expansion-panel-text>
                <p v-if="dgRequestUrl" class="text-caption text-medium-emphasis mb-2 text-break">
                  {{ dgRequestUrl }}
                </p>
                <pre class="text-caption overflow-auto">{{ JSON.stringify(dgQuery, null, 2) }}</pre>
              </v-expansion-panel-text>
            </v-expansion-panel>
          </v-expansion-panels>

          <v-alert
            v-if="!reportingParametersReady(reportParameters, parameterValues)"
            type="info"
            variant="tonal"
            class="mb-3"
          >
            {{ t('reporting.runner.selectParameters') }}
          </v-alert>

          <div
            v-else-if="!visibleColumns.length && !runLoading"
            class="text-medium-emphasis text-body-2 py-8 text-center"
          >
            {{ t('reporting.hints.emptyPreview') }}
          </div>

          <template v-else-if="reportingParametersReady(reportParameters, parameterValues)">
            <ReportingSummaryCards
              v-if="reportingSummaryShowCards(summaryConfig)"
              :config="summaryConfig"
              :values="summaryValues"
              :loading="summaryLoading"
              dense
            />

            <v-data-table-server
              v-model:expanded="expandedIds"
              :headers="tableHeaders"
              :items="tableItems"
              :loading="runLoading"
              :items-per-page="itemsPerPage"
              :items-per-page-options="itemsPerPageOptions"
              :page="tablePage"
              :items-length="runTotal"
              :sort-by="tableSortBy"
              :show-expand="expandConfig.enabled"
              :expand-on-click="false"
              item-value="__dataId"
              :density="balanceTable ? 'comfortable' : 'compact'"
              :class="balanceTable ? 'border rounded-lg reporting-balance-table' : 'border rounded'"
              @update:options="onTableOptions"
            >
            <template v-for="col in visibleColumns" #[`item.${col}`]="{ item }">
              <span
                :key="col"
                class="d-inline-flex align-center"
                :class="isEndAlignedColumn(col) ? 'w-100 justify-end' : undefined"
                    :style="isBoolColumn(col) || isEndAlignedColumn(col) ? undefined : cellStyle(col, cellRaw(item, col), item)"
              >
                <template v-if="!canViewColumn(col, item)">
                  <span class="text-medium-emphasis">—</span>
                </template>
                <template v-else-if="isBoolColumn(col)">
                  <v-icon
                    v-if="boolCellValue(item, col) === true"
                    icon="mdi-check-circle"
                    color="success"
                    size="20"
                  />
                  <v-icon
                    v-else-if="boolCellValue(item, col) === false"
                    icon="mdi-close-circle-outline"
                    color="error"
                    size="20"
                  />
                  <span v-else class="text-medium-emphasis">—</span>
                </template>
                    <template v-else-if="isYearsColumn(col)">
                      <v-chip
                        v-if="cellRaw(item, col)"
                        size="small"
                        variant="tonal"
                        color="primary"
                      >
                        {{ cellDisplay(cellRaw(item, col), col) }} yıl
                      </v-chip>
                      <span v-else class="text-medium-emphasis">—</span>
                    </template>
                    <template v-else-if="balanceTable && col === 'bakiye'">
                      <v-chip
                        v-if="cellRaw(item, col)"
                        size="small"
                        variant="tonal"
                        :color="numberChipColor(cellRaw(item, col))"
                      >
                        {{ cellDisplay(cellRaw(item, col), col) }}
                      </v-chip>
                      <span v-else class="text-medium-emphasis">—</span>
                    </template>
                    <template v-else>
                      <a
                        v-if="columnReportLink(col)"
                        href="#"
                        class="text-primary text-decoration-underline"
                        :title="cellTitle(item, col)"
                        @click.prevent="onColumnLinkClick(col, item)"
                      >
                        {{ cellDisplay(cellRaw(item, col), col) }}
                      </a>
                      <span
                        v-else
                        :class="isEndAlignedColumn(col) ? 'text-body-2 reporting-balance-number' : undefined"
                        :title="cellTitle(item, col)"
                      >
                        {{ cellDisplay(cellRaw(item, col), col) || (isEndAlignedColumn(col) ? '—' : '') }}
                      </span>
                    </template>
              </span>
            </template>

            <template v-if="showAfRowActionButtons" #item.__afActions="{ item }">
              <div class="d-flex align-center justify-end ga-1">
                <v-btn
                  v-if="afCanUpdate"
                  icon
                  size="small"
                  variant="text"
                  color="primary"
                  :title="t('automated-forms.view.buttons.edit')"
                  @click.stop="onAfEditRow(item)"
                >
                  <PencilIcon size="18" />
                </v-btn>
                <v-btn
                  v-if="afCanDelete"
                  icon
                  size="small"
                  variant="text"
                  color="error"
                  :title="t('automated-forms.view.buttons.delete')"
                  @click.stop="onAfDeleteRow(item)"
                >
                  <TrashIcon size="18" />
                </v-btn>
              </div>
            </template>

            <template v-if="expandConfig.enabled" #expanded-row="{ columns, item }">
              <tr>
                <td :colspan="columns.length" class="pa-0">
                  <ReportingExpandPanel
                    :key="reportingRowId(reportingDataTableRow(item))"
                    :row="reportingDataTableRow(item)"
                    :expand-config="expandConfig"
                    :dataset-name="datasetName"
                    :fields="schemaFields ?? []"
                    :list-config="listConfig"
                    :can-view-field="canViewColumn"
                    :report-id="props.reportId"
                    :report-title="title"
                    :document-bindings="report?.documentBindings ?? []"
                    enable-parent-row-documents
                  />
                </td>
              </tr>
            </template>
          </v-data-table-server>

            <ReportingSummaryFooter
              v-if="reportingSummaryShowFooter(summaryConfig)"
              :config="summaryConfig"
              :values="summaryValues"
              :loading="summaryLoading"
            />
          </template>
        </v-card-text>
      </v-card>
    </template>
  </div>
</template>

<style scoped>
.reporting-balance-table :deep(thead th) {
  background: rgba(var(--v-theme-primary), 0.06);
  font-size: 0.75rem;
  font-weight: 600;
  letter-spacing: 0.02em;
  white-space: nowrap;
}

.reporting-balance-table :deep(tbody tr:hover) {
  background: rgba(var(--v-theme-primary), 0.04);
}

.reporting-balance-table :deep(.v-data-table-footer) {
  border-top: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}

.reporting-balance-number {
  font-variant-numeric: tabular-nums;
}
</style>
