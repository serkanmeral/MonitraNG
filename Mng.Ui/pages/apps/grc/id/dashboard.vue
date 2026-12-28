<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { fetchFromOperations } from '@/services/apiService';
import {
  gidActionLate,
  gidCanManage,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcActionDelayDays,
  grcDay,
  grcId,
  grcList,
  grcPersonName,
  grcText,
  grcToday,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const scanning = ref(false);
const errorText = ref('');
const scanText = ref('');
const findings = ref<GrcRow[]>([]);
const actions = ref<GrcRow[]>([]);
const closedFinding = ref('');
const closedAction = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'İç denetim özeti', disabled: true, href: '#' },
];

const openFindings = computed(() => findings.value.filter((row) => grcId(row.durumId) !== closedFinding.value));
const delayedFindings = computed(() => findings.value.filter((row) => row.gecikmeli));
const upcoming = computed(() => {
  const today = grcToday();
  const limit = new Date();
  limit.setDate(limit.getDate() + 7);
  const until = limit.toISOString().slice(0, 10);
  return actions.value.filter((row) => {
    if (grcActionClosed(row, closedAction.value)) return false;
    const day = grcDay(row.aksiyonTarihi);
    return day >= today && day <= until;
  });
});
const delayedActions = computed(() => actions.value.filter((row) => gidActionLate(row, closedAction.value)));
const score = computed(() =>
  openFindings.value.reduce((sum, row) => {
    const risk = row.riskSeviyeId;
    const weight = risk && typeof risk === 'object' ? Number((risk as GrcRow).agirlik || 0) : 0;
    return sum + (Number.isFinite(weight) ? weight : 0);
  }, 0),
);

function groupCount(rows: GrcRow[], field: string): { name: string; count: number }[] {
  const map = new Map<string, number>();
  for (const row of rows) {
    const name = grcText(row[field]) || 'Belirsiz';
    map.set(name, (map.get(name) || 0) + 1);
  }
  return [...map.entries()].map(([name, count]) => ({ name, count })).sort((a, b) => b.count - a.count);
}

const byRisk = computed(() => groupCount(findings.value, 'riskSeviyeId'));
const byGroup = computed(() => groupCount(findings.value, 'grupId'));
const byYear = computed(() => {
  const map = new Map<string, number>();
  for (const row of findings.value) {
    const history = Array.isArray(row.__history) ? (row.__history as GrcRow[]) : [];
    const created = history.find((item) => item.operation === 'create') || history[0];
    const year = String(created?.timestamp || '').slice(0, 4) || 'Yıl yok';
    map.set(year, (map.get(year) || 0) + 1);
  }
  return [...map.entries()].map(([name, count]) => ({ name, count }));
});

function findingHref(row: GrcRow): string {
  const id = grcId(row.bulguId);
  return id ? `/apps/grc/id/${id}` : '/apps/grc/id';
}

function delayDays(row: GrcRow): number {
  return grcActionDelayDays(row, row.aksiyonTarihi, grcActionClosed(row, closedAction.value));
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    closedFinding.value = grcId(maps.finding.kapali);
    closedAction.value = grcId(maps.action.kapali);
    const [findingRows, actionRows] = await Promise.all([
      grcList('grc_id_bulgular', 'skip=0&limit=500&expand=true&showHistory=true'),
      grcList('grc_id_aksiyonlar', 'skip=0&limit=500&expand=true'),
    ]);
    findings.value = findingRows;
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
    const result = (await fetchFromOperations('/api/v1/grc/id-reminders/scan', 'POST')) as Record<string, unknown>;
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
    <BaseBreadcrumb title="İç denetim özeti" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Skor, açık bulguların risk ağırlıkları toplamıdır. Gecikme ayrı sayılır.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 mb-4">
      <v-btn variant="outlined" to="/apps/grc/id">Bulgular</v-btn>
      <v-btn variant="outlined" to="/apps/grc/id/takvim">Takvim</v-btn>
      <v-btn variant="outlined" to="/apps/grc/id/onay">Onay kutusu</v-btn>
      <v-btn variant="outlined" to="/apps/grc/id/rapor">Dönem raporu</v-btn>
      <v-btn v-if="gidCanManage()" variant="tonal" :loading="scanning" @click="scanReminders">Hatırlatmayı tara</v-btn>
      <span v-if="scanText" class="text-body-2 align-self-center">{{ scanText }}</span>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Özet yükleniyor.</div>
    <template v-else>
      <v-row class="mb-2">
        <v-col cols="12" md="3">
          <v-card variant="outlined" class="rounded-lg pa-4 cursor-pointer" @click="navigateTo('/apps/grc/id')">
            <div class="text-caption">Açık bulgu</div>
            <div class="text-h5">{{ openFindings.length }}</div>
          </v-card>
        </v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Geciken bulgu</div><div class="text-h5">{{ delayedFindings.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">7 gün içinde</div><div class="text-h5">{{ upcoming.length }}</div></v-card></v-col>
        <v-col cols="12" md="3"><v-card variant="outlined" class="rounded-lg pa-4"><div class="text-caption">Skor</div><div class="text-h5">{{ score }}</div></v-card></v-col>
      </v-row>
      <v-row>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Riske göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byRisk" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
              <v-list-item v-if="byRisk.length === 0" title="Kayıt yok" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Gruba göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byGroup" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
              <v-list-item v-if="byGroup.length === 0" title="Kayıt yok" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card variant="outlined" class="rounded-lg">
            <v-card-title>Yıla göre</v-card-title>
            <v-list>
              <v-list-item v-for="row in byYear" :key="row.name" :title="row.name" :subtitle="String(row.count)" />
            </v-list>
          </v-card>
        </v-col>
      </v-row>

      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>Geciken aksiyonlar</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Bulgu</th>
              <th>Açıklama</th>
              <th>Sorumlu</th>
              <th>Tarih</th>
              <th>Gecikme</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="delayedActions.length === 0"><td colspan="6" class="text-medium-emphasis">Geciken aksiyon yok.</td></tr>
            <tr v-for="row in delayedActions" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(findingHref(row))">
              <td>{{ row.kod }}</td>
              <td>{{ grcText(row.bulguId) || '—' }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.aksiyonTarihi) || '—' }}</td>
              <td><GrcToneChip :label="`${delayDays(row)} gün`" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>7 gün içinde</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Bulgu</th>
              <th>Açıklama</th>
              <th>Sorumlu</th>
              <th>Tarih</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="upcoming.length === 0"><td colspan="6" class="text-medium-emphasis">Yaklaşan aksiyon yok.</td></tr>
            <tr v-for="row in upcoming" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(findingHref(row))">
              <td>{{ row.kod }}</td>
              <td>{{ grcText(row.bulguId) || '—' }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.aksiyonTarihi) || '—' }}</td>
              <td><GrcToneChip :label="grcText(row.durumId) || '—'" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
