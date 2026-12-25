<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  gidCanManage,
  gidClearDelay,
  gidNotify,
  gidRecomputeFinding,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcCreate,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcGet,
  grcId,
  grcList,
  grcPeople,
  grcPersonName,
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
const delayOpen = ref(false);
const saving = ref(false);
const selected = ref<GrcRow | null>(null);
const closeNote = ref('');
const closeFile = ref<File[] | File | null>(null);
const delayNote = ref('');
const draft = ref({ aciklama: '', birim: '', aksiyonTarihi: '', sorumluId: '', btUyum: false, denetciAciklama: '' });
const people = ref<{ id: string; title: string }[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulgusu', disabled: true, href: '#' },
];

const closedId = computed(() => grcId(maps.value.action.kapali));
const talepId = computed(() => grcId(maps.value.action.talep));
const acikId = computed(() => grcId(maps.value.action.acik));

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await gidStatusMaps();
    people.value = await grcPeople();
    finding.value = await grcGet('grc_id_bulgular', findingId.value, true);
    actions.value = await grcList('grc_id_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId.value}`)}`);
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
    await grcCreate('grc_id_aksiyonlar', {
      bulguId: findingId.value,
      aciklama: draft.value.aciklama.trim(),
      birim: draft.value.birim.trim(),
      aksiyonTarihi: dateOnlyToUtcIso(draft.value.aksiyonTarihi),
      atanmaTarihi: new Date().toISOString(),
      sorumluId: draft.value.sorumluId || grcCurrentPersonId(),
      btUyum: draft.value.btUyum,
      denetciAciklama: draft.value.denetciAciklama.trim(),
      durumId: acikId.value,
      gecikmeli: false,
      kanitIds: [],
    });
    await gidNotify(draft.value.sorumluId || grcCurrentPersonId(), 'İç denetim aksiyonu', String(draft.value.aciklama), `/apps/grc/id/${findingId.value}`);
    await gidRecomputeFinding(findingId.value);
    actionOpen.value = false;
    draft.value = { aciklama: '', birim: '', aksiyonTarihi: '', sorumluId: '', btUyum: false, denetciAciklama: '' };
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
    await grcUpdate('grc_id_aksiyonlar', grcId(selected.value), {
      durumId: talepId.value,
      kapanisNotu: closeNote.value.trim(),
      kanitIds: ids,
      redGerekce: '',
    });
    await gidNotify(grcCurrentPersonId(), 'Denetim kapanış talebi', String(selected.value.aciklama || ''), '/apps/grc/id/onay');
    await gidRecomputeFinding(findingId.value);
    closeOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kapanış talebi yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function openDelay(row: GrcRow) {
  selected.value = row;
  delayNote.value = '';
  delayOpen.value = true;
}

async function clearDelay() {
  if (!selected.value) return;
  if (!delayNote.value.trim()) {
    errorText.value = 'Gecikmeyi indirmek için gerekçe yazın.';
    return;
  }
  saving.value = true;
  try {
    await gidClearDelay(grcId(selected.value), findingId.value, delayNote.value);
    delayOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Gecikme indirilemedi.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(finding.kod || 'Denetim bulgusu')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Bulgu yükleniyor.</div>
    <template v-else>
      <v-alert type="info" variant="tonal" class="mb-4">
        Kapanışı GRC İç Denetim onaylar. Yonetim de onaylayabilir. Gecikme, aksiyon kapanınca veya gerekçe yazılınca iner.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text>
          <div class="text-h6 mb-2">{{ finding.ozet }}</div>
          <p class="text-body-2">{{ finding.kriter || 'Kriter yok.' }}</p>
          <p class="text-body-2">{{ finding.aciklama || 'Açıklama yok.' }}</p>
          <div class="d-flex flex-wrap ga-2 mt-3">
            <v-chip variant="tonal">{{ grcText(finding.durumId) || 'Durum yok' }}</v-chip>
            <v-chip v-if="finding.gecikmeli" color="warning" variant="tonal">Gecikmeli</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.grupId) || 'Grup yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.riskSeviyeId) || 'Risk yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.denetimId) || 'Denetim yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.surecId) || 'Süreç yok' }}</v-chip>
          </div>
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(finding.sahipId) }}</div>
          <div class="text-body-2">Öneri: {{ grcText(finding.oneriId) || '—' }} · Risk açıklaması: {{ grcText(finding.riskAciklamaId) || '—' }}</div>
        </v-card-text>
      </v-card>

      <div class="d-flex align-center mb-3">
        <div class="text-subtitle-1">Aksiyonlar</div>
        <v-spacer />
        <v-btn v-if="gidCanManage()" size="small" color="primary" @click="actionOpen = true">Aksiyon ekle</v-btn>
      </div>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Açıklama</th>
              <th>Birim</th>
              <th>Sorumlu</th>
              <th>Tarih</th>
              <th>BT uyum</th>
              <th>Durum</th>
              <th>Gecikme</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="actions.length === 0">
              <td colspan="9" class="text-medium-emphasis">Bu bulguda aksiyon yok. Durum Açık kalır.</td>
            </tr>
            <tr v-for="row in actions" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ row.birim || '—' }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.aksiyonTarihi) || '—' }}</td>
              <td>{{ row.btUyum ? 'Evet' : 'Hayır' }}</td>
              <td><GrcToneChip :label="grcText(row.durumId)" /></td>
              <td>
                <GrcToneChip v-if="grcDelayDays(row.aksiyonTarihi, grcActionClosed(row, closedId) || Boolean(row.gecikmeGerekce))" :label="`${grcDelayDays(row.aksiyonTarihi, grcActionClosed(row, closedId) || Boolean(row.gecikmeGerekce))} gün`" />
                <span v-else>—</span>
              </td>
              <td class="text-no-wrap">
                <v-btn
                  v-if="!grcActionClosed(row, closedId) && grcId(row.durumId) !== talepId"
                  size="small"
                  variant="tonal"
                  class="mr-2"
                  @click="openClose(row)"
                >
                  Kapanış iste
                </v-btn>
                <v-btn
                  v-if="gidCanManage() && row.gecikmeli"
                  size="small"
                  variant="text"
                  @click="openDelay(row)"
                >
                  Gecikmeyi indir
                </v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Akış</v-card-title>
        <v-card-text>
          <div>1. Denetim bulgusu açılır.</div>
          <div>2. Aksiyon birime ve sorumluya atanır.</div>
          <div>3. Sorumlu kanıt yükler ve kapanış ister.</div>
          <div>4. GRC İç Denetim onaylar veya reddeder. Yonetim de onaylayabilir.</div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Tarihçe</v-card-title>
        <v-card-text>
          <div v-if="history.length === 0" class="text-medium-emphasis">Tarihçe satırı yok.</div>
          <div v-for="(item, index) in history" :key="index" class="text-body-2 mb-1">
            {{ item.timestamp || 'Kayıt' }}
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
          <v-text-field v-model="draft.aksiyonTarihi" label="Aksiyon tarihi" type="date" variant="outlined" density="compact" />
          <v-select v-model="draft.sorumluId" :items="people" item-title="title" item-value="id" label="Sorumlu" variant="outlined" density="compact" clearable />
          <v-switch v-model="draft.btUyum" label="BT uyum" color="primary" hide-details />
          <v-textarea v-model="draft.denetciAciklama" label="Denetçi açıklaması" variant="outlined" rows="2" />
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

    <v-dialog v-model="delayOpen" max-width="520">
      <v-card>
        <v-card-title>Gecikmeyi indir</v-card-title>
        <v-card-text>
          <v-textarea v-model="delayNote" label="Gerekçe" variant="outlined" rows="3" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="delayOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="clearDelay">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
