<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcAdvancedSearch from '@/components/apps/grc/GrcAdvancedSearch.vue';
import GrcHeaderFilter from '@/components/apps/grc/GrcHeaderFilter.vue';
import GrcSurecDialog from '@/components/apps/grc/GrcSurecDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcCanDeleteSurec,
  grcCanWriteSurec,
  grcDelete,
  grcDurumLabel,
  grcId,
  grcList,
  grcPeople,
  grcPersonName,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';
import type { AfFilterColumn, AfListFilter } from '@/utils/afListFilters';
import { grcMatchFilters } from '@/utils/grcListFilters';

definePageMeta({ layout: 'default' });

type SurecRow = {
  id: string;
  kod: string;
  ad: string;
  birim: string;
  sahipId: string;
  sahip: string;
  ustSurecId: string;
  ustSurec: string;
  durum: string;
  durumLabel: string;
  raw: GrcRow;
};

type HeaderKey = 'kod' | 'ad' | 'birim' | 'sahipId' | 'ustSurecId' | 'durum';
type ViewMode = 'liste' | 'agac';
type TreeRow = SurecRow & { depth: number; hasChildren: boolean; contextOnly: boolean };

const loading = ref(true);
const errorText = ref('');
const rows = ref<GrcRow[]>([]);
const people = ref<{ id: string; title: string }[]>([]);
const search = ref('');
const headerFilters = ref<Record<HeaderKey, string>>({
  kod: '',
  ad: '',
  birim: '',
  sahipId: '',
  ustSurecId: '',
  durum: '',
});
const advancedFilters = ref<AfListFilter[]>([]);
const advancedRef = ref<{ clearAll: () => void } | null>(null);
const dialogOpen = ref(false);
const editing = ref<GrcRow | null>(null);
const deleteOpen = ref(false);
const deleting = ref<SurecRow | null>(null);
const savingDelete = ref(false);
const sortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([{ key: 'kod', order: 'asc' }]);
const viewMode = ref<ViewMode>('liste');
const expandedIds = ref<string[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Süreçler', disabled: true, href: '#' },
];

const headers = [
  { title: 'Kod', key: 'kod', sortable: true },
  { title: 'Ad', key: 'ad', sortable: true },
  { title: 'Birim', key: 'birim', sortable: true },
  { title: 'Sahip', key: 'sahip', sortable: true },
  { title: 'Üst süreç', key: 'ustSurec', sortable: true },
  { title: 'Durum', key: 'durumLabel', sortable: true },
  { title: 'İşlemler', key: 'actions', sortable: false, align: 'end' as const },
];

const headerMeta: Record<string, { field: HeaderKey; kind: 'text' | 'select' | 'relation' | 'person'; label: string }> = {
  kod: { field: 'kod', kind: 'text', label: 'Kod' },
  ad: { field: 'ad', kind: 'text', label: 'Ad' },
  birim: { field: 'birim', kind: 'text', label: 'Birim' },
  sahip: { field: 'sahipId', kind: 'person', label: 'Sahip' },
  ustSurec: { field: 'ustSurecId', kind: 'relation', label: 'Üst süreç' },
  durumLabel: { field: 'durum', kind: 'select', label: 'Durum' },
};

const durumItems = [
  { value: 'taslak', title: 'Taslak' },
  { value: 'yayinda', title: 'Yayında' },
  { value: 'arsiv', title: 'Arşiv' },
];

const canWrite = computed(() => grcCanWriteSurec());
const canDelete = computed(() => grcCanDeleteSurec());

const surecItems = computed(() =>
  rows.value
    .map((row) => ({ value: grcId(row), title: String(row.ad || row.kod || '') }))
    .filter((row) => row.value),
);
const personItems = computed(() => people.value.map((person) => ({ value: person.id, title: person.title })));

const filterColumns = computed<AfFilterColumn[]>(() => [
  { key: 'kod', label: 'Kod', kind: 'text' },
  { key: 'ad', label: 'Ad', kind: 'text' },
  { key: 'birim', label: 'Birim', kind: 'text' },
  { key: 'sahipId', label: 'Sahip', kind: 'person' },
  { key: 'ustSurecId', label: 'Üst süreç', kind: 'relation' },
  { key: 'durum', label: 'Durum', kind: 'select', selectItems: durumItems },
]);

const relationOptions = computed(() => ({
  ustSurecId: surecItems.value,
}));

function headerItems(field: HeaderKey) {
  if (field === 'ustSurecId') return surecItems.value;
  if (field === 'durum') return durumItems;
  if (field === 'sahipId') return personItems.value;
  return [];
}

const tableRows = computed<SurecRow[]>(() =>
  rows.value.map((row) => ({
    id: grcId(row),
    kod: String(row.kod || ''),
    ad: String(row.ad || ''),
    birim: String(row.birim || '—'),
    sahipId: grcId(row.sahipId),
    sahip: grcPersonName(row.sahipId),
    ustSurecId: grcId(row.ustSurecId),
    ustSurec: grcText(row.ustSurecId) || '—',
    durum: String(row.durum || ''),
    durumLabel: grcDurumLabel(row.durum),
    raw: row,
  })),
);

function rowValues(row: SurecRow): Record<string, unknown> {
  return {
    kod: row.kod,
    ad: row.ad,
    birim: row.birim,
    sahipId: row.sahipId,
    ustSurecId: row.ustSurecId,
    durum: row.durum,
  };
}

const headerFilterList = computed<AfListFilter[]>(() =>
  (Object.entries(headerFilters.value) as [HeaderKey, string][])
    .filter(([, value]) => Boolean(value))
    .map(([field, value]) => ({
      field,
      operator: field === 'kod' || field === 'ad' || field === 'birim' ? 'contains' : 'eq',
      value,
    })),
);

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  return tableRows.value.filter((row) => {
    if (!grcMatchFilters(rowValues(row), headerFilterList.value)) return false;
    if (!grcMatchFilters(rowValues(row), advancedFilters.value)) return false;
    if (!q) return true;
    const haystack = `${row.kod} ${row.ad} ${row.birim} ${row.sahip} ${row.ustSurec} ${row.durumLabel}`.toLocaleLowerCase('tr');
    return haystack.includes(q);
  });
});

const hasFilters = computed(() =>
  Boolean(search.value.trim())
  || headerFilterList.value.length > 0
  || advancedFilters.value.length > 0,
);

const rowById = computed(() => new Map(tableRows.value.map((row) => [row.id, row])));

function compareRows(left: SurecRow, right: SurecRow): number {
  const sort = sortBy.value[0];
  const key = sort?.key || 'kod';
  const direction = sort?.order === 'desc' ? -1 : 1;
  const a = String((left as Record<string, unknown>)[key] ?? '');
  const b = String((right as Record<string, unknown>)[key] ?? '');
  return a.localeCompare(b, 'tr', { sensitivity: 'base' }) * direction;
}

function parentVisible(row: SurecRow, visible: Set<string>): boolean {
  if (!row.ustSurecId || !visible.has(row.ustSurecId)) return false;
  const seen = new Set<string>([row.id]);
  let current = row.ustSurecId;
  while (current) {
    if (seen.has(current)) return false;
    seen.add(current);
    current = rowById.value.get(current)?.ustSurecId || '';
  }
  return true;
}

const treeVisibleIds = computed(() => {
  if (!hasFilters.value) return new Set(tableRows.value.map((row) => row.id));
  const visible = new Set(listed.value.map((row) => row.id));
  for (const row of listed.value) {
    let parentId = row.ustSurecId;
    const seen = new Set<string>([row.id]);
    while (parentId && rowById.value.has(parentId) && !seen.has(parentId)) {
      seen.add(parentId);
      visible.add(parentId);
      parentId = rowById.value.get(parentId)?.ustSurecId || '';
    }
  }
  return visible;
});

const treeRows = computed<TreeRow[]>(() => {
  const visible = treeVisibleIds.value;
  const matched = new Set(listed.value.map((row) => row.id));
  const children = new Map<string, SurecRow[]>();
  const roots: SurecRow[] = [];
  for (const row of tableRows.value) {
    if (!visible.has(row.id)) continue;
    if (parentVisible(row, visible)) {
      const list = children.get(row.ustSurecId) || [];
      list.push(row);
      children.set(row.ustSurecId, list);
    } else {
      roots.push(row);
    }
  }
  roots.sort(compareRows);
  for (const list of children.values()) list.sort(compareRows);

  const expanded = new Set(expandedIds.value);
  const forceOpen = hasFilters.value;
  const out: TreeRow[] = [];
  const walk = (row: SurecRow, depth: number) => {
    const kids = children.get(row.id) || [];
    out.push({
      ...row,
      depth,
      hasChildren: kids.length > 0,
      contextOnly: hasFilters.value && !matched.has(row.id),
    });
    if (!kids.length) return;
    if (!forceOpen && !expanded.has(row.id)) return;
    for (const child of kids) walk(child, depth + 1);
  };
  for (const root of roots) walk(root, 0);
  return out;
});

function isExpanded(id: string): boolean {
  return hasFilters.value || expandedIds.value.includes(id);
}

function toggleExpand(id: string) {
  if (hasFilters.value) return;
  expandedIds.value = expandedIds.value.includes(id)
    ? expandedIds.value.filter((item) => item !== id)
    : [...expandedIds.value, id];
}

function expandAll() {
  expandedIds.value = tableRows.value
    .filter((row) => tableRows.value.some((child) => child.ustSurecId === row.id))
    .map((row) => row.id);
}

function collapseAll() {
  expandedIds.value = [];
}

function toggleTreeSort(key: string) {
  const current = sortBy.value[0];
  if (!current || current.key !== key) sortBy.value = [{ key, order: 'asc' }];
  else sortBy.value = [{ key, order: current.order === 'asc' ? 'desc' : 'asc' }];
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [surecRows, personRows] = await Promise.all([
      grcList('grc_surecler', 'skip=0&limit=500&expand=true&sort=kod'),
      grcPeople(),
    ]);
    rows.value = surecRows;
    people.value = personRows;
    expandAll();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreçler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCreate() {
  editing.value = null;
  dialogOpen.value = true;
}

function openEdit(row: SurecRow) {
  editing.value = row.raw;
  dialogOpen.value = true;
}

function openCard(row: SurecRow) {
  void navigateTo(`/apps/grc/ic/surecler/${row.id}`);
}

function askDelete(row: SurecRow) {
  deleting.value = row;
  deleteOpen.value = true;
}

async function confirmDelete() {
  if (!deleting.value) return;
  savingDelete.value = true;
  errorText.value = '';
  try {
    const controls = await grcList('grc_kontroller', 'skip=0&limit=500&expand=false');
    const linked = controls.filter((row) => grcId(row.surecId) === deleting.value?.id || String(row.surecId) === deleting.value?.id);
    if (linked.length) {
      throw new Error(`Bu sürece bağlı ${linked.length} kontrol var. Önce kontrolleri taşıyın veya silin.`);
    }
    await grcDelete('grc_surecler', deleting.value.id);
    deleteOpen.value = false;
    deleting.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreç silinemedi.';
  } finally {
    savingDelete.value = false;
  }
}

function setHeaderFilter(field: HeaderKey, value: string) {
  headerFilters.value = { ...headerFilters.value, [field]: value };
}

function clearFilters() {
  search.value = '';
  headerFilters.value = {
    kod: '',
    ad: '',
    birim: '',
    sahipId: '',
    ustSurecId: '',
    durum: '',
  };
  advancedRef.value?.clearAll();
  advancedFilters.value = [];
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function sortedListed(): SurecRow[] {
  return [...listed.value].sort(compareRows);
}

function downloadCsv() {
  const header = ['Kod', 'Ad', 'Birim', 'Sahip', 'Üst süreç', 'Durum'];
  const lines = [header.join(';')];
  for (const row of sortedListed()) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.ad),
      csvCell(row.birim),
      csvCell(row.sahip),
      csvCell(row.ustSurec),
      csvCell(row.durumLabel),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-surecler.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Süreçler" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Süreç kartında eksiklik raporu yazılabilir. Kontrol noktası önerisi alınabilir. Öneri denetim kanıtı değildir.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 align-center mb-3">
      <v-text-field
        v-model="search"
        label="Ara"
        density="compact"
        variant="outlined"
        hide-details
        clearable
        prepend-inner-icon="mdi-magnify"
        style="max-width: 260px"
      />
      <v-btn v-if="hasFilters" variant="text" @click="clearFilters">Filtreleri temizle</v-btn>
      <v-btn-toggle v-model="viewMode" mandatory density="compact" color="primary" variant="outlined">
        <v-btn value="liste">Liste</v-btn>
        <v-btn value="agac">Ağaç</v-btn>
      </v-btn-toggle>
      <v-btn v-if="viewMode === 'agac'" variant="text" @click="expandAll">Tümünü aç</v-btn>
      <v-btn v-if="viewMode === 'agac'" variant="text" @click="collapseAll">Tümünü kapat</v-btn>
      <v-spacer />
      <v-btn variant="outlined" :loading="loading" @click="load">Yenile</v-btn>
      <v-btn variant="tonal" :disabled="loading || listed.length === 0" @click="downloadCsv">CSV indir</v-btn>
      <v-btn v-if="canWrite" color="primary" @click="openCreate">Yeni süreç</v-btn>
    </div>
    <GrcAdvancedSearch
      ref="advancedRef"
      :columns="filterColumns"
      :relation-options-by-key="relationOptions"
      :person-options="personItems"
      @update:filters="advancedFilters = $event"
    />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <v-card variant="outlined" class="rounded-lg">
      <v-locale-provider locale="tr">
        <v-data-table
          v-if="viewMode === 'liste'"
          :headers="headers"
          :items="listed"
          :loading="loading"
          item-value="id"
          density="comfortable"
          class="grc-data-table"
          :items-per-page="10"
          :items-per-page-options="[10, 20, 50, 100]"
          v-model:sort-by="sortBy"
          @click:row="(_event: unknown, payload: { item: SurecRow }) => openCard(payload.item)"
        >
          <template v-for="header in headers.filter((item) => item.key !== 'actions')" :key="`header-${header.key}`" #[`header.${header.key}`]="{ column }">
            <div class="d-inline-flex align-center ga-1">
              <span>{{ column.title }}</span>
              <GrcHeaderFilter
                v-if="headerMeta[header.key]"
                :model-value="headerFilters[headerMeta[header.key].field]"
                :label="headerMeta[header.key].label"
                :kind="headerMeta[header.key].kind"
                :items="headerItems(headerMeta[header.key].field)"
                @update:model-value="setHeaderFilter(headerMeta[header.key].field, $event)"
              />
            </div>
          </template>
          <template #item.durumLabel="{ item }">
            <GrcToneChip :label="item.durumLabel" />
          </template>
          <template #item.actions="{ item }">
            <div class="d-flex justify-end ga-1" @click.stop>
              <v-btn icon size="small" variant="text" title="Görüntüle" @click="openCard(item)">
                <v-icon size="18">mdi-eye-outline</v-icon>
              </v-btn>
              <v-btn v-if="canWrite" icon size="small" variant="text" title="Düzenle" @click="openEdit(item)">
                <v-icon size="18">mdi-pencil-outline</v-icon>
              </v-btn>
              <v-btn v-if="canDelete" icon size="small" variant="text" color="error" title="Sil" @click="askDelete(item)">
                <v-icon size="18">mdi-delete-outline</v-icon>
              </v-btn>
            </div>
          </template>
          <template #no-data>
            <div class="text-medium-emphasis py-4">Bu filtrede süreç yok.</div>
          </template>
        </v-data-table>

        <v-table v-else density="comfortable" class="grc-data-table">
          <thead>
            <tr>
              <th v-for="header in headers" :key="header.key" :class="header.key === 'actions' ? 'text-end' : ''">
                <div class="d-inline-flex align-center ga-1">
                  <button
                    v-if="header.key !== 'actions'"
                    type="button"
                    class="grc-tree-sort"
                    @click="toggleTreeSort(header.key)"
                  >
                    {{ header.title }}
                    <v-icon v-if="sortBy[0]?.key === header.key" size="14">
                      {{ sortBy[0]?.order === 'desc' ? 'mdi-arrow-down' : 'mdi-arrow-up' }}
                    </v-icon>
                  </button>
                  <span v-else>{{ header.title }}</span>
                  <GrcHeaderFilter
                    v-if="headerMeta[header.key]"
                    :model-value="headerFilters[headerMeta[header.key].field]"
                    :label="headerMeta[header.key].label"
                    :kind="headerMeta[header.key].kind"
                    :items="headerItems(headerMeta[header.key].field)"
                    @update:model-value="setHeaderFilter(headerMeta[header.key].field, $event)"
                  />
                </div>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="loading">
              <td :colspan="headers.length" class="text-medium-emphasis py-4">Süreçler yükleniyor.</td>
            </tr>
            <tr v-else-if="treeRows.length === 0">
              <td :colspan="headers.length" class="text-medium-emphasis py-4">Bu filtrede süreç yok.</td>
            </tr>
            <tr
              v-for="item in treeRows"
              :key="item.id"
              class="grc-tree-row"
              :class="{ 'grc-tree-row--context': item.contextOnly }"
              @click="openCard(item)"
            >
              <td>
                <div class="d-flex align-center" :style="{ paddingLeft: `${item.depth * 20}px` }">
                  <v-btn
                    v-if="item.hasChildren"
                    icon
                    size="x-small"
                    variant="text"
                    :title="isExpanded(item.id) ? 'Alt süreçleri kapat' : 'Alt süreçleri aç'"
                    @click.stop="toggleExpand(item.id)"
                  >
                    <v-icon size="18">{{ isExpanded(item.id) ? 'mdi-chevron-down' : 'mdi-chevron-right' }}</v-icon>
                  </v-btn>
                  <span v-else class="grc-tree-spacer" />
                  <span>{{ item.kod }}</span>
                </div>
              </td>
              <td>{{ item.ad }}</td>
              <td>{{ item.birim }}</td>
              <td>{{ item.sahip }}</td>
              <td>{{ item.ustSurec }}</td>
              <td><GrcToneChip :label="item.durumLabel" /></td>
              <td class="text-end" @click.stop>
                <div class="d-flex justify-end ga-1">
                  <v-btn icon size="small" variant="text" title="Görüntüle" @click="openCard(item)">
                    <v-icon size="18">mdi-eye-outline</v-icon>
                  </v-btn>
                  <v-btn v-if="canWrite" icon size="small" variant="text" title="Düzenle" @click="openEdit(item)">
                    <v-icon size="18">mdi-pencil-outline</v-icon>
                  </v-btn>
                  <v-btn v-if="canDelete" icon size="small" variant="text" color="error" title="Sil" @click="askDelete(item)">
                    <v-icon size="18">mdi-delete-outline</v-icon>
                  </v-btn>
                </div>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-locale-provider>
    </v-card>

    <GrcSurecDialog
      v-model="dialogOpen"
      :record="editing"
      :surecler="rows"
      @saved="load"
    />

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Süreci sil</v-card-title>
        <v-card-text>
          {{ deleting?.kod }} {{ deleting?.ad }} kaydı silinecek. Bu işlem geri alınamaz.
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="deleteOpen = false">Vazgeç</v-btn>
          <v-btn color="error" :loading="savingDelete" @click="confirmDelete">Sil</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
