<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcAdvancedSearch from '@/components/apps/grc/GrcAdvancedSearch.vue';
import GrcHeaderFilter from '@/components/apps/grc/GrcHeaderFilter.vue';
import {
  grcActionEvidenceIds,
  grcCanManagerJob,
  grcCurrentPersonId,
  grcDay,
  grcEvidenceHref,
  grcEvidenceLabel,
  grcEvidenceTitles,
  grcGet,
  grcId,
  grcList,
  grcManagerOf,
  grcNotify,
  grcPeople,
  grcPersonName,
  grcRecomputeFinding,
  grcStatusMaps,
  grcText,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';
import type { AfFilterColumn, AfListFilter } from '@/utils/afListFilters';
import { grcMatchFilters } from '@/utils/grcListFilters';

definePageMeta({ layout: 'default' });

type PendingRow = {
  id: string;
  kod: string;
  bulguId: string;
  bulgu: string;
  aciklama: string;
  sorumluId: string;
  sorumlu: string;
  hedef: string;
  not: string;
  kanit: string;
  raw: GrcRow;
};

type HeaderKey = 'kod' | 'bulguId' | 'aciklama' | 'sorumluId';

const loading = ref(true);
const errorText = ref('');
const rows = ref<GrcRow[]>([]);
const maps = ref<{ finding: Record<string, GrcRow>; action: Record<string, GrcRow> }>({ finding: {}, action: {} });
const managers = ref<Record<string, string>>({});
const managerFallback = ref(false);
const people = ref<{ id: string; title: string }[]>([]);
const evidenceTitles = ref<Record<string, string>>({});
const search = ref('');
const headerFilters = ref<Record<HeaderKey, string>>({
  kod: '',
  bulguId: '',
  aciklama: '',
  sorumluId: '',
});
const advancedFilters = ref<AfListFilter[]>([]);
const advancedRef = ref<{ clearAll: () => void } | null>(null);
const sortBy = ref<{ key: string; order: 'asc' | 'desc' }[]>([{ key: 'kod', order: 'desc' }]);
const rejectOpen = ref(false);
const rejectNote = ref('');
const selected = ref<GrcRow | null>(null);
const saving = ref(false);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Kapanış onayları', disabled: true, href: '#' },
];

const headers = [
  { title: 'Kod', key: 'kod', sortable: true },
  { title: 'Bulgu', key: 'bulgu', sortable: true },
  { title: 'Aksiyon', key: 'aciklama', sortable: true },
  { title: 'Sorumlu', key: 'sorumlu', sortable: true },
  { title: 'Hedef', key: 'hedef', sortable: true },
  { title: 'Not', key: 'not', sortable: true },
  { title: 'Kanıt', key: 'kanit', sortable: false },
  { title: 'İşlemler', key: 'actions', sortable: false, align: 'end' as const },
];

const headerMeta: Record<string, { field: HeaderKey; kind: 'text' | 'select' | 'relation' | 'person'; label: string }> = {
  kod: { field: 'kod', kind: 'text', label: 'Kod' },
  bulgu: { field: 'bulguId', kind: 'relation', label: 'Bulgu' },
  aciklama: { field: 'aciklama', kind: 'text', label: 'Aksiyon' },
  sorumlu: { field: 'sorumluId', kind: 'person', label: 'Sorumlu' },
};

const talepId = computed(() => grcId(maps.value.action.talep));
const kapaliId = computed(() => grcId(maps.value.action.kapali));
const acikId = computed(() => grcId(maps.value.action.acik));

const pending = computed(() => rows.value.filter((row) => grcId(row.durumId) === talepId.value || grcText(row.durumId) === 'Kapanış talebi'));

const tableRows = computed<PendingRow[]>(() =>
  pending.value.map((row) => ({
    id: grcId(row),
    kod: String(row.kod || ''),
    bulguId: grcId(row.bulguId),
    bulgu: grcText(row.bulguId) || 'Kart',
    aciklama: String(row.aciklama || ''),
    sorumluId: grcId(row.sorumluId),
    sorumlu: grcPersonName(row.sorumluId),
    hedef: grcDay(row.hedefTarih) || '—',
    not: String(row.kapanisNotu || '—'),
    kanit: grcActionEvidenceIds(row).map((id) => grcEvidenceLabel(id, evidenceTitles.value)).join(', ') || '—',
    raw: row,
  })),
);

const bulguItems = computed(() => {
  const seen = new Map<string, string>();
  for (const row of tableRows.value) {
    if (row.bulguId) seen.set(row.bulguId, row.bulgu);
  }
  return [...seen.entries()].map(([value, title]) => ({ value, title }));
});

const personItems = computed(() => people.value.map((person) => ({ value: person.id, title: person.title })));

const filterColumns = computed<AfFilterColumn[]>(() => [
  { key: 'kod', label: 'Kod', kind: 'text' },
  { key: 'bulguId', label: 'Bulgu', kind: 'relation' },
  { key: 'aciklama', label: 'Aksiyon', kind: 'text' },
  { key: 'sorumluId', label: 'Sorumlu', kind: 'person' },
]);

const relationOptions = computed(() => ({
  bulguId: bulguItems.value,
}));

function headerItems(field: HeaderKey) {
  if (field === 'bulguId') return bulguItems.value;
  if (field === 'sorumluId') return personItems.value;
  return [];
}

function rowValues(row: PendingRow): Record<string, unknown> {
  return {
    kod: row.kod,
    bulguId: row.bulguId,
    aciklama: row.aciklama,
    sorumluId: row.sorumluId,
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
    const haystack = `${row.kod} ${row.bulgu} ${row.aciklama} ${row.sorumlu} ${row.not} ${row.kanit}`.toLocaleLowerCase('tr');
    return haystack.includes(q);
  });
});

const hasFilters = computed(() =>
  Boolean(search.value.trim())
  || headerFilterList.value.length > 0
  || advancedFilters.value.length > 0,
);

function canDecide(row: GrcRow): boolean {
  const findingId = grcId(row.bulguId);
  const manager = managers.value[findingId] || '';
  if (manager && manager === grcCurrentPersonId()) return true;
  if (!manager && managerFallback.value) return true;
  return false;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcStatusMaps();
    managerFallback.value = await grcCanManagerJob('ic');
    people.value = await grcPeople();
    rows.value = await grcList('grc_ic_aksiyonlar', 'skip=0&limit=500&expand=true');
    evidenceTitles.value = await grcEvidenceTitles(pending.value.flatMap((row) => grcActionEvidenceIds(row)));
    const next: Record<string, string> = {};
    for (const row of pending.value) {
      const findingId = grcId(row.bulguId);
      if (!findingId || next[findingId] !== undefined) continue;
      const finding = await grcGet('grc_ic_bulgular', findingId, false);
      next[findingId] = await grcManagerOf(grcId(finding.sahipId));
    }
    managers.value = next;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay kutusu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function approve(row: GrcRow) {
  saving.value = true;
  errorText.value = '';
  try {
    await grcUpdate('grc_ic_aksiyonlar', grcId(row), {
      durumId: kapaliId.value,
      kapanisTarihi: new Date().toISOString(),
      redGerekce: '',
    });
    await grcNotify(grcId(row.sorumluId), 'Kapanış onaylandı', String(row.aciklama || ''), `/apps/grc/ic/${grcId(row.bulguId)}`);
    await grcRecomputeFinding(grcId(row.bulguId));
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function openReject(row: GrcRow) {
  selected.value = row;
  rejectNote.value = '';
  rejectOpen.value = true;
}

async function reject() {
  if (!selected.value) return;
  if (!rejectNote.value.trim()) {
    errorText.value = 'Red için gerekçe yazın.';
    return;
  }
  saving.value = true;
  try {
    await grcUpdate('grc_ic_aksiyonlar', grcId(selected.value), {
      durumId: acikId.value,
      redGerekce: rejectNote.value.trim(),
    });
    await grcNotify(grcId(selected.value.sorumluId), 'Kapanış reddedildi', rejectNote.value.trim(), `/apps/grc/ic/${grcId(selected.value.bulguId)}`);
    await grcRecomputeFinding(grcId(selected.value.bulguId));
    rejectOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Red yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function setHeaderFilter(field: HeaderKey, value: string) {
  headerFilters.value = { ...headerFilters.value, [field]: value };
}

function clearFilters() {
  search.value = '';
  headerFilters.value = { kod: '', bulguId: '', aciklama: '', sorumluId: '' };
  advancedRef.value?.clearAll();
  advancedFilters.value = [];
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function sortedListed(): PendingRow[] {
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
  const header = ['Kod', 'Bulgu', 'Aksiyon', 'Sorumlu', 'Hedef', 'Not', 'Kanıt'];
  const lines = [header.join(';')];
  for (const row of sortedListed()) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.bulgu),
      csvCell(row.aciklama),
      csvCell(row.sorumlu),
      csvCell(row.hedef),
      csvCell(row.not),
      csvCell(row.kanit),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-ic-onay.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Kapanış onayları" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Onaycı, bulgu sahibinin yöneticisidir. Yönetici yoksa GRC İç Kontrol bakar. Red gerekçesi zorunludur.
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
        >
          <template v-for="header in headers.filter((item) => item.key !== 'actions' && item.key !== 'kanit' && item.key !== 'not' && item.key !== 'hedef')" :key="`header-${header.key}`" #[`header.${header.key}`]="{ column }">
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
          <template #item.bulgu="{ item }">
            <a class="text-primary" href="#" @click.prevent="navigateTo(`/apps/grc/ic/${item.bulguId}`)">{{ item.bulgu }}</a>
          </template>
          <template #item.kanit="{ item }">
            <div class="d-flex flex-wrap ga-1">
              <v-chip
                v-for="kanitId in grcActionEvidenceIds(item.raw)"
                :key="kanitId"
                size="small"
                variant="tonal"
                :to="grcEvidenceHref(kanitId)"
                @click.stop
              >
                {{ grcEvidenceLabel(kanitId, evidenceTitles) }}
              </v-chip>
              <span v-if="grcActionEvidenceIds(item.raw).length === 0">—</span>
            </div>
          </template>
          <template #item.actions="{ item }">
            <div class="d-flex justify-end ga-1" @click.stop>
              <v-btn v-if="canDecide(item.raw)" size="small" color="primary" :loading="saving" @click="approve(item.raw)">Onayla</v-btn>
              <v-btn v-if="canDecide(item.raw)" size="small" variant="tonal" @click="openReject(item.raw)">Reddet</v-btn>
            </div>
          </template>
          <template #no-data>
            <div class="text-medium-emphasis py-4">Bekleyen kapanış talebi yok.</div>
          </template>
        </v-data-table>
      </v-locale-provider>
    </v-card>

    <v-dialog v-model="rejectOpen" max-width="520">
      <v-card>
        <v-card-title>Kapanışı reddet</v-card-title>
        <v-card-text>
          <v-textarea v-model="rejectNote" label="Gerekçe" variant="outlined" rows="3" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="rejectOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="reject">Reddet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
