<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  gidCanManage,
  gidRecomputeFinding,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcCreate,
  grcCurrentPersonId,
  grcId,
  grcList,
  grcPersonName,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const findings = ref<GrcRow[]>([]);
const gruplar = ref<GrcRow[]>([]);
const riskler = ref<GrcRow[]>([]);
const denetimler = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const search = ref('');
const createOpen = ref(false);
const saving = ref(false);
const draft = ref({ ozet: '', kriter: '', aciklama: '', grupId: '', riskSeviyeId: '', denetimId: '', surecId: '' });

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulguları', disabled: true, href: '#' },
];

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  if (!q) return findings.value;
  return findings.value.filter((row) => `${row.kod || ''} ${row.ozet || ''}`.toLocaleLowerCase('tr').includes(q));
});

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [findingRows, grupRows, riskRows, denetimRows, surecRows] = await Promise.all([
      grcList('grc_id_bulgular', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_id_bulgu_gruplari'),
      grcList('grc_id_risk_seviyeleri'),
      grcList('grc_id_denetimler'),
      grcList('grc_surecler'),
    ]);
    findings.value = findingRows;
    gruplar.value = grupRows;
    riskler.value = riskRows;
    denetimler.value = denetimRows;
    surecler.value = surecRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgular yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function createFinding() {
  if (!draft.value.ozet.trim()) return;
  saving.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    const created = await grcCreate('grc_id_bulgular', {
      ozet: draft.value.ozet.trim(),
      kriter: draft.value.kriter.trim(),
      aciklama: draft.value.aciklama.trim(),
      grupId: draft.value.grupId || null,
      riskSeviyeId: draft.value.riskSeviyeId || null,
      denetimId: draft.value.denetimId || null,
      surecId: draft.value.surecId || null,
      sahipId: grcCurrentPersonId() || null,
      durumId: grcId(maps.finding.acik),
      gecikmeli: false,
    });
    const id = grcId(created);
    if (id) await gidRecomputeFinding(id);
    createOpen.value = false;
    draft.value = { ozet: '', kriter: '', aciklama: '', grupId: '', riskSeviyeId: '', denetimId: '', surecId: '' };
    await load();
    if (id) await navigateTo(`/apps/grc/id/${id}`);
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu yazılamadı.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="İç denetim bulguları" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      İç denetim kayıtları iç kontrolden ayrıdır. Durum aksiyonlardan türer. Gecikme ayrı bayraktır.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 align-center mb-4">
      <v-text-field v-model="search" label="Ara" density="compact" variant="outlined" hide-details style="max-width: 280px" />
      <v-spacer />
      <v-btn v-if="gidCanManage()" color="primary" @click="createOpen = true">Bulgu aç</v-btn>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Bulgular yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Özet</th>
            <th>Grup</th>
            <th>Risk</th>
            <th>Durum</th>
            <th>Gecikme</th>
            <th>Sahip</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="listed.length === 0">
            <td colspan="7" class="text-medium-emphasis">Bu listede bulgu yok. İlk kaydı Bulgu aç ile ekleyin.</td>
          </tr>
          <tr v-for="row in listed" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/id/${grcId(row)}`)">
            <td>{{ row.kod }}</td>
            <td>{{ row.ozet }}</td>
            <td>{{ grcText(row.grupId) || '—' }}</td>
            <td><GrcToneChip :label="grcText(row.riskSeviyeId)" /></td>
            <td><GrcToneChip :label="grcText(row.durumId)" /></td>
            <td>
              <GrcToneChip v-if="row.gecikmeli" label="Gecikmeli" />
              <span v-else>—</span>
            </td>
            <td>{{ grcPersonName(row.sahipId) }}</td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-dialog v-model="createOpen" max-width="640">
      <v-card>
        <v-card-title>Yeni iç denetim bulgusu</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="draft.ozet" label="Özet" variant="outlined" density="compact" />
          <v-text-field v-model="draft.kriter" label="Kriter" variant="outlined" density="compact" />
          <v-textarea v-model="draft.aciklama" label="Açıklama" variant="outlined" rows="3" />
          <v-select v-model="draft.denetimId" :items="denetimler" item-title="ad" item-value="__dataId" label="Denetim" variant="outlined" density="compact" clearable />
          <v-select v-model="draft.grupId" :items="gruplar" item-title="ad" item-value="__dataId" label="Bulgu grubu" variant="outlined" density="compact" clearable />
          <v-select v-model="draft.riskSeviyeId" :items="riskler" item-title="ad" item-value="__dataId" label="Risk seviyesi" variant="outlined" density="compact" clearable />
          <v-select v-model="draft.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="compact" clearable />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="createOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="createFinding">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
