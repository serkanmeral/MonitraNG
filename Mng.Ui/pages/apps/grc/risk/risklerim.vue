<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { grcRiskStatusMap } from '@/composables/useGrcRisk';
import {
  grcActionClosed,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcDurumLabel,
  grcId,
  grcKabulLabel,
  grcList,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const risks = ref<GrcRow[]>([]);
const actions = ref<GrcRow[]>([]);
const closedId = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/risk' },
  { text: 'Risklerim', disabled: true, href: '#' },
];

const mineRisks = computed(() => {
  const me = grcCurrentPersonId();
  return risks.value.filter((row) => grcId(row.sorumluId) === me);
});

const mineActions = computed(() => {
  const me = grcCurrentPersonId();
  return actions.value.filter((row) => grcId(row.sorumluId) === me);
});

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await grcRiskStatusMap();
    closedId.value = grcId(maps.kapali);
    const [riskRows, actionRows] = await Promise.all([
      grcList('grc_riskler', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_risk_aksiyonlar', 'skip=0&limit=500&expand=true&sort=hedefTarih'),
    ]);
    risks.value = riskRows;
    actions.value = actionRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kayıtlar yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Risklerim" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Bu sayfa size ait riskleri ve size atanmış risk aksiyonlarını gösterir.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Kayıtlar yükleniyor.</div>
    <template v-else>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Risklerim</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Tanım</th>
              <th>Kalan</th>
              <th>Kabul</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="mineRisks.length === 0">
              <td colspan="5" class="text-medium-emphasis">Size ait risk yok.</td>
            </tr>
            <tr v-for="row in mineRisks" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/risk/${grcId(row)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ row.tanim }}</td>
              <td>{{ row.kalanSkor || 0 }} · <GrcToneChip :label="row.kalanSeviye" /></td>
              <td><GrcToneChip :label="grcKabulLabel(row.kabulDurum)" /></td>
              <td><GrcToneChip :label="grcDurumLabel(row.durum)" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Aksiyonlarım</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Risk</th>
              <th>Açıklama</th>
              <th>Tarih</th>
              <th>Durum</th>
              <th>Gecikme</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="mineActions.length === 0">
              <td colspan="6" class="text-medium-emphasis">Size atanmış aksiyon yok.</td>
            </tr>
            <tr v-for="row in mineActions" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/risk/${grcId(row.riskId)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ grcText(row.riskId) || '—' }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
              <td><GrcToneChip :label="grcText(row.durumId)" /></td>
              <td>
                <GrcToneChip v-if="grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))" :label="`${grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))} gün`" />
                <span v-else>—</span>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>
