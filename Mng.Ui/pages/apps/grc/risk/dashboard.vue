<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { fetchFromOperations } from '@/services/apiService';
import { grcRiskCanManage, grcRiskStatusMap } from '@/composables/useGrcRisk';
import {
  grcActionClosed,
  grcDay,
  grcId,
  grcList,
  grcText,
  grcToday,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const scanning = ref(false);
const errorText = ref('');
const scanText = ref('');
const risks = ref<GrcRow[]>([]);
const actions = ref<GrcRow[]>([]);
const closedAction = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/risk' },
  { text: 'Risk özeti', disabled: true, href: '#' },
];

const openRisks = computed(() => risks.value.filter((row) => String(row.durum) !== 'arsiv'));
const pendingAccept = computed(() => risks.value.filter((row) => String(row.kabulDurum) === 'talep'));
const delayedActions = computed(() => actions.value.filter((row) => !grcActionClosed(row, closedAction.value) && row.gecikmeli));
const upcoming = computed(() => {
  const today = grcToday();
  const limit = new Date();
  limit.setDate(limit.getDate() + 7);
  const until = limit.toISOString().slice(0, 10);
  return actions.value.filter((row) => {
    if (grcActionClosed(row, closedAction.value)) return false;
    const day = grcDay(row.hedefTarih);
    return day >= today && day <= until;
  });
});
const score = computed(() => openRisks.value.reduce((sum, row) => sum + Number(row.kalanSkor || 0), 0));

function groupCount(rows: GrcRow[], field: string): { name: string; count: number }[] {
  const map = new Map<string, number>();
  for (const row of rows) {
    const name = field === 'kalanSeviye' || field === 'durum' || field === 'kabulDurum'
      ? String(row[field] || 'Belirsiz')
      : (grcText(row[field]) || 'Belirsiz');
    map.set(name, (map.get(name) || 0) + 1);
  }
  return [...map.entries()].map(([name, count]) => ({ name, count })).sort((a, b) => b.count - a.count);
}

const byLevel = computed(() => groupCount(risks.value, 'kalanSeviye'));
const byType = computed(() => groupCount(risks.value, 'tipId'));
const byStatus = computed(() => groupCount(risks.value, 'durum'));

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await grcRiskStatusMap();
    closedAction.value = grcId(maps.kapali);
    const [riskRows, actionRows] = await Promise.all([
      grcList('grc_riskler', 'skip=0&limit=500&expand=true'),
      grcList('grc_risk_aksiyonlar', 'skip=0&limit=500&expand=true'),
    ]);
    risks.value = riskRows;
    actions.value = actionRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Özet yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function scanReminders() {
  scanning.value = true;
  scanText.value = '';
  try {
    const result = (await fetchFromOperations('/api/v1/grc/risk-reminders/scan', 'POST')) as Record<string, unknown>;
    scanText.value = `Tarama bitti. Gönderilen: ${result.sent ?? result.Sent ?? 0}`;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Hatırlatma taraması çalışmadı.';
  } finally {
    scanning.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Risk özeti" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Skor, arşiv dışındaki risklerin kalan skor toplamıdır. Kabul talebi ayrı sayılır.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-btn v-if="grcRiskCanManage()" variant="tonal" :loading="scanning" @click="scanReminders">Hatırlatmayı tara</v-btn>
      <span v-if="scanText" class="text-body-2 align-self-center">{{ scanText }}</span>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Özet yükleniyor.</div>
    <template v-else>
      <v-row class="mb-2">
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Açık risk</div><div class="text-h5">{{ openRisks.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Kabul talebi</div><div class="text-h5">{{ pendingAccept.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">7 gün içinde</div><div class="text-h5">{{ upcoming.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Kalan skor</div><div class="text-h5">{{ score }}</div></v-card></v-col>
      </v-row>
      <v-row>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Kalan seviyeye göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byLevel" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Tipe göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byType" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Duruma göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byStatus" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
      </v-row>
      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>Geciken aksiyonlar</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <tbody>
            <tr v-if="delayedActions.length === 0"><td class="text-medium-emphasis">Geciken aksiyon yok.</td></tr>
            <tr v-for="row in delayedActions" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/risk/${grcId(row.riskId)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcDay(row.hedefTarih) }}</td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
