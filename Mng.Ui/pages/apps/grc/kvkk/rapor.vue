<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { kvkkCsv, kvkkDurumLabel } from '@/composables/useGrcKvkk';
import { grcId, grcList, grcText, type GrcRow } from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const faaliyetler = ref<GrcRow[]>([]);
const envanter = ref<GrcRow[]>([]);
const aktarimlar = ref<GrcRow[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/kvkk' },
  { text: 'KVKK özeti', disabled: true, href: '#' },
];

const taslak = computed(() => faaliyetler.value.filter((row) => String(row.durum) !== 'yayinda'));
const yayinda = computed(() => faaliyetler.value.filter((row) => String(row.durum) === 'yayinda'));
const yurtDisi = computed(() => envanter.value.filter((row) => Boolean(row.yurtDisiAktarim)));

function groupCount(rows: GrcRow[], field: string): { name: string; count: number }[] {
  const map = new Map<string, number>();
  for (const row of rows) {
    const name = field === 'durum' || field === 'birim' ? String(row[field] || 'Belirsiz') : (grcText(row[field]) || 'Belirsiz');
    map.set(name, (map.get(name) || 0) + 1);
  }
  return [...map.entries()].map(([name, count]) => ({ name, count })).sort((a, b) => b.count - a.count);
}

const byStatus = computed(() => groupCount(faaliyetler.value, 'durum'));
const byUnit = computed(() => groupCount(faaliyetler.value, 'birim'));

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [faaliyetRows, envRows, transferRows] = await Promise.all([
      grcList('grc_kvkk_faaliyetler', 'skip=0&limit=500&expand=true'),
      grcList('grc_kvkk_envanter', 'skip=0&limit=500&expand=true'),
      grcList('grc_kvkk_aktarimlar', 'skip=0&limit=500&expand=true'),
    ]);
    faaliyetler.value = faaliyetRows;
    envanter.value = envRows;
    aktarimlar.value = transferRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Özet yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function downloadCsv() {
  const blob = new Blob([kvkkCsv(envanter.value)], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-kvkk-envanter.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="KVKK özeti" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Özet faaliyet, envanter ve aktarım sayılarını gösterir. CSV envanter satırlarını indirir.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-btn variant="tonal" @click="downloadCsv">CSV indir</v-btn>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Özet yükleniyor.</div>
    <template v-else>
      <v-row class="mb-2">
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Faaliyet</div><div class="text-h5">{{ faaliyetler.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Yayında</div><div class="text-h5">{{ yayinda.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Taslak</div><div class="text-h5">{{ taslak.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Yurt dışı</div><div class="text-h5">{{ yurtDisi.length }}</div></v-card></v-col>
      </v-row>
      <v-row>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Duruma göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byStatus" :key="row.name" :title="kvkkDurumLabel(row.name)" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Birime göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byUnit" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg pa-4">
            <div class="text-caption">Aktarım</div>
            <div class="text-h5">{{ aktarimlar.length }}</div>
          </v-card>
        </v-col>
      </v-row>
      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>Envanter</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Faaliyet</th>
              <th>Saklama</th>
              <th>Yurt dışı</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="envanter.length === 0">
              <td colspan="5" class="text-medium-emphasis">Envanter satırı yok.</td>
            </tr>
            <tr v-for="row in envanter" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/kvkk/${grcId(row.faaliyetId)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ grcText(row.faaliyetId) || '—' }}</td>
              <td>{{ row.saklamaSuresi || '—' }}</td>
              <td>{{ row.yurtDisiAktarim ? 'Evet' : 'Hayır' }}</td>
              <td><GrcToneChip :label="kvkkDurumLabel(row.durum)" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
