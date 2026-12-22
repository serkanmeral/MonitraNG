<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { fetchFromOperations } from '@/services/apiService';
import {
  gidCanManage,
  gidClosedThisMonth,
  gidGmyIds,
  gidMonthKey,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcId,
  grcList,
  grcPersonName,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const sending = ref(false);
const errorText = ref('');
const sendText = ref('');
const findings = ref<GrcRow[]>([]);
const closedId = ref('');
const gmyIds = ref<string[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Aylık denetim raporu', disabled: true, href: '#' },
];

const month = computed(() => gidMonthKey());
const listed = computed(() =>
  findings.value.filter((row) => grcId(row.durumId) !== closedId.value || gidClosedThisMonth(row, closedId.value)),
);
const gmyRows = computed(() => listed.value.filter((row) => gmyIds.value.includes(grcId(row.sahipId))));

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    closedId.value = grcId(maps.finding.kapali);
    findings.value = await grcList('grc_id_bulgular', 'skip=0&limit=500&expand=true&showHistory=true');
    gmyIds.value = await gidGmyIds();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Rapor yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function sendReport() {
  sending.value = true;
  sendText.value = '';
  try {
    const result = (await fetchFromOperations('/api/v1/grc/id-reports/monthly', 'POST')) as Record<string, unknown>;
    sendText.value = `Rapor gönderildi. Bildirim: ${result.sent ?? result.Sent ?? 0}`;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Rapor gönderilemedi.';
  } finally {
    sending.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Aylık denetim raporu" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Rapor, açık veya bu ay kapanan bulguları gösterir. GMY satırı org’daki GMY mevkiinden çözülür; mevki yoksa Yonetim alır.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-chip variant="tonal">{{ month }}</v-chip>
      <v-btn v-if="gidCanManage()" color="primary" :loading="sending" @click="sendReport">Raporu gönder</v-btn>
      <span v-if="sendText" class="text-body-2 align-self-center">{{ sendText }}</span>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Rapor yükleniyor.</div>
    <template v-else>
      <v-row class="mb-4">
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Rapordaki bulgu</div><div class="text-h5">{{ listed.length }}</div></v-card></v-col>
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">GMY sahipli</div><div class="text-h5">{{ gmyRows.length }}</div></v-card></v-col>
        <v-col cols="12" md="4"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">GMY mevki</div><div class="text-h5">{{ gmyIds.length || 'Yok' }}</div></v-card></v-col>
      </v-row>
      <v-card variant="outlined" class="rounded-lg">
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Özet</th>
              <th>Sahip</th>
              <th>Grup</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="listed.length === 0">
              <td colspan="5" class="text-medium-emphasis">Bu ay rapora girecek bulgu yok.</td>
            </tr>
            <tr v-for="row in listed" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/id/${grcId(row)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ row.ozet }}</td>
              <td>{{ grcPersonName(row.sahipId) }}</td>
              <td>{{ grcText(row.grupId) || '—' }}</td>
              <td><GrcToneChip :label="grcText(row.durumId)" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
