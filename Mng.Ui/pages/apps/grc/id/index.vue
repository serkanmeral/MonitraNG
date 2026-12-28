<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcAdvancedSearch from '@/components/apps/grc/GrcAdvancedSearch.vue';
import GrcHeaderFilter from '@/components/apps/grc/GrcHeaderFilter.vue';
import GrcIdBulguDialog from '@/components/apps/grc/GrcIdBulguDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { gidCanDeleteBulgu, gidCanManage } from '@/composables/useGrcId';
import {
  grcDeleteIdBulgu,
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

type FindingRow = {
  id: string;
  kod: string;
  ozet: string;
  grupId: string;
  grup: string;
  denetimId: string;
  denetim: string;
  riskSeviyeId: string;
  risk: string;
  durumId: string;
  durum: string;
  gecikmeli: string;
  gecikmeLabel: string;
  sahipId: string;
  sahip: string;
  surecId: string;
  surec: string;
  kontrolId: string;
  kontrol: string;
  raw: GrcRow;
};

type HeaderKey = 'kod' | 'ozet' | 'grupId' | 'denetimId' | 'riskSeviyeId' | 'durumId' | 'gecikmeli' | 'sahipId' | 'surecId' | 'kontrolId';

const loading = ref(true);
const errorText = ref('');
const rows = ref<GrcRow[]>([]);
const gruplar = ref<GrcRow[]>([]);
const riskler = ref<GrcRow[]>([]);
const denetimler = ref<GrcRow[]>([]);
const oneriler = ref<GrcRow[]>([]);
const riskAciklamalari = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const kontroller = ref<GrcRow[]>([]);
const durumlar = ref<GrcRow[]>([]);
const people = ref<{ id: string; title: string }[]>([]);
const search = ref('');
const headerFilters = ref<Record<HeaderKey, string>>({
  kod: '',
  ozet: '',
  grupId: '',
  denetimId: '',
  riskSeviyeId: '',
  durumId: '',
  gecikmeli: '',
  sahipId: '',
  surecId: '',
  kontrolId: '',
});
const advancedFilters = ref<AfListFilter[]>([]);
const advancedRef = ref<{ clearAll: () => void } | null>(null);
const dialogOpen = ref(false);
const editing = ref<GrcRow | null>(null);
const deleteOpen = ref(false);
const deleting = ref<FindingRow | null>(null);
const savingDelete = ref(false);
const sortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([{ key: 'kod', order: 'desc' }]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulguları', disabled: true, href: '#' },
];

const headers = [
  { title: 'Kod', key: 'kod', sortable: true },
  { title: 'Özet', key: 'ozet', sortable: true },
  { title: 'Grup', key: 'grup', sortable: true },
  { title: 'Denetim', key: 'denetim', sortable: true },
  { title: 'Risk', key: 'risk', sortable: true },
  { title: 'Durum', key: 'durum', sortable: true },
  { title: 'Gecikme', key: 'gecikmeLabel', sortable: true },
  { title: 'Sahip', key: 'sahip', sortable: true },
  { title: 'Süreç', key: 'surec', sortable: true },
  { title: 'Kontrol', key: 'kontrol', sortable: true },
  { title: 'İşlemler', key: 'actions', sortable: false, align: 'end' as const },
];

const headerMeta: Record<string, { field: HeaderKey; kind: 'text' | 'select' | 'relation' | 'person'; label: string }> = {
  kod: { field: 'kod', kind: 'text', label: 'Kod' },
  ozet: { field: 'ozet', kind: 'text', label: 'Özet' },
  grup: { field: 'grupId', kind: 'relation', label: 'Grup' },
  denetim: { field: 'denetimId', kind: 'relation', label: 'Denetim' },
  risk: { field: 'riskSeviyeId', kind: 'relation', label: 'Risk' },
  durum: { field: 'durumId', kind: 'relation', label: 'Durum' },
  gecikmeLabel: { field: 'gecikmeli', kind: 'select', label: 'Gecikme' },
  sahip: { field: 'sahipId', kind: 'person', label: 'Sahip' },
  surec: { field: 'surecId', kind: 'relation', label: 'Süreç' },
  kontrol: { field: 'kontrolId', kind: 'relation', label: 'Kontrol' },
};

const gecikmeItems = [
  { value: 'evet', title: 'Gecikmeli' },
  { value: 'hayir', title: 'Gecikme yok' },
];

const canWrite = computed(() => gidCanManage());
const canDelete = computed(() => gidCanDeleteBulgu());

function lookupItems(source: GrcRow[]) {
  return source
    .map((row) => ({ value: grcId(row), title: String(row.ad || row.kod || '') }))
    .filter((row) => row.value);
}

const grupItems = computed(() => lookupItems(gruplar.value));
const denetimItems = computed(() => lookupItems(denetimler.value));
const riskItems = computed(() => lookupItems(riskler.value));
const durumItems = computed(() => lookupItems(durumlar.value));
const surecItems = computed(() => lookupItems(surecler.value));
const kontrolItems = computed(() =>
  kontroller.value
    .map((row) => ({ value: grcId(row), title: `${row.kod || ''} ${row.ad || ''}`.trim() }))
    .filter((row) => row.value),
);
const personItems = computed(() => people.value.map((person) => ({ value: person.id, title: person.title })));

const filterColumns = computed<AfFilterColumn[]>(() => [
  { key: 'kod', label: 'Kod', kind: 'text' },
  { key: 'ozet', label: 'Özet', kind: 'text' },
  { key: 'grupId', label: 'Grup', kind: 'relation' },
  { key: 'denetimId', label: 'Denetim', kind: 'relation' },
  { key: 'riskSeviyeId', label: 'Risk', kind: 'relation' },
  { key: 'durumId', label: 'Durum', kind: 'relation' },
  { key: 'gecikmeli', label: 'Gecikme', kind: 'select', selectItems: gecikmeItems },
  { key: 'sahipId', label: 'Sahip', kind: 'person' },
  { key: 'surecId', label: 'Süreç', kind: 'relation' },
  { key: 'kontrolId', label: 'Kontrol', kind: 'relation' },
]);

const relationOptions = computed(() => ({
  grupId: grupItems.value,
  denetimId: denetimItems.value,
  riskSeviyeId: riskItems.value,
  durumId: durumItems.value,
  surecId: surecItems.value,
  kontrolId: kontrolItems.value,
}));

function headerItems(field: HeaderKey) {
  if (field === 'grupId') return grupItems.value;
  if (field === 'denetimId') return denetimItems.value;
  if (field === 'riskSeviyeId') return riskItems.value;
  if (field === 'durumId') return durumItems.value;
  if (field === 'gecikmeli') return gecikmeItems;
  if (field === 'sahipId') return personItems.value;
  if (field === 'surecId') return surecItems.value;
  if (field === 'kontrolId') return kontrolItems.value;
  return [];
}

const tableRows = computed<FindingRow[]>(() =>
  rows.value.map((row) => ({
    id: grcId(row),
    kod: String(row.kod || ''),
    ozet: String(row.ozet || ''),
    grupId: grcId(row.grupId),
    grup: grcText(row.grupId) || '—',
    denetimId: grcId(row.denetimId),
    denetim: grcText(row.denetimId) || '—',
    riskSeviyeId: grcId(row.riskSeviyeId),
    risk: grcText(row.riskSeviyeId) || '—',
    durumId: grcId(row.durumId),
    durum: grcText(row.durumId) || '—',
    gecikmeli: row.gecikmeli ? 'evet' : 'hayir',
    gecikmeLabel: row.gecikmeli ? 'Gecikmeli' : '—',
    sahipId: grcId(row.sahipId),
    sahip: grcPersonName(row.sahipId),
    surecId: grcId(row.surecId),
    surec: grcText(row.surecId) || '—',
    kontrolId: grcId(row.kontrolId),
    kontrol: grcText(row.kontrolId) || '—',
    raw: row,
  })),
);

function rowValues(row: FindingRow): Record<string, unknown> {
  return {
    kod: row.kod,
    ozet: row.ozet,
    grupId: row.grupId,
    denetimId: row.denetimId,
    riskSeviyeId: row.riskSeviyeId,
    durumId: row.durumId,
    gecikmeli: row.gecikmeli,
    sahipId: row.sahipId,
    surecId: row.surecId,
    kontrolId: row.kontrolId,
  };
}

const headerFilterList = computed<AfListFilter[]>(() =>
  (Object.entries(headerFilters.value) as [HeaderKey, string][])
    .filter(([, value]) => Boolean(value))
    .map(([field, value]) => ({
      field,
      operator: field === 'kod' || field === 'ozet' ? 'contains' : 'eq',
      value,
    })),
);

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  return tableRows.value.filter((row) => {
    if (!grcMatchFilters(rowValues(row), headerFilterList.value)) return false;
    if (!grcMatchFilters(rowValues(row), advancedFilters.value)) return false;
    if (!q) return true;
    const haystack = `${row.kod} ${row.ozet} ${row.grup} ${row.denetim} ${row.risk} ${row.durum} ${row.sahip} ${row.surec} ${row.kontrol}`.toLocaleLowerCase('tr');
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
    const [findingRows, grupRows, riskRows, denetimRows, oneriRows, aciklamaRows, surecRows, kontrolRows, durumRows, personRows] = await Promise.all([
      grcList('grc_id_bulgular', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_id_bulgu_gruplari'),
      grcList('grc_id_risk_seviyeleri'),
      grcList('grc_id_denetimler'),
      grcList('grc_id_oneriler'),
      grcList('grc_id_risk_aciklamalari'),
      grcList('grc_surecler', 'skip=0&limit=500&expand=false&sort=kod'),
      grcList('grc_kontroller', 'skip=0&limit=500&expand=false&sort=kod'),
      grcList('grc_id_bulgu_durumlari'),
      grcPeople(),
    ]);
    rows.value = findingRows;
    gruplar.value = grupRows;
    riskler.value = riskRows;
    denetimler.value = denetimRows;
    oneriler.value = oneriRows;
    riskAciklamalari.value = aciklamaRows;
    surecler.value = surecRows;
    kontroller.value = kontrolRows;
    durumlar.value = durumRows;
    people.value = personRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgular yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCreate() {
  editing.value = null;
  dialogOpen.value = true;
}

function openEdit(row: FindingRow) {
  editing.value = row.raw;
  dialogOpen.value = true;
}

function openCard(row: FindingRow) {
  void navigateTo(`/apps/grc/id/${row.id}`);
}

function askDelete(row: FindingRow) {
  deleting.value = row;
  deleteOpen.value = true;
}

async function confirmDelete() {
  if (!deleting.value) return;
  savingDelete.value = true;
  errorText.value = '';
  try {
    await grcDeleteIdBulgu(deleting.value.id);
    deleteOpen.value = false;
    deleting.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu silinemedi.';
  } finally {
    savingDelete.value = false;
  }
}

async function onSaved(id: string) {
  await load();
  if (!editing.value && id) await navigateTo(`/apps/grc/id/${id}`);
}

function setHeaderFilter(field: HeaderKey, value: string) {
  headerFilters.value = { ...headerFilters.value, [field]: value };
}

function clearFilters() {
  search.value = '';
  headerFilters.value = {
    kod: '',
    ozet: '',
    grupId: '',
    denetimId: '',
    riskSeviyeId: '',
    durumId: '',
    gecikmeli: '',
    sahipId: '',
    surecId: '',
    kontrolId: '',
  };
  advancedRef.value?.clearAll();
  advancedFilters.value = [];
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function sortedListed(): FindingRow[] {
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
  const header = ['Kod', 'Özet', 'Grup', 'Denetim', 'Risk', 'Durum', 'Gecikme', 'Sahip', 'Süreç', 'Kontrol'];
  const lines = [header.join(';')];
  for (const row of sortedListed()) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.ozet),
      csvCell(row.grup),
      csvCell(row.denetim),
      csvCell(row.risk),
      csvCell(row.durum),
      csvCell(row.gecikmeLabel),
      csvCell(row.sahip),
      csvCell(row.surec),
      csvCell(row.kontrol),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-id-bulgular.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="İç denetim bulguları" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      İç denetim kayıtları iç kontrolden ayrıdır. Durum aksiyonlardan türer. Gecikme ayrı bayraktır.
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
      <v-btn v-if="canWrite" color="primary" @click="openCreate">Bulgu aç</v-btn>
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
          @click:row="(_event: unknown, payload: { item: FindingRow }) => openCard(payload.item)"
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
          <template #item.risk="{ item }">
            <GrcToneChip :label="item.risk" />
          </template>
          <template #item.durum="{ item }">
            <GrcToneChip :label="item.durum" />
          </template>
          <template #item.gecikmeLabel="{ item }">
            <GrcToneChip v-if="item.gecikmeli === 'evet'" label="Gecikmeli" />
            <span v-else>—</span>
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
            <div class="text-medium-emphasis py-4">Bu filtrede bulgu yok.</div>
          </template>
        </v-data-table>
      </v-locale-provider>
    </v-card>

    <GrcIdBulguDialog
      v-model="dialogOpen"
      :record="editing"
      :gruplar="gruplar"
      :riskler="riskler"
      :denetimler="denetimler"
      :oneriler="oneriler"
      :risk-aciklamalari="riskAciklamalari"
      :surecler="surecler"
      :kontroller="kontroller"
      @saved="onSaved"
    />

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Bulguyu sil</v-card-title>
        <v-card-text>
          {{ deleting?.kod }} {{ deleting?.ozet }} kaydı silinecek. Aksiyon veya akış bağlıysa silinmez.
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
