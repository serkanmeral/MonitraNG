<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcAdvancedSearch from '@/components/apps/grc/GrcAdvancedSearch.vue';
import GrcHeaderFilter from '@/components/apps/grc/GrcHeaderFilter.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { gidActionLate, gidStatusMaps } from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcActionDelayDays,
  grcCurrentPersonId,
  grcDay,
  grcId,
  grcList,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';
import type { AfFilterColumn, AfListFilter } from '@/utils/afListFilters';
import { grcMatchFilters } from '@/utils/grcListFilters';

definePageMeta({ layout: 'default' });

type ActionRow = {
  id: string;
  kod: string;
  bulguId: string;
  bulgu: string;
  aciklama: string;
  tarih: string;
  durumId: string;
  durum: string;
  gecikmeli: string;
  gecikmeLabel: string;
  raw: GrcRow;
};

type HeaderKey = 'kod' | 'bulguId' | 'aciklama' | 'durumId' | 'gecikmeli';

const loading = ref(true);
const errorText = ref('');
const actions = ref<GrcRow[]>([]);
const closedId = ref('');
const search = ref('');
const headerFilters = ref<Record<HeaderKey, string>>({
  kod: '',
  bulguId: '',
  aciklama: '',
  durumId: '',
  gecikmeli: '',
});
const advancedFilters = ref<AfListFilter[]>([]);
const advancedRef = ref<{ clearAll: () => void } | null>(null);
const sortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([{ key: 'kod', order: 'desc' }]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulgularım', disabled: true, href: '#' },
];

const headers = [
  { title: 'Kod', key: 'kod', sortable: true },
  { title: 'Bulgu', key: 'bulgu', sortable: true },
  { title: 'Açıklama', key: 'aciklama', sortable: true },
  { title: 'Tarih', key: 'tarih', sortable: true },
  { title: 'Durum', key: 'durum', sortable: true },
  { title: 'Gecikme', key: 'gecikmeLabel', sortable: true },
];

const headerMeta: Record<string, { field: HeaderKey; kind: 'text' | 'select' | 'relation' | 'person'; label: string }> = {
  kod: { field: 'kod', kind: 'text', label: 'Kod' },
  bulgu: { field: 'bulguId', kind: 'relation', label: 'Bulgu' },
  aciklama: { field: 'aciklama', kind: 'text', label: 'Açıklama' },
  durum: { field: 'durumId', kind: 'relation', label: 'Durum' },
  gecikmeLabel: { field: 'gecikmeli', kind: 'select', label: 'Gecikme' },
};

const gecikmeItems = [
  { value: 'evet', title: 'Gecikmeli' },
  { value: 'hayir', title: 'Gecikme yok' },
];

const mine = computed(() => {
  const me = grcCurrentPersonId();
  return actions.value.filter((row) => grcId(row.sorumluId) === me);
});

const tableRows = computed<ActionRow[]>(() =>
  mine.value.map((row) => {
    const late = gidActionLate(row, closedId.value);
    const days = grcActionDelayDays(row, row.aksiyonTarihi, grcActionClosed(row, closedId.value));
    return {
      id: grcId(row),
      kod: String(row.kod || ''),
      bulguId: grcId(row.bulguId),
      bulgu: grcText(row.bulguId) || '—',
      aciklama: String(row.aciklama || ''),
      tarih: grcDay(row.aksiyonTarihi) || '—',
      durumId: grcId(row.durumId),
      durum: grcText(row.durumId) || '—',
      gecikmeli: late ? 'evet' : 'hayir',
      gecikmeLabel: days ? `${days} gün` : '—',
      raw: row,
    };
  }),
);

const bulguItems = computed(() => {
  const seen = new Map<string, string>();
  for (const row of tableRows.value) {
    if (row.bulguId) seen.set(row.bulguId, row.bulgu);
  }
  return [...seen.entries()].map(([value, title]) => ({ value, title }));
});

const durumItems = computed(() => {
  const seen = new Map<string, string>();
  for (const row of tableRows.value) {
    if (row.durumId) seen.set(row.durumId, row.durum);
  }
  return [...seen.entries()].map(([value, title]) => ({ value, title }));
});

const filterColumns = computed<AfFilterColumn[]>(() => [
  { key: 'kod', label: 'Kod', kind: 'text' },
  { key: 'bulguId', label: 'Bulgu', kind: 'relation' },
  { key: 'aciklama', label: 'Açıklama', kind: 'text' },
  { key: 'durumId', label: 'Durum', kind: 'relation' },
  { key: 'gecikmeli', label: 'Gecikme', kind: 'select', selectItems: gecikmeItems },
]);

const relationOptions = computed(() => ({
  bulguId: bulguItems.value,
  durumId: durumItems.value,
}));

function headerItems(field: HeaderKey) {
  if (field === 'bulguId') return bulguItems.value;
  if (field === 'durumId') return durumItems.value;
  if (field === 'gecikmeli') return gecikmeItems;
  return [];
}

function rowValues(row: ActionRow): Record<string, unknown> {
  return {
    kod: row.kod,
    bulguId: row.bulguId,
    aciklama: row.aciklama,
    durumId: row.durumId,
    gecikmeli: row.gecikmeli,
  };
}

const headerFilterList = computed<AfListFilter[]>(() =>
  (Object.entries(headerFilters.value) as [HeaderKey, string][])
    .filter(([, value]) => Boolean(value))
    .map(([field, value]) => ({
      field,
      operator: field === 'kod' || field === 'aciklama' ? 'contains' : 'eq',
      value,
    })),
);

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  return tableRows.value.filter((row) => {
    if (!grcMatchFilters(rowValues(row), headerFilterList.value)) return false;
    if (!grcMatchFilters(rowValues(row), advancedFilters.value)) return false;
    if (!q) return true;
    const haystack = `${row.kod} ${row.bulgu} ${row.aciklama} ${row.durum} ${row.tarih}`.toLocaleLowerCase('tr');
    return haystack.includes(q);
  });
});

const hasFilters = computed(() =>
  Boolean(search.value.trim())
  || headerFilterList.value.length > 0
  || advancedFilters.value.length > 0,
);

function findingHref(row: ActionRow): string {
  return row.bulguId ? `/apps/grc/id/${row.bulguId}` : '/apps/grc/id';
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    closedId.value = grcId(maps.action.kapali);
    actions.value = await grcList('grc_id_aksiyonlar', 'skip=0&limit=500&expand=true&sort=aksiyonTarihi');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aksiyonlar yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCard(row: ActionRow) {
  void navigateTo(findingHref(row));
}

function setHeaderFilter(field: HeaderKey, value: string) {
  headerFilters.value = { ...headerFilters.value, [field]: value };
}

function clearFilters() {
  search.value = '';
  headerFilters.value = { kod: '', bulguId: '', aciklama: '', durumId: '', gecikmeli: '' };
  advancedRef.value?.clearAll();
  advancedFilters.value = [];
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function sortedListed(): ActionRow[] {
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
  const header = ['Kod', 'Bulgu', 'Açıklama', 'Tarih', 'Durum', 'Gecikme'];
  const lines = [header.join(';')];
  for (const row of sortedListed()) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.bulgu),
      csvCell(row.aciklama),
      csvCell(row.tarih),
      csvCell(row.durum),
      csvCell(row.gecikmeLabel),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-id-bulgularim.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Denetim bulgularım" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Bu sayfa size atanmış iç denetim aksiyonlarını gösterir.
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
    </div>
    <GrcAdvancedSearch
      ref="advancedRef"
      :columns="filterColumns"
      :relation-options-by-key="relationOptions"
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
          @click:row="(_event: unknown, payload: { item: ActionRow }) => openCard(payload.item)"
        >
          <template v-for="header in headers" :key="`header-${header.key}`" #[`header.${header.key}`]="{ column }">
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
          <template #item.durum="{ item }">
            <GrcToneChip :label="item.durum" />
          </template>
          <template #item.gecikmeLabel="{ item }">
            <GrcToneChip v-if="item.gecikmeli === 'evet'" :label="item.gecikmeLabel" />
            <span v-else>—</span>
          </template>
          <template #no-data>
            <div class="text-medium-emphasis py-4">Size atanmış aksiyon yok.</div>
          </template>
        </v-data-table>
      </v-locale-provider>
    </v-card>
  </div>
</template>
