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
  grcDeleteKontrolKaydi,
  grcDurumLabel,
  grcGet,
  grcId,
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
const findings = ref<{ id: string; kod: string; ozet: string; kaynak: 'ic' | 'id'; durum: string; href: string }[]>([]);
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

async function loadFindings() {
  const rows: { id: string; kod: string; ozet: string; kaynak: 'ic' | 'id'; durum: string; href: string }[] = [];
  try {
    const ic = await grcList('grc_ic_bulgular', 'skip=0&limit=200&expand=true');
    for (const row of ic.filter((item) => grcId(item.kontrolId) === controlId.value)) {
      rows.push({
        id: grcId(row),
        kod: String(row.kod || ''),
        ozet: String(row.ozet || ''),
        kaynak: 'ic',
        durum: grcText(row.durumId) || '—',
        href: `/apps/grc/ic/${grcId(row)}`,
      });
    }
  } catch {
    // İç kontrol bulgusu bu kullanıcıya kapalı olabilir.
  }
  try {
    const audit = await grcList('grc_id_bulgular', 'skip=0&limit=200&expand=true');
    for (const row of audit.filter((item) => grcId(item.kontrolId) === controlId.value)) {
      rows.push({
        id: grcId(row),
        kod: String(row.kod || ''),
        ozet: String(row.ozet || ''),
        kaynak: 'id',
        durum: grcText(row.durumId) || '—',
        href: `/apps/grc/id/${grcId(row)}`,
      });
    }
  } catch {
    // İç denetim bulgusu bu kullanıcıya kapalı olabilir.
  }
  findings.value = rows;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    control.value = await grcGet('grc_kontroller', controlId.value);
    if (canWrite.value) await loadLookups();
    await loadFindings();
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
    await grcDeleteKontrolKaydi(controlId.value);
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
      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>Bulgular</v-card-title>
        <v-card-text class="text-body-2 text-medium-emphasis pt-0">
          Bu kontrole bağlı iç kontrol ve iç denetim kayıtları. Yeni bulgu ilgili listeden açılır.
        </v-card-text>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Özet</th>
              <th>Kaynak</th>
              <th>Durum</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="findings.length === 0"><td colspan="5" class="text-medium-emphasis">Bu kontrole bağlı görünen bulgu yok.</td></tr>
            <tr v-for="row in findings" :key="`${row.kaynak}-${row.id}`" class="cursor-pointer" @click="navigateTo(row.href)">
              <td>{{ row.kod }}</td>
              <td>{{ row.ozet }}</td>
              <td>{{ row.kaynak === 'ic' ? 'İç kontrol' : 'İç denetim' }}</td>
              <td><GrcToneChip :label="row.durum" /></td>
              <td class="text-end" @click.stop>
                <v-btn icon size="small" variant="text" title="Görüntüle" @click="navigateTo(row.href)">
                  <v-icon size="18">mdi-eye-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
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
          {{ control.kod }} {{ control.ad }} kaydı silinecek. Bulgu, risk veya akış bağlıysa silinmez.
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
