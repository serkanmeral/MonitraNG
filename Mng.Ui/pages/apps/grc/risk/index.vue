<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcRiskCanManage,
  grcRiskCsv,
  grcRiskEnsureScores,
  grcRiskRecompute,
} from '@/composables/useGrcRisk';
import {
  grcCreate,
  grcCurrentPersonId,
  grcDurumLabel,
  grcId,
  grcKabulLabel,
  grcList,
  grcPersonName,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const risks = ref<GrcRow[]>([]);
const tipler = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const search = ref('');
const createOpen = ref(false);
const saving = ref(false);
const draft = ref({ tanim: '', kokNeden: '', birim: '', tipId: '', surecId: '' });

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/risk' },
  { text: 'Riskler', disabled: true, href: '#' },
];

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  if (!q) return risks.value;
  return risks.value.filter((row) => `${row.kod || ''} ${row.tanim || ''}`.toLocaleLowerCase('tr').includes(q));
});

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [riskRows, tipRows, surecRows] = await Promise.all([
      grcList('grc_riskler', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_risk_tipleri'),
      grcList('grc_surecler'),
    ]);
    risks.value = riskRows;
    tipler.value = tipRows;
    surecler.value = surecRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Riskler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function createRisk() {
  if (!draft.value.tanim.trim()) return;
  saving.value = true;
  errorText.value = '';
  try {
    const created = await grcCreate('grc_riskler', {
      tanim: draft.value.tanim.trim(),
      kokNeden: draft.value.kokNeden.trim(),
      birim: draft.value.birim.trim(),
      tipId: draft.value.tipId || null,
      surecId: draft.value.surecId || null,
      sorumluId: grcCurrentPersonId() || null,
      kabulDurum: 'yok',
      durum: 'taslak',
      dogalSkor: 0,
      kalanSkor: 0,
    });
    const id = grcId(created);
    if (id) {
      await grcRiskEnsureScores(id);
      await grcRiskRecompute(id);
    }
    createOpen.value = false;
    draft.value = { tanim: '', kokNeden: '', birim: '', tipId: '', surecId: '' };
    await load();
    if (id) await navigateTo(`/apps/grc/risk/${id}`);
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Risk yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function downloadCsv() {
  const blob = new Blob([grcRiskCsv(listed.value)], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'grc-riskler.csv';
  link.click();
  URL.revokeObjectURL(url);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Risk kütüğü" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Doğal skor, en yüksek etki ile sıklığın çarpımıdır. Kalan skor kontroller sonrasıdır. CSV listedeki satırları indirir.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 align-center mb-4">
      <v-text-field v-model="search" label="Ara" density="compact" variant="outlined" hide-details style="max-width: 280px" />
      <v-spacer />
      <v-btn variant="tonal" @click="downloadCsv">CSV indir</v-btn>
      <v-btn v-if="grcRiskCanManage()" color="primary" @click="createOpen = true">Risk aç</v-btn>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Riskler yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Tanım</th>
            <th>Tip</th>
            <th>Doğal</th>
            <th>Kalan</th>
            <th>Cevap</th>
            <th>Kabul</th>
            <th>Durum</th>
            <th>Sorumlu</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="listed.length === 0">
            <td colspan="9" class="text-medium-emphasis">Bu listede risk yok. İlk kaydı Risk aç ile ekleyin.</td>
          </tr>
          <tr v-for="row in listed" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/risk/${grcId(row)}`)">
            <td>{{ row.kod }}</td>
            <td>{{ row.tanim }}</td>
            <td>{{ grcText(row.tipId) || '—' }}</td>
            <td>{{ row.dogalSkor || 0 }} · <GrcToneChip :label="row.dogalSeviye" /></td>
            <td>{{ row.kalanSkor || 0 }} · <GrcToneChip :label="row.kalanSeviye" /></td>
            <td>{{ grcText(row.cevapId) || '—' }}</td>
            <td><GrcToneChip :label="grcKabulLabel(row.kabulDurum)" /></td>
            <td><GrcToneChip :label="grcDurumLabel(row.durum)" /></td>
            <td>{{ grcPersonName(row.sorumluId) }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-dialog v-model="createOpen" max-width="640">
      <v-card>
        <v-card-title>Yeni risk</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-textarea v-model="draft.tanim" label="Tanım" variant="outlined" rows="2" />
          <v-textarea v-model="draft.kokNeden" label="Kök neden" variant="outlined" rows="2" />
          <v-text-field v-model="draft.birim" label="Birim" variant="outlined" density="compact" />
          <v-select v-model="draft.tipId" :items="tipler" item-title="ad" item-value="__dataId" label="Tip" variant="outlined" density="compact" clearable />
          <v-select v-model="draft.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="compact" clearable />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="createOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="createRisk">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
