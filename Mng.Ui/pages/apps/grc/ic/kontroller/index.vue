<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcAdvancedSearch from '@/components/apps/grc/GrcAdvancedSearch.vue';
import GrcHeaderFilter from '@/components/apps/grc/GrcHeaderFilter.vue';
import GrcKontrolDialog from '@/components/apps/grc/GrcKontrolDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcCanDeleteKontrol,
  grcCanWriteKontrol,
  grcDeleteKontrolKaydi,
  grcDurumLabel,
  grcId,
  grcList,
  grcPeople,
  grcPersonName,
  grcSeviyeLabel,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';
import type { AfFilterColumn, AfListFilter } from '@/utils/afListFilters';
import { grcMatchFilters } from '@/utils/grcListFilters';

definePageMeta({ layout: 'default' });

type KontrolRow = {
  id: string;
  kod: string;
  ad: string;
  surecId: string;
  surec: string;
  turId: string;
  tur: string;
  siklikId: string;
  siklik: string;
  seviye: string;
  seviyeLabel: string;
  sahipId: string;
  sahip: string;
  durum: string;
  durumLabel: string;
  raw: GrcRow;
};

type HeaderKey = 'kod' | 'ad' | 'surecId' | 'turId' | 'siklikId' | 'seviye' | 'sahipId' | 'durum';

const loading = ref(true);
const errorText = ref('');
const rows = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const turler = ref<GrcRow[]>([]);
const sikliklar = ref<GrcRow[]>([]);
const people = ref<{ id: string; title: string }[]>([]);
const search = ref('');
const headerFilters = ref<Record<HeaderKey, string>>({
  kod: '',
  ad: '',
  surecId: '',
  turId: '',
  siklikId: '',
  seviye: '',
  sahipId: '',
  durum: '',
});
const advancedFilters = ref<AfListFilter[]>([]);
const advancedRef = ref<{ clearAll: () => void } | null>(null);
const dialogOpen = ref(false);
const editing = ref<GrcRow | null>(null);
const deleteOpen = ref(false);
const deleting = ref<KontrolRow | null>(null);
const savingDelete = ref(false);
const sortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([{ key: 'kod', order: 'asc' }]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Kontroller', disabled: true, href: '#' },
];

const headers = [
  { title: 'Kod', key: 'kod', sortable: true },
  { title: 'Ad', key: 'ad', sortable: true },
  { title: 'Süreç', key: 'surec', sortable: true },
  { title: 'Tür', key: 'tur', sortable: true },
  { title: 'Sıklık', key: 'siklik', sortable: true },
  { title: 'Seviye', key: 'seviyeLabel', sortable: true },
  { title: 'Sahip', key: 'sahip', sortable: true },
  { title: 'Durum', key: 'durumLabel', sortable: true },
  { title: 'İşlemler', key: 'actions', sortable: false, align: 'end' as const },
];

const headerMeta: Record<string, { field: HeaderKey; kind: 'text' | 'select' | 'relation' | 'person'; label: string }> = {
  kod: { field: 'kod', kind: 'text', label: 'Kod' },
  ad: { field: 'ad', kind: 'text', label: 'Ad' },
  surec: { field: 'surecId', kind: 'relation', label: 'Süreç' },
  tur: { field: 'turId', kind: 'relation', label: 'Tür' },
  siklik: { field: 'siklikId', kind: 'relation', label: 'Sıklık' },
  seviyeLabel: { field: 'seviye', kind: 'select', label: 'Seviye' },
  sahip: { field: 'sahipId', kind: 'person', label: 'Sahip' },
  durumLabel: { field: 'durum', kind: 'select', label: 'Durum' },
};

const seviyeItems = [
  { value: 'birinci', title: 'Birinci seviye' },
  { value: 'ikinci', title: 'İkinci seviye' },
];
const durumItems = [
  { value: 'taslak', title: 'Taslak' },
  { value: 'yayinda', title: 'Yayında' },
  { value: 'arsiv', title: 'Arşiv' },
];

const canWrite = computed(() => grcCanWriteKontrol());
const canDelete = computed(() => grcCanDeleteKontrol());

function lookupItems(source: GrcRow[]) {
  return source
    .map((row) => ({ value: grcId(row), title: String(row.ad || row.kod || '') }))
    .filter((row) => row.value);
}

const surecItems = computed(() => lookupItems(surecler.value));
const turItems = computed(() => lookupItems(turler.value));
const siklikItems = computed(() => lookupItems(sikliklar.value));
const personItems = computed(() => people.value.map((person) => ({ value: person.id, title: person.title })));

const filterColumns = computed<AfFilterColumn[]>(() => [
  { key: 'kod', label: 'Kod', kind: 'text' },
  { key: 'ad', label: 'Ad', kind: 'text' },
  { key: 'surecId', label: 'Süreç', kind: 'relation' },
  { key: 'turId', label: 'Tür', kind: 'relation' },
  { key: 'siklikId', label: 'Sıklık', kind: 'relation' },
  { key: 'seviye', label: 'Seviye', kind: 'select', selectItems: seviyeItems },
  { key: 'sahipId', label: 'Sahip', kind: 'person' },
  { key: 'durum', label: 'Durum', kind: 'select', selectItems: durumItems },
]);

const relationOptions = computed(() => ({
  surecId: surecItems.value,
  turId: turItems.value,
  siklikId: siklikItems.value,
}));

function headerItems(field: HeaderKey) {
  if (field === 'surecId') return surecItems.value;
  if (field === 'turId') return turItems.value;
  if (field === 'siklikId') return siklikItems.value;
  if (field === 'seviye') return seviyeItems;
  if (field === 'durum') return durumItems;
  if (field === 'sahipId') return personItems.value;
  return [];
}

const tableRows = computed<KontrolRow[]>(() =>
  rows.value.map((row) => ({
    id: grcId(row),
    kod: String(row.kod || ''),
    ad: String(row.ad || ''),
    surecId: grcId(row.surecId),
    surec: grcText(row.surecId) || '—',
    turId: grcId(row.turId),
    tur: grcText(row.turId) || '—',
    siklikId: grcId(row.siklikId),
    siklik: grcText(row.siklikId) || '—',
    seviye: String(row.seviye || ''),
    seviyeLabel: grcSeviyeLabel(row.seviye),
    sahipId: grcId(row.sahipId),
    sahip: grcPersonName(row.sahipId),
    durum: String(row.durum || ''),
    durumLabel: grcDurumLabel(row.durum),
    raw: row,
  })),
);

function rowValues(row: KontrolRow): Record<string, unknown> {
  return {
    kod: row.kod,
    ad: row.ad,
    surecId: row.surecId,
    turId: row.turId,
    siklikId: row.siklikId,
    seviye: row.seviye,
    sahipId: row.sahipId,
    durum: row.durum,
  };
}

const headerFilterList = computed<AfListFilter[]>(() =>
  (Object.entries(headerFilters.value) as [HeaderKey, string][])
    .filter(([, value]) => Boolean(value))
    .map(([field, value]) => ({
      field,
      operator: field === 'kod' || field === 'ad' ? 'contains' : 'eq',
      value,
    })),
);

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  return tableRows.value.filter((row) => {
    if (!grcMatchFilters(rowValues(row), headerFilterList.value)) return false;
    if (!grcMatchFilters(rowValues(row), advancedFilters.value)) return false;
    if (!q) return true;
    const haystack = `${row.kod} ${row.ad} ${row.surec} ${row.tur} ${row.siklik} ${row.sahip} ${row.seviyeLabel} ${row.durumLabel}`.toLocaleLowerCase('tr');
    return haystack.includes(q);
  });
});

const hasFilters = computed(() =>
  Boolean(search.value.trim())
  || headerFilterList.value.length > 0
  || advancedFilters.value.length > 0,
);

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [kontrolRows, surecRows, turRows, siklikRows, personRows] = await Promise.all([
      grcList('grc_kontroller', 'skip=0&limit=500&expand=true&sort=kod'),
      grcList('grc_surecler', 'skip=0&limit=500&expand=false&sort=kod'),
      grcList('grc_kontrol_turleri', 'skip=0&limit=100&expand=false&sort=sira'),
      grcList('grc_kontrol_sikliklari', 'skip=0&limit=100&expand=false&sort=sira'),
      grcPeople(),
    ]);
    rows.value = kontrolRows;
    surecler.value = surecRows;
    turler.value = turRows;
    sikliklar.value = siklikRows;
    people.value = personRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kontroller yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCreate() {
  editing.value = null;
  dialogOpen.value = true;
}

function openEdit(row: KontrolRow) {
  editing.value = row.raw;
  dialogOpen.value = true;
}

function openCard(row: KontrolRow) {
  void navigateTo(`/apps/grc/ic/kontroller/${row.id}`);
}

function askDelete(row: KontrolRow) {
  deleting.value = row;
  deleteOpen.value = true;
}

async function confirmDelete() {
  if (!deleting.value) return;
  savingDelete.value = true;
  errorText.value = '';
  try {
    await grcDeleteKontrolKaydi(deleting.value.id);
    deleteOpen.value = false;
    deleting.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kontrol silinemedi.';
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
    surecId: '',
    turId: '',
    siklikId: '',
    seviye: '',
    sahipId: '',
    durum: '',
  };
  advancedRef.value?.clearAll();
  advancedFilters.value = [];
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function sortedListed(): KontrolRow[] {
  const items = [...listed.value];
  const sort = sortBy.value[0];
  if (!sort?.key) return items;
  const direction = sort.order === 'desc' ? -1 : 1;
  items.sort((left, right) => {
    const a = String((left as Record<string, unknown>)[sort.key] ?? '');
    const b = String((right as Record<string, unknown>)[sort.key] ?? '');
    return a.localeCompare(b, 'tr', { sensitivity: 'base' }) * direction;
  });
  return items;
}

function downloadCsv() {
  const header = ['Kod', 'Ad', 'Süreç', 'Tür', 'Sıklık', 'Seviye', 'Sahip', 'Durum'];
  const lines = [header.join(';')];
  for (const row of sortedListed()) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.ad),
      csvCell(row.surec),
      csvCell(row.tur),
      csvCell(row.siklik),
      csvCell(row.seviyeLabel),
      csvCell(row.sahip),
      csvCell(row.durumLabel),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-kontroller.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Kontroller" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Kontrol bir sürece bağlıdır. Kartta uygulama, değerlendirme ve risk ilişkisi önerisi alınabilir.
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
      <v-spacer />
      <v-btn variant="outlined" :loading="loading" @click="load">Yenile</v-btn>
      <v-btn variant="tonal" :disabled="loading || listed.length === 0" @click="downloadCsv">CSV indir</v-btn>
      <v-btn v-if="canWrite" color="primary" @click="openCreate">Yeni kontrol</v-btn>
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
          :headers="headers"
          :items="listed"
          :loading="loading"
          item-value="id"
          density="comfortable"
          class="grc-data-table"
          :items-per-page="10"
          :items-per-page-options="[10, 20, 50, 100]"
          v-model:sort-by="sortBy"
          @click:row="(_event: unknown, payload: { item: KontrolRow }) => openCard(payload.item)"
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
            <div class="text-medium-emphasis py-4">Bu filtrede kontrol yok.</div>
          </template>
        </v-data-table>
      </v-locale-provider>
    </v-card>

    <GrcKontrolDialog
      v-model="dialogOpen"
      :record="editing"
      :surecler="surecler"
      :turler="turler"
      :sikliklar="sikliklar"
      @saved="load"
    />

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Kontrolü sil</v-card-title>
        <v-card-text>
          {{ deleting?.kod }} {{ deleting?.ad }} kaydı silinecek. Bulgu, risk veya akış bağlıysa silinmez.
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
