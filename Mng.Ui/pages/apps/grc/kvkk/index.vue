<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { kvkkCanManage, kvkkDurumLabel } from '@/composables/useGrcKvkk';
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
const faaliyetler = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const search = ref('');
const createOpen = ref(false);
const saving = ref(false);
const draft = ref({ ad: '', birim: '', surecId: '', urunHizmet: '', sistemOrtam: '' });

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/kvkk' },
  { text: 'KVKK faaliyetleri', disabled: true, href: '#' },
];

const listed = computed(() => {
  const q = search.value.trim().toLocaleLowerCase('tr');
  if (!q) return faaliyetler.value;
  return faaliyetler.value.filter((row) => `${row.kod || ''} ${row.ad || ''} ${row.birim || ''}`.toLocaleLowerCase('tr').includes(q));
});

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [faaliyetRows, surecRows] = await Promise.all([
      grcList('grc_kvkk_faaliyetler', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_surecler'),
    ]);
    faaliyetler.value = faaliyetRows;
    surecler.value = surecRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Faaliyetler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function createFaaliyet() {
  if (!draft.value.ad.trim()) return;
  saving.value = true;
  errorText.value = '';
  try {
    const created = await grcCreate('grc_kvkk_faaliyetler', {
      ad: draft.value.ad.trim(),
      birim: draft.value.birim.trim(),
      surecId: draft.value.surecId || null,
      sahipId: grcCurrentPersonId() || null,
      urunHizmet: draft.value.urunHizmet.trim(),
      sistemOrtam: draft.value.sistemOrtam.trim(),
      tarafIds: [],
      dokumanIds: [],
      durum: 'taslak',
    });
    const id = grcId(created);
    if (id) {
      await grcCreate('grc_kvkk_envanter', {
        faaliyetId: id,
        kisiGrubuIds: [],
        veriKategoriIds: [],
        amacIds: [],
        hukukiSebepIds: [],
        aliciGrubuIds: [],
        tedbirIds: [],
        saklamaSuresi: '',
        yurtDisiAktarim: false,
        durum: 'taslak',
      });
    }
    createOpen.value = false;
    draft.value = { ad: '', birim: '', surecId: '', urunHizmet: '', sistemOrtam: '' };
    await load();
    if (id) await navigateTo(`/apps/grc/kvkk/${id}`);
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Faaliyet yazılamadı.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="KVKK faaliyetleri" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Süreç sahibi taslak girer. Yayını GRC KVKK yapar. Envanter kartı faaliyetin içindedir.
    </v-alert>
    <div class="d-flex flex-wrap ga-3 align-center mb-4">
      <v-text-field v-model="search" label="Ara" density="compact" variant="outlined" hide-details style="max-width: 280px" />
      <v-spacer />
      <v-btn color="primary" @click="createOpen = true">Faaliyet aç</v-btn>
    </div>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Faaliyetler yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Ad</th>
            <th>Birim</th>
            <th>Süreç</th>
            <th>Sahip</th>
            <th>Durum</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="listed.length === 0">
            <td colspan="6" class="text-medium-emphasis">Bu listede faaliyet yok. İlk kaydı Faaliyet aç ile ekleyin.</td>
          </tr>
          <tr v-for="row in listed" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/kvkk/${grcId(row)}`)">
            <td>{{ row.kod }}</td>
            <td>{{ row.ad }}</td>
            <td>{{ row.birim || '—' }}</td>
            <td>{{ grcText(row.surecId) || '—' }}</td>
            <td>{{ grcPersonName(row.sahipId) }}</td>
            <td><GrcToneChip :label="kvkkDurumLabel(row.durum)" /></td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-dialog v-model="createOpen" max-width="640">
      <v-card>
        <v-card-title>Yeni faaliyet</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-text-field v-model="draft.ad" label="Ad" variant="outlined" density="compact" />
          <v-text-field v-model="draft.birim" label="Birim" variant="outlined" density="compact" />
          <v-select v-model="draft.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="compact" clearable />
          <v-text-field v-model="draft.urunHizmet" label="Ürün veya hizmet" variant="outlined" density="compact" />
          <v-text-field v-model="draft.sistemOrtam" label="Sistem veya ortam" variant="outlined" density="compact" />
          <div v-if="kvkkCanManage()" class="text-caption text-medium-emphasis">Kayıt taslak açılır. Yayın karttan yapılır.</div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="createOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="createFaaliyet">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
