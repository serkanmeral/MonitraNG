<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcIcAiPanel from '@/components/apps/grc/GrcIcAiPanel.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcActionClosed,
  grcCanManage,
  grcCreate,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcGet,
  grcId,
  grcList,
  grcManagerOf,
  grcNotify,
  grcPeople,
  grcPersonName,
  grcRecomputeFinding,
  grcStatusMaps,
  grcText,
  grcUpdate,
  grcUploadEvidence,
  type GrcRow,
} from '@/composables/useGrcIc';
import { dateOnlyToUtcIso } from '@/utils/localDateTime';

definePageMeta({ layout: 'default' });

const route = useRoute();
const findingId = computed(() => String(route.params.id || ''));
const loading = ref(true);
const errorText = ref('');
const finding = ref<GrcRow>({});
const actions = ref<GrcRow[]>([]);
const history = ref<GrcRow[]>([]);
const maps = ref<{ finding: Record<string, GrcRow>; action: Record<string, GrcRow> }>({ finding: {}, action: {} });
const actionOpen = ref(false);
const closeOpen = ref(false);
const saving = ref(false);
const selected = ref<GrcRow | null>(null);
const closeNote = ref('');
const closeFile = ref<File[] | File | null>(null);
const draft = ref({ aciklama: '', birim: '', hedefTarih: '', sorumluId: '' });
const people = ref<{ id: string; title: string }[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Bulgu', disabled: true, href: '#' },
];

const aiJobs = [
  { value: 'duzelticiAksiyon', title: 'Düzeltici aksiyon' },
  { value: 'sonucDegerlendirme', title: 'Sonuç değerlendirme' },
  { value: 'eksiklikRaporu', title: 'Eksiklik raporu' },
];
const closedId = computed(() => grcId(maps.value.action.kapali));
const talepId = computed(() => grcId(maps.value.action.talep));
const acikId = computed(() => grcId(maps.value.action.acik));

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcStatusMaps();
    people.value = await grcPeople();
    finding.value = await grcGet('grc_ic_bulgular', findingId.value, true);
    actions.value = await grcList('grc_ic_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId.value}`)}`);
    const hist = finding.value.__history;
    history.value = Array.isArray(hist) ? (hist as GrcRow[]) : [];
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function addAction() {
  if (!draft.value.aciklama.trim()) return;
  saving.value = true;
  try {
    const created = await grcCreate('grc_ic_aksiyonlar', {
      bulguId: findingId.value,
      aciklama: draft.value.aciklama.trim(),
      birim: draft.value.birim.trim(),
      hedefTarih: dateOnlyToUtcIso(draft.value.hedefTarih),
      sorumluId: draft.value.sorumluId || grcCurrentPersonId(),
      durumId: acikId.value,
      gecikmeli: false,
      kanitIds: [],
    });
    const sorumlu = draft.value.sorumluId || grcCurrentPersonId();
    await grcNotify(sorumlu, 'İç kontrol aksiyonu', String(draft.value.aciklama), `/apps/grc/ic/${findingId.value}`);
    await grcRecomputeFinding(findingId.value);
    actionOpen.value = false;
    draft.value = { aciklama: '', birim: '', hedefTarih: '', sorumluId: '' };
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aksiyon yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function openClose(row: GrcRow) {
  selected.value = row;
  closeNote.value = '';
  closeFile.value = null;
  closeOpen.value = true;
}

async function requestClose() {
  if (!selected.value) return;
  saving.value = true;
  try {
    const files = Array.isArray(closeFile.value) ? closeFile.value : closeFile.value ? [closeFile.value] : [];
    if (!files.length) throw new Error('Kapanış için kanıt yükleyin.');
    const ids = [...((selected.value.kanitIds as string[]) || [])];
    for (const file of files) ids.push(await grcUploadEvidence(file));
    await grcUpdate('grc_ic_aksiyonlar', grcId(selected.value), {
      durumId: talepId.value,
      kapanisNotu: closeNote.value.trim(),
      kanitIds: ids,
      redGerekce: '',
    });
    const manager = await grcManagerOf(grcId(finding.value.sahipId));
    await grcNotify(manager, 'Kapanış talebi', String(selected.value.aciklama || ''), '/apps/grc/ic/onay');
    await grcRecomputeFinding(findingId.value);
    closeOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kapanış talebi yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function statusLabel(row: GrcRow): string {
  return grcText(row.durumId) || '—';
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(finding.kod || 'Bulgu')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Bulgu yükleniyor.</div>
    <template v-else>
      <v-alert type="info" variant="tonal" class="mb-4">
        Durum aksiyonlardan gelir. Kapanış için sorumlu kanıt yükler ve talep eder; onay ayrı kutudadır.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text>
          <div class="text-h6 mb-2">{{ finding.ozet }}</div>
          <p class="text-body-2">{{ finding.aciklama || 'Açıklama yok.' }}</p>
          <div class="d-flex flex-wrap ga-2 mt-3">
            <v-chip variant="tonal">{{ grcText(finding.durumId) || 'Durum yok' }}</v-chip>
            <v-chip v-if="finding.gecikmeli" color="warning" variant="tonal">Gecikmeli</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.konuId) || 'Konu yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.riskSeviyeId) || 'Risk yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.surecId) || 'Süreç yok' }}</v-chip>
          </div>
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(finding.sahipId) }} · Birim: {{ finding.birim || '—' }}</div>
        </v-card-text>
      </v-card>

      <div class="d-flex align-center mb-3">
        <div class="text-subtitle-1">Aksiyonlar</div>
        <v-spacer />
        <v-btn v-if="grcCanManage()" size="small" color="primary" @click="actionOpen = true">Aksiyon ekle</v-btn>
      </div>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Açıklama</th>
              <th>Sorumlu</th>
              <th>Hedef</th>
              <th>Durum</th>
              <th>Gecikme</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="actions.length === 0">
              <td colspan="7" class="text-medium-emphasis">Bu bulguda aksiyon yok. Durum Açık kalır.</td>
            </tr>
            <tr v-for="row in actions" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
              <td><GrcToneChip :label="statusLabel(row)" /></td>
              <td>
                <GrcToneChip v-if="grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))" :label="`${grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))} gün`" />
                <span v-else>—</span>
              </td>
              <td>
                <v-btn
                  v-if="!grcActionClosed(row, closedId) && grcId(row.durumId) !== talepId"
                  size="small"
                  variant="tonal"
                  @click="openClose(row)"
                >
                  Kapanış iste
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Akış</v-card-title>
        <v-card-text>
          <div>1. Bulgu açılır.</div>
          <div>2. Aksiyon atanır; sorumlu bilgilendirilir.</div>
          <div>3. Sorumlu kanıt yükler ve kapanış ister.</div>
          <div>4. Bulgu sahibinin yöneticisi onaylar veya reddeder. Yönetici yoksa GRC İç Kontrol bakar.</div>
        </v-card-text>
      </v-card>

      <GrcIcAiPanel kaynak-turu="bulgu" :kaynak-id="findingId" :jobs="aiJobs" @accepted="load" />

      <v-card variant="outlined" class="rounded-lg mt-4">
        <v-card-title>Tarihçe</v-card-title>
        <v-card-text>
          <div v-if="history.length === 0" class="text-medium-emphasis">Tarihçe satırı yok.</div>
          <div v-for="(item, index) in history" :key="index" class="text-body-2 mb-1">
            {{ item.timestamp || item.updatedAt || item.createdAt || 'Kayıt' }}
          </div>
        </v-card-text>
      </v-card>
    </template>

    <v-dialog v-model="actionOpen" max-width="560">
      <v-card>
        <v-card-title>Aksiyon ekle</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-textarea v-model="draft.aciklama" label="Açıklama" variant="outlined" rows="3" />
          <v-text-field v-model="draft.birim" label="Birim" variant="outlined" density="compact" />
          <v-text-field v-model="draft.hedefTarih" label="Hedef tarih" type="date" variant="outlined" density="compact" />
          <v-select v-model="draft.sorumluId" :items="people" item-title="title" item-value="id" label="Sorumlu" variant="outlined" density="compact" clearable />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="actionOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="addAction">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="closeOpen" max-width="560">
      <v-card>
        <v-card-title>Kapanış talebi</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <p class="text-body-2 text-medium-emphasis mb-0">Kanıt zorunludur. Dosya GRC Kanıtlar klasörüne gider.</p>
          <v-textarea v-model="closeNote" label="Kapanış notu" variant="outlined" rows="3" />
          <v-file-input v-model="closeFile" label="Kanıt" variant="outlined" density="compact" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="closeOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="requestClose">Talep et</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
