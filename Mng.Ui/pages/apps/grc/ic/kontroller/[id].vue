<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcKontrolCalismaPanel from '@/components/apps/grc/GrcKontrolCalismaPanel.vue';
import GrcKontrolDialog from '@/components/apps/grc/GrcKontrolDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import OcRichTextContent from '@/components/apps/operation-core/OcRichTextContent.client.vue';
import {
  grcCanDeleteKontrol,
  grcCanWriteKontrol,
  grcDelete,
  grcDurumLabel,
  grcGet,
  grcList,
  grcPersonName,
  grcSeviyeLabel,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const route = useRoute();
const controlId = computed(() => String(route.params.id || ''));
const loading = ref(true);
const errorText = ref('');
const control = ref<GrcRow>({});
const surecler = ref<GrcRow[]>([]);
const turler = ref<GrcRow[]>([]);
const sikliklar = ref<GrcRow[]>([]);
const dialogOpen = ref(false);
const deleteOpen = ref(false);
const savingDelete = ref(false);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic/kontroller' },
  { text: 'Kontrol kartı', disabled: true, href: '#' },
];

const jobs = [
  { value: 'kontrolUygulamasi', title: 'Kontrol uygulaması' },
  { value: 'sonucDegerlendirme', title: 'Sonuç değerlendirme' },
  { value: 'riskKontrolAnalizi', title: 'Risk / kontrol analizi' },
];

const canWrite = computed(() => grcCanWriteKontrol());
const canDelete = computed(() => grcCanDeleteKontrol());

async function loadLookups() {
  const [surecRows, turRows, siklikRows] = await Promise.all([
    grcList('grc_surecler', 'skip=0&limit=500&expand=false&sort=kod'),
    grcList('grc_kontrol_turleri', 'skip=0&limit=100&expand=false&sort=sira'),
    grcList('grc_kontrol_sikliklari', 'skip=0&limit=100&expand=false&sort=sira'),
  ]);
  surecler.value = surecRows;
  turler.value = turRows;
  sikliklar.value = siklikRows;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    control.value = await grcGet('grc_kontroller', controlId.value);
    if (canWrite.value) await loadLookups();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kontrol yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function confirmDelete() {
  savingDelete.value = true;
  errorText.value = '';
  try {
    await grcDelete('grc_kontroller', controlId.value);
    await navigateTo('/apps/grc/ic/kontroller');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kontrol silinemedi.';
    deleteOpen.value = false;
  } finally {
    savingDelete.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(control.kod || 'Kontrol')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Kontrol yükleniyor.</div>
    <template v-else>
      <div class="d-flex flex-wrap ga-2 justify-end mb-3">
        <v-btn variant="outlined" to="/apps/grc/ic/kontroller">Listeye dön</v-btn>
        <v-btn v-if="canWrite" color="primary" @click="dialogOpen = true">Düzenle</v-btn>
        <v-btn v-if="canDelete" color="error" variant="outlined" @click="deleteOpen = true">Sil</v-btn>
      </div>
      <v-card variant="outlined" class="rounded-lg">
        <v-card-text>
          <div class="text-h6 mb-2">{{ control.ad }}</div>
          <OcRichTextContent :html="String(control.aciklama || '')" empty-text="Açıklama yok." />
          <div class="d-flex flex-wrap ga-2 mt-3">
            <v-chip variant="outlined">{{ grcText(control.surecId) || 'Süreç yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(control.turId) || 'Tür yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(control.siklikId) || 'Sıklık yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcSeviyeLabel(control.seviye) }}</v-chip>
            <GrcToneChip :label="grcDurumLabel(control.durum)" />
          </div>
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(control.sahipId) }}</div>
        </v-card-text>
      </v-card>
      <GrcKontrolCalismaPanel :kontrol-id="controlId" :jobs="jobs" />
    </template>

    <GrcKontrolDialog
      v-model="dialogOpen"
      :record="control"
      :surecler="surecler"
      :turler="turler"
      :sikliklar="sikliklar"
      @saved="load"
    />

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Kontrolü sil</v-card-title>
        <v-card-text>
          {{ control.kod }} {{ control.ad }} kaydı silinecek. Bu işlem geri alınamaz.
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="deleteOpen = false">Vazgeç</v-btn>
          <v-btn color="error" :loading="savingDelete" @click="confirmDelete">Sil</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
