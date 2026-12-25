<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import DiResourceTree from '@/components/apps/document-intelligence/DiResourceTree.vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { usePanelErrorNotify } from '@/composables/useApiErrorNotify';
import {
  diContentSearch,
  diGetBootstrap,
  diGetById,
  diGetChildren,
  diGetRecent,
  diGetTreeChildren,
  type DiContentSearchHit,
} from '@/services/documentIntelligenceService';
import {
  DI_RESOURCE_TYPE,
  type DiResource,
  type DiTreeNode,
} from '@/types/apps/documentIntelligence';
import { diPageResourceIcon, diPageResourceLabel } from '@/utils/diPageResource';

const SEARCH_MIN = 3;
const PICKER_PAGE_SIZE = 10;

const props = withDefaults(
  defineProps<{
    modelValue: boolean;
    /** Yalnızca markdown seçilebilir (varsayılan: markdown + dosya). */
    markdownOnly?: boolean;
    excludeResourceIds?: string[];
    /** Verilirse ağaç ve arama bu klasörün altında kalır. */
    rootFolderId?: string | null;
    title?: string | null;
    hint?: string | null;
    confirmLabel?: string | null;
    rootLabel?: string | null;
    /** Yalnızca indexStatus done kayıtlar seçilebilir. */
    indexedOnly?: boolean;
    /** Birden fazla belge seçilir; pencere onaylanana kadar açık kalır. */
    multiple?: boolean;
    /** Seçili klasöre dosya yükleme düğmesi. Yükleme çağırana aittir. */
    allowUpload?: boolean;
    uploading?: boolean;
    uploadLabel?: string | null;
    maxSelection?: number;
    initialSelection?: DiResource[];
    /** Onay, seçili klasörü döndürür. Dosya listesi gizlenir. */
    pickFolder?: boolean;
  }>(),
  {
    markdownOnly: false,
    excludeResourceIds: () => [],
    rootFolderId: null,
    title: null,
    hint: null,
    confirmLabel: null,
    rootLabel: null,
    indexedOnly: false,
    multiple: false,
    allowUpload: false,
    uploading: false,
    uploadLabel: null,
    maxSelection: 4,
    initialSelection: () => [],
    pickFolder: false,
  }
);

const emit = defineEmits<{
  'update:modelValue': [boolean];
  pick: [DiResource];
  'pick-many': [DiResource[]];
  upload: [payload: { folderId: string; file: File }];
}>();

const { t } = useAppI18n();
const panelError = usePanelErrorNotify('errors.dg.generic');

const open = computed({
  get: () => props.modelValue,
  set: (v: boolean) => emit('update:modelValue', v),
});

const selectedFolderId = ref<string | null>(null);
const pickedFolder = ref<DiResource | null>(null);
const tree = ref<DiTreeNode[]>([]);
const children = ref<DiResource[]>([]);
const treeLoading = ref(false);
const childrenLoading = ref(false);
const errorLocal = ref<string | null>(null);
const selectedResource = ref<DiResource | null>(null);
const selectedResources = ref<DiResource[]>([]);
const uploadInput = ref<HTMLInputElement | null>(null);
const searchQuery = ref('');
const searchLoading = ref(false);
const searchHits = ref<DiContentSearchHit[]>([]);
const searchCapped = ref(false);
const recentPages = ref<DiResource[]>([]);
const listPage = ref(1);
const listPageSize = ref(PICKER_PAGE_SIZE);

const excludedSet = computed(() => {
  const ids = new Set<string>();
  for (const id of props.excludeResourceIds ?? []) {
    const v = id?.trim().toLowerCase();
    if (v) ids.add(v);
  }
  return ids;
});

const dialogTitle = computed(
  () => props.title || t('documentIntelligence.internalLink.pickTitle'),
);
const dialogHint = computed(
  () => props.hint || t('documentIntelligence.internalLink.pickHint'),
);
const dialogConfirm = computed(
  () => props.confirmLabel || t('documentIntelligence.internalLink.pickConfirm'),
);
const treeRootLabel = computed(
  () => props.rootLabel || t('documentIntelligence.allDocuments'),
);

const scopedRootId = computed(() => props.rootFolderId?.trim() || '');
const searchText = computed(() => searchQuery.value.trim());
const searchActive = computed(() => searchText.value.length >= SEARCH_MIN);
const searchTooShort = computed(() => searchText.value.length > 0 && searchText.value.length < SEARCH_MIN);

function isUnderRoot(r: DiResource): boolean {
  const root = scopedRootId.value;
  if (!root) return true;
  if (r.id === root) return false;
  return r.parentId === root || (r.ancestorIds || []).includes(root);
}

function isPickable(r: DiResource): boolean {
  if (excludedSet.value.has(r.id.trim().toLowerCase())) return false;
  if (!isUnderRoot(r)) return false;
  if (props.indexedOnly && r.indexStatus !== 'done') return false;
  if (props.markdownOnly) return r.type === DI_RESOURCE_TYPE.markdown;
  return r.type === DI_RESOURCE_TYPE.markdown || r.type === DI_RESOURCE_TYPE.file;
}

function isChosen(id: string): boolean {
  return selectedResources.value.some((item) => item.id === id);
}

function rowActive(id: string): boolean {
  return props.multiple ? isChosen(id) : selectedResource.value?.id === id;
}

function rowDisabled(id: string): boolean {
  return props.multiple && selectedResources.value.length >= props.maxSelection && !isChosen(id);
}

const pickableChildren = computed(() => children.value.filter(isPickable));

const pickableSearchHits = computed(() =>
  searchHits.value.filter((hit) => isPickable(hit.resource)),
);

const listingItems = computed(() =>
  searchActive.value
    ? pickableSearchHits.value.map((hit) => hit.resource)
    : pickableChildren.value,
);

const listingTotal = computed(() => listingItems.value.length);

const listingPageCount = computed(() =>
  Math.max(1, Math.ceil(listingTotal.value / listPageSize.value) || 1),
);

const displayedResources = computed(() => {
  const skip = (listPage.value - 1) * listPageSize.value;
  return listingItems.value.slice(skip, skip + listPageSize.value);
});

const displayedSearchHits = computed(() => {
  if (!searchActive.value) return [];
  const skip = (listPage.value - 1) * listPageSize.value;
  return pickableSearchHits.value.slice(skip, skip + listPageSize.value);
});

const listingRangeLabel = computed(() => {
  if (!listingTotal.value) return '';
  const from = (listPage.value - 1) * listPageSize.value + 1;
  const to = Math.min(listPage.value * listPageSize.value, listingTotal.value);
  return t('documentIntelligence.childrenRange', { from, to, total: listingTotal.value });
});

const showListingFooter = computed(
  () => !props.pickFolder && listingTotal.value > listPageSize.value,
);

function resourceLabel(r: DiResource): string {
  return diPageResourceLabel(r);
}

function snippetText(hit: DiContentSearchHit): string {
  const raw = hit.snippets[0] || '';
  return raw.replaceAll('[[m]]', '').replaceAll('[[/m]]', '').trim();
}

function folderPath(hit: DiContentSearchHit): string {
  return hit.folders.map((folder) => folder.name).filter(Boolean).join(' / ');
}

function activeFolderId(folderId: string | null): string | null {
  return folderId || scopedRootId.value || null;
}

function resetListingPage() {
  listPage.value = 1;
}

async function loadRecent() {
  if (scopedRootId.value) {
    recentPages.value = [];
    return;
  }
  try {
    const res = await diGetRecent(8);
    recentPages.value = res.items.filter(isPickable);
  } catch {
    recentPages.value = [];
  }
}

async function runSearch() {
  const q = searchText.value;
  if (q.length < SEARCH_MIN) {
    searchHits.value = [];
    searchCapped.value = false;
    return;
  }
  searchLoading.value = true;
  errorLocal.value = null;
  try {
    const root = scopedRootId.value;
    const result = await diContentSearch({
      q,
      scope: root ? 'library' : 'all',
      scopeId: root || null,
      match: 'all',
      sort: 'relevance',
    });
    searchHits.value = result.items;
    searchCapped.value = result.capped;
    resetListingPage();
  } catch (e: unknown) {
    errorLocal.value = panelError(e, 'documentIntelligence.internalLink.searchError');
    searchHits.value = [];
    searchCapped.value = false;
  } finally {
    searchLoading.value = false;
  }
}

async function loadFolderChildren(parentId: string): Promise<DiTreeNode[]> {
  return diGetTreeChildren(parentId);
}

async function loadListing(folderId: string | null) {
  const listing = await diGetChildren(activeFolderId(folderId));
  children.value = listing.items;
  resetListingPage();
}

async function loadTree() {
  treeLoading.value = true;
  childrenLoading.value = true;
  errorLocal.value = null;
  try {
    const root = scopedRootId.value || null;
    const [boot, treeNodes] = await Promise.all([
      diGetBootstrap(root),
      root ? diGetTreeChildren(root) : Promise.resolve([] as DiTreeNode[]),
    ]);
    tree.value = root
      ? treeNodes
      : boot.treeRoots.length
        ? boot.treeRoots
        : boot.tree;
    selectedFolderId.value = root;
    pickedFolder.value = root ? boot.selectedFolder : null;
    selectedResource.value = null;
    await loadListing(root);
  } catch (e: unknown) {
    errorLocal.value = panelError(e, 'documentIntelligence.internalLink.loadTreeError');
    children.value = [];
  } finally {
    treeLoading.value = false;
    childrenLoading.value = false;
  }
}

async function selectFolder(folderId: string | null) {
  selectedFolderId.value = folderId;
  selectedResource.value = null;
  searchQuery.value = '';
  searchHits.value = [];
  searchCapped.value = false;
  childrenLoading.value = true;
  errorLocal.value = null;
  try {
    await loadListing(folderId);
    if (!folderId) pickedFolder.value = null;
    else pickedFolder.value = await diGetById(folderId);
  } catch (e: unknown) {
    errorLocal.value = panelError(e, 'documentIntelligence.internalLink.loadTreeError');
    children.value = [];
  } finally {
    childrenLoading.value = false;
  }
}

function toggleResource(resource: DiResource) {
  if (!props.multiple) {
    selectedResource.value = resource;
    return;
  }
  if (isChosen(resource.id)) {
    selectedResources.value = selectedResources.value.filter((item) => item.id !== resource.id);
    return;
  }
  if (selectedResources.value.length >= props.maxSelection) return;
  selectedResources.value = [...selectedResources.value, resource];
}

function pickRecent(r: DiResource) {
  if (props.multiple) {
    toggleResource(r);
    return;
  }
  emit('pick', r);
  open.value = false;
}

function onUploadPick(event: Event) {
  const input = event.target as HTMLInputElement;
  const file = input.files?.[0];
  input.value = '';
  const folderId = activeFolderId(selectedFolderId.value);
  if (!file || !folderId) return;
  emit('upload', { folderId, file });
}

function confirmPick() {
  if (props.pickFolder) {
    if (!pickedFolder.value?.id) return;
    emit('pick', pickedFolder.value);
    open.value = false;
    return;
  }
  if (props.multiple) {
    if (!selectedResources.value.length) return;
    emit('pick-many', selectedResources.value.slice(0, props.maxSelection));
    open.value = false;
    return;
  }
  const r = selectedResource.value;
  if (!r) return;
  emit('pick', r);
  open.value = false;
}

function onRowDblClick(resource: DiResource) {
  if (props.multiple) return;
  selectedResource.value = resource;
  confirmPick();
}

function onListPageChange(page: number) {
  listPage.value = page;
}

let searchDebounce: ReturnType<typeof setTimeout> | null = null;
watch(searchQuery, () => {
  if (searchDebounce) clearTimeout(searchDebounce);
  searchDebounce = setTimeout(() => {
    resetListingPage();
    void runSearch();
  }, 300);
});

watch(listingPageCount, (count) => {
  if (listPage.value > count) listPage.value = count;
});

watch(open, (v) => {
  if (!v) {
    selectedResource.value = null;
    selectedResources.value = [];
    pickedFolder.value = null;
    errorLocal.value = null;
    searchQuery.value = '';
    searchHits.value = [];
    searchCapped.value = false;
    resetListingPage();
    return;
  }
  if (props.multiple) {
    selectedResources.value = (props.initialSelection ?? [])
      .filter((item) => !props.indexedOnly || item.indexStatus === 'done')
      .filter((item) => !excludedSet.value.has(item.id.trim().toLowerCase()))
      .slice(0, props.maxSelection);
  }
  void loadTree();
  void loadRecent();
});
</script>

<template>
  <v-dialog v-model="open" max-width="720" scrollable>
    <v-card rounded="lg">
      <v-card-title class="text-h6 font-weight-bold">
        {{ dialogTitle }}
      </v-card-title>
      <v-card-subtitle class="text-wrap pb-2">
        {{ dialogHint }}
      </v-card-subtitle>
      <v-divider />
      <v-card-text class="pa-4">
        <v-text-field
          v-if="!pickFolder"
          v-model="searchQuery"
          :label="t('documentIntelligence.internalLink.searchLabel')"
          :placeholder="t('documentIntelligence.internalLink.searchPlaceholder')"
          variant="outlined"
          density="compact"
          hide-details
          clearable
          prepend-inner-icon="mdi-magnify"
          class="mb-3"
        />
        <div v-if="searchTooShort" class="text-caption text-medium-emphasis mb-3">
          {{ t('documentIntelligence.internalLink.searchMin') }}
        </div>

        <div v-if="multiple" class="text-caption text-medium-emphasis mb-2">
          {{ t('documentIntelligence.internalLink.selectionCount', { count: selectedResources.length, max: maxSelection }) }}
        </div>
        <div v-if="multiple && selectedResources.length" class="d-flex flex-wrap ga-2 mb-3">
          <v-chip
            v-for="picked in selectedResources"
            :key="picked.id"
            closable
            size="small"
            @click:close="toggleResource(picked)"
          >
            {{ resourceLabel(picked) }}
          </v-chip>
        </div>

        <div v-if="!pickFolder && !searchText && recentPages.length" class="mb-3">
          <div class="text-caption text-medium-emphasis mb-2">
            {{ t('documentIntelligence.internalLink.recentPages') }}
          </div>
          <div class="d-flex flex-wrap ga-2">
            <v-chip
              v-for="r in recentPages"
              :key="r.id"
              size="small"
              variant="tonal"
              prepend-icon="mdi-book-open-page-variant-outline"
              @click="pickRecent(r)"
            >
              {{ resourceLabel(r) }}
            </v-chip>
          </div>
        </div>

        <v-alert v-if="errorLocal" type="error" variant="tonal" density="compact" class="mb-3 rounded-lg">
          {{ errorLocal }}
        </v-alert>

        <div v-if="searchActive" class="flex-grow-1">
          <v-progress-linear v-if="searchLoading" indeterminate color="primary" class="mb-2" />
          <div v-if="searchCapped" class="text-caption text-medium-emphasis mb-2">
            {{ t('documentIntelligence.internalLink.searchCapped') }}
          </div>
          <div v-if="!searchLoading && !displayedResources.length" class="text-body-2 text-medium-emphasis py-4">
            {{ indexedOnly ? t('documentIntelligence.internalLink.indexedEmpty') : t('documentIntelligence.internalLink.searchEmpty') }}
          </div>
          <v-list v-else density="compact" class="py-0 di-pick-list">
            <v-list-item
              v-for="hit in displayedSearchHits"
              :key="hit.resource.id"
              :active="rowActive(hit.resource.id)"
              :disabled="rowDisabled(hit.resource.id)"
              rounded="lg"
              @click="toggleResource(hit.resource)"
              @dblclick="onRowDblClick(hit.resource)"
            >
              <template #prepend>
                <v-icon :icon="diPageResourceIcon(hit.resource)" size="20" />
              </template>
              <v-list-item-title>{{ resourceLabel(hit.resource) }}</v-list-item-title>
              <v-list-item-subtitle v-if="folderPath(hit) || snippetText(hit)" class="text-caption">
                <span v-if="folderPath(hit)">{{ folderPath(hit) }}</span>
                <span v-if="folderPath(hit) && snippetText(hit)"> · </span>
                <span v-if="snippetText(hit)">{{ snippetText(hit) }}</span>
              </v-list-item-subtitle>
            </v-list-item>
          </v-list>
        </div>

        <div v-else class="d-flex ga-3 di-pick-layout">
          <div class="di-pick-tree flex-shrink-0">
            <v-progress-linear v-if="treeLoading" indeterminate color="primary" class="mb-2" />
            <DiResourceTree
              :nodes="tree"
              expand-labels
              :selected-id="selectedFolderId === scopedRootId ? null : selectedFolderId"
              :root-label="treeRootLabel"
              :empty-label="t('documentIntelligence.noFolders')"
              :load-children="loadFolderChildren"
              @select="selectFolder"
            />
          </div>
          <div v-if="pickFolder" class="flex-grow-1">
            <p v-if="pickedFolder" class="text-body-2 mb-0">
              {{ pickedFolder.name }}
            </p>
            <p v-else class="text-body-2 text-medium-emphasis mb-0">
              {{ dialogHint }}
            </p>
          </div>
          <div v-else class="flex-grow-1">
            <v-progress-linear v-if="childrenLoading" indeterminate color="primary" class="mb-2" />
            <div v-if="!childrenLoading && !displayedResources.length" class="text-body-2 text-medium-emphasis py-4">
              {{ indexedOnly ? t('documentIntelligence.internalLink.indexedEmpty') : t('documentIntelligence.internalLink.noPickable') }}
            </div>
            <v-list v-else density="compact" class="py-0 di-pick-list">
              <v-list-item
                v-for="r in displayedResources"
                :key="r.id"
                :active="rowActive(r.id)"
                :disabled="rowDisabled(r.id)"
                rounded="lg"
                @click="toggleResource(r)"
                @dblclick="onRowDblClick(r)"
              >
                <template #prepend>
                  <v-icon
                    :icon="r.type === 'markdown' ? diPageResourceIcon(r) : 'mdi-file-outline'"
                    size="20"
                  />
                </template>
                <v-list-item-title>{{ resourceLabel(r) }}</v-list-item-title>
                <v-list-item-subtitle class="text-caption">{{ r.type }}</v-list-item-subtitle>
              </v-list-item>
            </v-list>
          </div>
        </div>

        <div
          v-if="showListingFooter"
          class="d-flex flex-column flex-sm-row align-center justify-space-between ga-2 mt-3"
        >
          <span class="text-caption text-medium-emphasis">{{ listingRangeLabel }}</span>
          <v-pagination
            :model-value="listPage"
            :length="listingPageCount"
            :total-visible="5"
            density="compact"
            @update:model-value="onListPageChange"
          />
        </div>
      </v-card-text>
      <v-divider />
      <v-card-actions class="pa-4">
        <input v-if="allowUpload" ref="uploadInput" type="file" class="d-none" @change="onUploadPick" />
        <v-btn
          v-if="allowUpload"
          variant="tonal"
          class="text-none"
          prepend-icon="mdi-upload"
          :loading="uploading"
          :disabled="uploading"
          @click="uploadInput?.click()"
        >
          {{ uploadLabel || t('documentIntelligence.upload') }}
        </v-btn>
        <v-spacer />
        <v-btn variant="text" class="text-none" @click="open = false">
          {{ t('documentIntelligence.cancel') }}
        </v-btn>
        <v-btn
          color="primary"
          variant="flat"
          class="text-none"
          :disabled="pickFolder ? !pickedFolder : multiple ? !selectedResources.length : !selectedResource"
          @click="confirmPick"
        >
          {{ dialogConfirm }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.di-pick-layout {
  min-height: 280px;
}
.di-pick-tree {
  width: 220px;
  max-height: 320px;
  overflow: auto;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 8px;
  padding: 8px;
}
.di-pick-list {
  max-height: 320px;
  overflow: auto;
}
</style>
