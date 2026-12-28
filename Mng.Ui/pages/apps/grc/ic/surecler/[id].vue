<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcSurecCizim from '@/components/apps/grc/GrcSurecCizim.client.vue';
import GrcSurecOneriPanel from '@/components/apps/grc/GrcSurecOneriPanel.vue';
import GrcSurecGecmis from '@/components/apps/grc/GrcSurecGecmis.vue';
import GrcSurecDialog from '@/components/apps/grc/GrcSurecDialog.vue';
import GrcSurecLibrary from '@/components/apps/grc/GrcSurecLibrary.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcCanDeleteSurec,
  grcCanWriteSurec,
  grcDelete,
  grcProcessDeleteBlock,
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
const processId = computed(() => String(route.params.id || ''));
const loading = ref(true);
const errorText = ref('');
const process = ref<GrcRow>({});
const surecler = ref<GrcRow[]>([]);
const controls = ref<GrcRow[]>([]);
const findings = ref<{ id: string; label: string; kaynak: 'ic' | 'id'; href: string; kod: string; ozet: string; durum: string }[]>([]);
const dialogOpen = ref(false);
const deleteOpen = ref(false);
const savingDelete = ref(false);
const tab = ref('akis');
const openVersionId = ref('');

function openVersion(id: string) {
  openVersionId.value = id;
  tab.value = 'akis';
}

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic/surecler' },
  { text: 'Süreç kartı', disabled: true, href: '#' },
];

const canWrite = computed(() => grcCanWriteSurec());
const canDelete = computed(() => grcCanDeleteSurec());

const related = computed(() => {
  const ids = Array.isArray(process.value.etkilenenSurecIds) ? process.value.etkilenenSurecIds : [];
  return ids
    .map((item) => ({ id: grcId(item), label: grcText(item) || surecler.value.find((row) => grcId(row) === grcId(item))?.ad || '' }))
    .filter((row) => row.id)
    .map((row) => ({ id: row.id, label: String(row.label || row.id) }));
});

const parentLabel = computed(() => grcText(process.value.ustSurecId) || '—');

const controlOptions = computed(() =>
  controls.value.map((row) => ({
    id: grcId(row),
    label: `${row.kod || ''} ${row.ad || ''}`.trim(),
    birinci: String(row.seviye || '') === 'birinci',
  })),
);

async function loadFindings() {
  const rows: { id: string; label: string; kaynak: 'ic' | 'id'; href: string; kod: string; ozet: string; durum: string }[] = [];
  try {
    const ic = await grcList('grc_ic_bulgular', 'skip=0&limit=200&expand=true');
    for (const row of ic.filter((item) => grcId(item.surecId) === processId.value)) {
      rows.push({
        id: grcId(row),
        label: `${row.kod || ''} ${row.ozet || ''}`.trim(),
        kaynak: 'ic',
        href: `/apps/grc/ic/${grcId(row)}`,
        kod: String(row.kod || ''),
        ozet: String(row.ozet || ''),
        durum: grcText(row.durumId) || '—',
      });
    }
  } catch {
    // İç kontrol bulgusu bu kullanıcıya kapalı olabilir.
  }
  try {
    const audit = await grcList('grc_id_bulgular', 'skip=0&limit=200&expand=true');
    for (const row of audit.filter((item) => grcId(item.surecId) === processId.value)) {
      rows.push({
        id: grcId(row),
        label: `${row.kod || ''} ${row.ozet || ''}`.trim(),
        kaynak: 'id',
        href: `/apps/grc/id/${grcId(row)}`,
        kod: String(row.kod || ''),
        ozet: String(row.ozet || ''),
        durum: grcText(row.durumId) || '—',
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
    process.value = await grcGet('grc_surecler', processId.value);
    const [surecRows, controlRows] = await Promise.all([
      grcList('grc_surecler', 'skip=0&limit=500&expand=true&sort=kod'),
      grcList('grc_kontroller', 'skip=0&limit=200&expand=true'),
    ]);
    surecler.value = surecRows;
    controls.value = controlRows.filter((row) => grcId(row.surecId) === processId.value);
    await loadFindings();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreç yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function confirmDelete() {
  savingDelete.value = true;
  errorText.value = '';
  try {
    const block = await grcProcessDeleteBlock(processId.value);
    if (block) throw new Error(block);
    await grcDelete('grc_surecler', processId.value);
    await navigateTo('/apps/grc/ic/surecler');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreç silinemedi.';
    deleteOpen.value = false;
  } finally {
    savingDelete.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(process.kod || 'Süreç')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Süreç yükleniyor.</div>
    <template v-else>
      <div class="d-flex flex-wrap ga-2 justify-end mb-3">
        <v-btn variant="outlined" to="/apps/grc/ic/surecler">Listeye dön</v-btn>
        <v-btn v-if="canWrite" color="primary" @click="dialogOpen = true">Düzenle</v-btn>
        <v-btn v-if="canDelete" color="error" variant="outlined" @click="deleteOpen = true">Sil</v-btn>
      </div>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text>
          <div class="text-h6 mb-2">{{ process.ad }}</div>
          <p class="text-body-2">{{ process.ozet || 'Özet yok.' }}</p>
          <div class="d-flex flex-wrap ga-2 mt-3">
            <GrcToneChip :label="grcDurumLabel(process.durum)" />
            <v-chip variant="outlined">Birim: {{ process.birim || '—' }}</v-chip>
            <v-chip variant="outlined">Üst süreç: {{ parentLabel }}</v-chip>
          </div>
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(process.sahipId) }}</div>
          <div class="d-flex flex-wrap align-center ga-2 mt-3">
            <span class="text-body-2">Etkilenen süreçler:</span>
            <v-chip
              v-for="row in related"
              :key="row.id"
              variant="tonal"
              class="cursor-pointer"
              @click="navigateTo(`/apps/grc/ic/surecler/${row.id}`)"
            >
              {{ row.label }}
            </v-chip>
            <span v-if="related.length === 0" class="text-body-2 text-medium-emphasis">—</span>
          </div>
        </v-card-text>
      </v-card>

      <v-tabs v-model="tab" density="compact" class="mb-4">
        <v-tab value="akis">Akış</v-tab>
        <v-tab value="kontroller">Kontroller</v-tab>
        <v-tab value="bulgular">Bulgular</v-tab>
        <v-tab value="dokumanlar">Dokümanlar</v-tab>
        <v-tab value="gecmis">Geçmiş</v-tab>
        <v-tab value="oneri">Öneri</v-tab>
      </v-tabs>

      <div v-show="tab === 'akis'">
        <GrcSurecCizim
          :surec-id="processId"
          :process-name="String(process.ad || process.kod || '')"
          :controls="controlOptions"
          :related="related"
          :findings="findings"
          :can-write="canWrite"
          :active="tab === 'akis'"
          :open-version-id="openVersionId"
        />
      </div>

      <GrcSurecGecmis v-if="tab === 'gecmis'" :surec-id="processId" @open="openVersion" />

      <v-card v-if="tab === 'kontroller'" variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Kontroller</v-card-title>
        <v-card-text class="text-body-2 text-medium-emphasis pt-0">
          Bu sürece bağlı kayıtlar Kontroller sayfasından gelir. Akış tuvali bu listeden seçilen kontrolü çizer.
        </v-card-text>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Ad</th>
              <th>Seviye</th>
              <th>Sahip</th>
              <th>Durum</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="controls.length === 0"><td colspan="6" class="text-medium-emphasis">Bu süreçte kontrol yok.</td></tr>
            <tr v-for="row in controls" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/ic/kontroller/${grcId(row)}`)">
              <td>{{ row.kod }}</td>
              <td>{{ row.ad }}</td>
              <td>{{ grcSeviyeLabel(row.seviye) }}</td>
              <td>{{ grcPersonName(row.sahipId) }}</td>
              <td><GrcToneChip :label="grcDurumLabel(row.durum)" /></td>
              <td class="text-end" @click.stop>
                <v-btn icon size="small" variant="text" title="Görüntüle" @click="navigateTo(`/apps/grc/ic/kontroller/${grcId(row)}`)">
                  <v-icon size="18">mdi-eye-outline</v-icon>
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card v-if="tab === 'bulgular'" variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Bulgular</v-card-title>
        <v-card-text class="text-body-2 text-medium-emphasis pt-0">
          Bu sürece bağlı iç kontrol ve iç denetim kayıtları. Yeni bulgu ilgili listeden açılır.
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
            <tr v-if="findings.length === 0"><td colspan="5" class="text-medium-emphasis">Bu süreçte görünen bulgu yok.</td></tr>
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

      <v-card v-if="tab === 'dokumanlar'" variant="outlined" class="rounded-lg mb-4">
        <GrcSurecLibrary :kod="String(process.kod || '')" :can-write="canWrite" />
      </v-card>

      <GrcSurecOneriPanel v-if="tab === 'oneri'" :surec-id="processId" @accepted="load" />
    </template>

    <GrcSurecDialog v-model="dialogOpen" :record="process" :surecler="surecler" @saved="load" />

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Süreci sil</v-card-title>
        <v-card-text>
          {{ process.kod }} {{ process.ad }} kaydı silinecek. Alt süreç, kontrol, bulgu, risk veya çizim bağlıysa silinmez. Klasör belgeler için durur.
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
