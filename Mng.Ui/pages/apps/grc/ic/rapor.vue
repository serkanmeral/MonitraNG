<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcFindingInPeriod,
  grcPeriodKey,
  grcPeriodLabel,
  type GrcPeriodKind,
} from '@/composables/useGrcId';
import {
  grcId,
  grcList,
  grcPersonName,
  grcStatusMaps,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const findings = ref<GrcRow[]>([]);
const closedId = ref('');
const periodKind = ref<GrcPeriodKind>('month');
const periodKey = ref(grcPeriodKey('month'));

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Dönem raporu', disabled: true, href: '#' },
];

const kindItems = [
  { title: 'Aylık', value: 'month' },
  { title: 'Çeyreklik', value: 'quarter' },
  { title: 'Yıllık', value: 'year' },
];

const listed = computed(() =>
  findings.value.filter((row) => grcFindingInPeriod(row, closedId.value, periodKind.value, periodKey.value)),
);
const openCount = computed(() => listed.value.filter((row) => grcId(row.durumId) !== closedId.value).length);
const delayedCount = computed(() => listed.value.filter((row) => row.gecikmeli).length);
const periodTitle = computed(() => grcPeriodLabel(periodKind.value, periodKey.value));

watch(periodKind, (kind) => {
  periodKey.value = grcPeriodKey(kind);
});

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await grcStatusMaps();
    closedId.value = grcId(maps.finding.kapali);
    findings.value = await grcList('grc_ic_bulgular', 'skip=0&limit=500&expand=true&showHistory=true');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Rapor yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function csvCell(value: unknown): string {
  return `"${String(value ?? '').replace(/"/g, '""')}"`;
}

function downloadCsv() {
  const header = ['Kod', 'Özet', 'Konu', 'Risk', 'Durum', 'Gecikme', 'Sahip', 'Süreç', 'Kontrol'];
  const lines = [header.join(';')];
  for (const row of listed.value) {
    lines.push([
      csvCell(row.kod),
      csvCell(row.ozet),
      csvCell(grcText(row.konuId)),
      csvCell(grcText(row.riskSeviyeId)),
      csvCell(grcText(row.durumId)),
      csvCell(row.gecikmeli ? 'Gecikmeli' : '—'),
      csvCell(grcPersonName(row.sahipId)),
      csvCell(grcText(row.surecId)),
      csvCell(grcText(row.kontrolId)),
    ].join(';'));
  }
  const blob = new Blob([`\uFEFF${lines.join('\n')}`], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = `grc-ic-donem-${periodKey.value}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="İç kontrol dönem raporu" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Rapor, açık bulguları ve seçilen dönemde kapanan bulguları gösterir. Aynı liste CSV olarak iner.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-select
        v-model="periodKind"
        :items="kindItems"
        item-title="title"
        item-value="value"
        label="Dönem"
        variant="outlined"
        density="compact"
        hide-details
        style="max-width: 180px"
      />
      <v-text-field
        v-model="periodKey"
        label="Dönem anahtarı"
        variant="outlined"
        density="compact"
        hide-details
        style="max-width: 180px"
      />
      <v-chip variant="tonal" class="align-self-center">{{ periodTitle }}</v-chip>
      <v-btn variant="tonal" @click="downloadCsv">CSV indir</v-btn>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Rapor yükleniyor.</div>
    <template v-else>
      <v-row class="mb-4">
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Rapordaki bulgu</div><div class="text-h5">{{ listed.length }}</div></v-card></v-col>
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Açık</div><div class="text-h5">{{ openCount }}</div></v-card></v-col>
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Gecikmeli</div><div class="text-h5">{{ delayedCount }}</div></v-card></v-col>
      </v-row>
      <v-card variant="outlined" class="rounded-lg">
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Özet</th>
              <th>Konu</th>
              <th>Sahip</th>
              <th>Durum</th>
              <th>Gecikme</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="listed.length === 0">
              <td colspan="6" class="text-medium-emphasis">Bu dönemde rapora girecek bulgu yok.</td>
            </tr>
            <tr v-for="row in listed" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/ic/${grcId(row)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ row.ozet }}</td>
              <td>{{ grcText(row.konuId) || '—' }}</td>
              <td>{{ grcPersonName(row.sahipId) }}</td>
              <td><GrcToneChip :label="grcText(row.durumId)" /></td>
              <td>{{ row.gecikmeli ? 'Gecikmeli' : '—' }}</td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
