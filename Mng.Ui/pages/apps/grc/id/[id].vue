<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcIdBulguDialog from '@/components/apps/grc/GrcIdBulguDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  gidCanDeleteAksiyon,
  gidCanDeleteBulgu,
  gidCanManage,
  gidCanManagerJob,
  gidNotify,
  gidRecomputeFinding,
  gidSaveDelay,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcActionDelayDays,
  grcActionDeleteBlock,
  grcActionEvidenceIds,
  grcActionIsOpen,
  grcCanRequestClose,
  grcCreate,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcDeleteIdAksiyon,
  grcDeleteIdBulgu,
  grcEvidenceHref,
  grcEvidenceLabel,
  grcEvidenceTitles,
  grcGet,
  grcHistoryOp,
  grcHistoryWhen,
  grcHistoryWho,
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
const gruplar = ref<GrcRow[]>([]);
const riskler = ref<GrcRow[]>([]);
const denetimler = ref<GrcRow[]>([]);
const oneriler = ref<GrcRow[]>([]);
const riskAciklamalari = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const kontroller = ref<GrcRow[]>([]);
const maps = ref<{ finding: Record<string, GrcRow>; action: Record<string, GrcRow> }>({ finding: {}, action: {} });
const actionOpen = ref(false);
const closeOpen = ref(false);
const delayOpen = ref(false);
const dialogOpen = ref(false);
const deleteOpen = ref(false);
const actionDeleteOpen = ref(false);
const saving = ref(false);
const savingDelete = ref(false);
const savingActionDelete = ref(false);
const selected = ref<GrcRow | null>(null);
const editingAction = ref<GrcRow | null>(null);
const deletingAction = ref<GrcRow | null>(null);
const closeNote = ref('');
const closeFile = ref<File[] | File | null>(null);
const delayNote = ref('');
const delayDaysDraft = ref(0);
const canDelay = ref(false);
const draft = ref({ aciklama: '', birim: '', aksiyonTarihi: '', sorumluId: '', btUyum: false, denetciAciklama: '' });
const people = ref<{ id: string; title: string }[]>([]);
const evidenceTitles = ref<Record<string, string>>({});

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulgusu', disabled: true, href: '#' },
];

const closedId = computed(() => grcId(maps.value.action.kapali));
const talepId = computed(() => grcId(maps.value.action.talep));
const acikId = computed(() => grcId(maps.value.action.acik));
const canWrite = computed(() => gidCanManage());
const canDelete = computed(() => gidCanDeleteBulgu());
const canDeleteAction = computed(() => gidCanDeleteAksiyon());
const actionDialogTitle = computed(() => (editingAction.value ? 'Aksiyonu düzenle' : 'Aksiyon ekle'));
const processHref = computed(() => {
  const id = grcId(finding.value.surecId);
  return id ? `/apps/grc/ic/surecler/${id}` : '';
});
const controlHref = computed(() => {
  const id = grcId(finding.value.kontrolId);
  return id ? `/apps/grc/ic/kontroller/${id}` : '';
});

async function loadLookups() {
  const [grupRows, riskRows, denetimRows, oneriRows, aciklamaRows, surecRows, kontrolRows] = await Promise.all([
    grcList('grc_id_bulgu_gruplari'),
    grcList('grc_id_risk_seviyeleri'),
    grcList('grc_id_denetimler'),
    grcList('grc_id_oneriler'),
    grcList('grc_id_risk_aciklamalari'),
    grcList('grc_surecler', 'skip=0&limit=500&expand=false&sort=kod'),
    grcList('grc_kontroller', 'skip=0&limit=500&expand=false&sort=kod'),
  ]);
  gruplar.value = grupRows;
  riskler.value = riskRows;
  denetimler.value = denetimRows;
  oneriler.value = oneriRows;
  riskAciklamalari.value = aciklamaRows;
  surecler.value = surecRows;
  kontroller.value = kontrolRows;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await gidStatusMaps();
    people.value = await grcPeople();
    finding.value = await grcGet('grc_id_bulgular', findingId.value, true);
    actions.value = await grcList('grc_id_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId.value}`)}`);
    evidenceTitles.value = await grcEvidenceTitles(actions.value.flatMap((row) => grcActionEvidenceIds(row)));
    const hist = finding.value.__history;
    history.value = Array.isArray(hist) ? (hist as GrcRow[]) : [];
    canDelay.value = await gidCanManagerJob();
    if (canWrite.value) await loadLookups();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCreateAction() {
  editingAction.value = null;
  draft.value = { aciklama: '', birim: '', aksiyonTarihi: '', sorumluId: '', btUyum: false, denetciAciklama: '' };
  actionOpen.value = true;
}

function openEditAction(row: GrcRow) {
  if (!grcActionIsOpen(row, closedId.value, talepId.value)) return;
  editingAction.value = row;
  draft.value = {
    aciklama: String(row.aciklama || ''),
    birim: String(row.birim || ''),
    aksiyonTarihi: grcDay(row.aksiyonTarihi),
    sorumluId: grcId(row.sorumluId),
    btUyum: Boolean(row.btUyum),
    denetciAciklama: String(row.denetciAciklama || ''),
  };
  actionOpen.value = true;
}

function askDeleteAction(row: GrcRow) {
  deletingAction.value = row;
  actionDeleteOpen.value = true;
}

async function saveAction() {
  if (!draft.value.aciklama.trim()) return;
  saving.value = true;
  try {
    const sorumlu = draft.value.sorumluId || grcCurrentPersonId();
    if (editingAction.value) {
      const previous = grcId(editingAction.value.sorumluId);
      await grcUpdate('grc_id_aksiyonlar', grcId(editingAction.value), {
        aciklama: draft.value.aciklama.trim(),
        birim: draft.value.birim.trim(),
        aksiyonTarihi: dateOnlyToUtcIso(draft.value.aksiyonTarihi),
        sorumluId: sorumlu,
        btUyum: draft.value.btUyum,
        denetciAciklama: draft.value.denetciAciklama.trim(),
      });
      if (sorumlu && sorumlu !== previous) {
        await gidNotify(sorumlu, 'İç denetim aksiyonu', String(draft.value.aciklama), `/apps/grc/id/${findingId.value}`);
      }
    } else {
      await grcCreate('grc_id_aksiyonlar', {
        bulguId: findingId.value,
        aciklama: draft.value.aciklama.trim(),
        birim: draft.value.birim.trim(),
        aksiyonTarihi: dateOnlyToUtcIso(draft.value.aksiyonTarihi),
        atanmaTarihi: new Date().toISOString(),
        sorumluId: sorumlu,
        btUyum: draft.value.btUyum,
        denetciAciklama: draft.value.denetciAciklama.trim(),
        durumId: acikId.value,
        gecikmeli: false,
        kanitIds: [],
      });
      await gidNotify(sorumlu, 'İç denetim aksiyonu', String(draft.value.aciklama), `/apps/grc/id/${findingId.value}`);
    }
    await gidRecomputeFinding(findingId.value);
    actionOpen.value = false;
    editingAction.value = null;
    draft.value = { aciklama: '', birim: '', aksiyonTarihi: '', sorumluId: '', btUyum: false, denetciAciklama: '' };
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aksiyon yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function confirmDeleteAction() {
  if (!deletingAction.value) return;
  savingActionDelete.value = true;
  errorText.value = '';
  try {
    await grcDeleteIdAksiyon(grcId(deletingAction.value), findingId.value, closedId.value, talepId.value, gidRecomputeFinding);
    actionDeleteOpen.value = false;
    deletingAction.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aksiyon silinemedi.';
    actionDeleteOpen.value = false;
  } finally {
    savingActionDelete.value = false;
  }
}

function openClose(row: GrcRow) {
  if (!grcCanRequestClose(row, gidCanManage()) || !grcActionIsOpen(row, closedId.value, talepId.value)) return;
  selected.value = row;
  closeNote.value = '';
  closeFile.value = null;
  closeOpen.value = true;
}

async function requestClose() {
  if (!selected.value) return;
  if (!grcCanRequestClose(selected.value, gidCanManage())) {
    errorText.value = 'Kapanışı yalnız aksiyon sorumlusu isteyebilir.';
    return;
  }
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
  if (!canDelay.value) return;
  selected.value = row;
  delayNote.value = String(row.gecikmeGerekce || '');
  delayDaysDraft.value = delayDays(row) || grcDelayDays(row.aksiyonTarihi, false);
  delayOpen.value = true;
}

async function saveDelay() {
  if (!selected.value) return;
  if (!canDelay.value) {
    errorText.value = 'Gecikme gününü yönetici kullanıcı veya seçilen grup düzeltir.';
    return;
  }
  if (!delayNote.value.trim()) {
    errorText.value = 'Gecikme günü için gerekçe yazın.';
    return;
  }
  saving.value = true;
  try {
    await gidSaveDelay(grcId(selected.value), findingId.value, Number(delayDaysDraft.value), delayNote.value);
    delayOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Gecikme günü yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function confirmDelete() {
  savingDelete.value = true;
  errorText.value = '';
  try {
    await grcDeleteIdBulgu(findingId.value);
    await navigateTo('/apps/grc/id');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu silinemedi.';
    deleteOpen.value = false;
  } finally {
    savingDelete.value = false;
  }
}

function delayDays(row: GrcRow): number {
  return grcActionDelayDays(row, row.aksiyonTarihi, grcActionClosed(row, closedId.value));
}

function actionDeleteHint(row: GrcRow): string {
  return grcActionDeleteBlock(row, closedId.value, talepId.value);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(finding.kod || 'Denetim bulgusu')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Bulgu yükleniyor.</div>
    <template v-else>
      <div class="d-flex flex-wrap ga-2 justify-end mb-3">
        <v-btn variant="outlined" to="/apps/grc/id">Listeye dön</v-btn>
        <v-btn variant="outlined" to="/apps/grc/id/onay">Onay kutusu</v-btn>
        <v-btn v-if="canWrite" color="primary" @click="dialogOpen = true">Düzenle</v-btn>
        <v-btn v-if="canDelete" color="error" variant="outlined" @click="deleteOpen = true">Sil</v-btn>
      </div>
      <v-alert type="info" variant="tonal" class="mb-4">
        Kapanışı GRC İç Denetim onaylar. Yönetici yoksa manager kullanıcıları ve seçilen gruplar bakar. Gecikme günü tarihten hesaplanır; yönetici gerekçeyle düzeltebilir.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text>
          <div class="text-h6 mb-2">{{ finding.ozet }}</div>
          <p class="text-body-2">{{ finding.kriter || 'Kriter yok.' }}</p>
          <p class="text-body-2">{{ finding.aciklama || 'Açıklama yok.' }}</p>
          <div class="d-flex flex-wrap ga-2 mt-3">
            <GrcToneChip :label="grcText(finding.durumId) || 'Durum yok'" />
            <v-chip v-if="finding.gecikmeli" color="warning" variant="tonal">Gecikmeli</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.grupId) || 'Grup yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.riskSeviyeId) || 'Risk yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.denetimId) || 'Denetim yok' }}</v-chip>
            <v-chip
              variant="outlined"
              :class="{ 'cursor-pointer': processHref }"
              @click="processHref && navigateTo(processHref)"
            >
              {{ grcText(finding.surecId) || 'Süreç yok' }}
            </v-chip>
            <v-chip
              variant="outlined"
              :class="{ 'cursor-pointer': controlHref }"
              @click="controlHref && navigateTo(controlHref)"
            >
              {{ grcText(finding.kontrolId) || 'Kontrol yok' }}
            </v-chip>
          </div>
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(finding.sahipId) }}</div>
          <div class="text-body-2">Öneri: {{ grcText(finding.oneriId) || '—' }} · Risk açıklaması: {{ grcText(finding.riskAciklamaId) || '—' }}</div>
        </v-card-text>
      </v-card>

      <div class="d-flex align-center mb-3">
        <div class="text-subtitle-1">Aksiyonlar</div>
        <v-spacer />
        <v-btn v-if="canWrite" size="small" color="primary" @click="openCreateAction">Aksiyon ekle</v-btn>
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
              <th>Kanıt / not</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="actions.length === 0">
              <td colspan="10" class="text-medium-emphasis">Bu bulguda aksiyon yok. Durum Açık kalır.</td>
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
                <GrcToneChip v-if="delayDays(row)" :label="`${delayDays(row)} gün`" />
                <span v-else-if="row.gecikmeGerekce">{{ row.gecikmeGerekce }}</span>
                <span v-else>—</span>
              </td>
              <td>
                <div v-if="row.kapanisNotu" class="text-body-2">{{ row.kapanisNotu }}</div>
                <div v-if="row.denetciAciklama" class="text-body-2">{{ row.denetciAciklama }}</div>
                <div v-if="row.redGerekce" class="text-body-2 text-error">Red: {{ row.redGerekce }}</div>
                <div class="d-flex flex-wrap ga-1 mt-1">
                  <v-chip
                    v-for="kanitId in grcActionEvidenceIds(row)"
                    :key="kanitId"
                    size="small"
                    variant="tonal"
                    :to="grcEvidenceHref(kanitId)"
                  >
                    {{ grcEvidenceLabel(kanitId, evidenceTitles) }}
                  </v-chip>
                </div>
                <span v-if="!row.kapanisNotu && !row.denetciAciklama && !row.redGerekce && grcActionEvidenceIds(row).length === 0">—</span>
              </td>
              <td class="text-no-wrap">
                <v-btn
                  v-if="grcActionIsOpen(row, closedId, talepId) && grcCanRequestClose(row, gidCanManage())"
                  size="small"
                  variant="tonal"
                  class="mr-2"
                  @click="openClose(row)"
                >
                  Kapanış iste
                </v-btn>
                <v-btn
                  v-if="canWrite && grcActionIsOpen(row, closedId, talepId)"
                  size="small"
                  variant="text"
                  class="mr-2"
                  @click="openEditAction(row)"
                >
                  Düzenle
                </v-btn>
                <v-btn
                  v-if="canDeleteAction"
                  size="small"
                  variant="text"
                  color="error"
                  class="mr-2"
                  @click="askDeleteAction(row)"
                >
                  Sil
                </v-btn>
                <v-btn
                  v-if="canDelay && (row.gecikmeli || delayDays(row) || row.aksiyonTarihi)"
                  size="small"
                  variant="text"
                  @click="openDelay(row)"
                >
                  Gecikme günü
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
          <div>4. GRC İç Denetim onaylar veya reddeder. Yönetici yoksa manager kullanıcıları ve seçilen gruplar bakar.</div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Tarihçe</v-card-title>
        <v-card-text>
          <div v-if="history.length === 0" class="text-medium-emphasis">Tarihçe satırı yok.</div>
          <div v-for="(item, index) in history" :key="index" class="text-body-2 mb-1">
            {{ grcHistoryWhen(item) }}
            <span v-if="grcHistoryWho(item)"> · {{ grcHistoryWho(item) }}</span>
            · {{ grcHistoryOp(item) }}
          </div>
        </v-card-text>
      </v-card>
    </template>

    <GrcIdBulguDialog
      v-model="dialogOpen"
      :record="finding"
      :gruplar="gruplar"
      :riskler="riskler"
      :denetimler="denetimler"
      :oneriler="oneriler"
      :risk-aciklamalari="riskAciklamalari"
      :surecler="surecler"
      :kontroller="kontroller"
      @saved="load"
    />

    <v-dialog v-model="actionOpen" max-width="560">
      <v-card>
        <v-card-title>{{ actionDialogTitle }}</v-card-title>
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
          <v-btn color="primary" :loading="saving" @click="saveAction">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="actionDeleteOpen" max-width="480">
      <v-card>
        <v-card-title>Aksiyonu sil</v-card-title>
        <v-card-text>
          {{ deletingAction?.kod }} {{ deletingAction?.aciklama }} kaydı silinecek.
          Yalnız açık ve kanıtsız aksiyon silinir. Kapanış talebi, kapalı veya kanıtlı aksiyon durur.
          <div v-if="deletingAction && actionDeleteHint(deletingAction)" class="text-error mt-2">
            {{ actionDeleteHint(deletingAction) }}
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="actionDeleteOpen = false">Vazgeç</v-btn>
          <v-btn color="error" :loading="savingActionDelete" :disabled="Boolean(deletingAction && actionDeleteHint(deletingAction))" @click="confirmDeleteAction">Sil</v-btn>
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
        <v-card-title>Gecikme günü</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <p class="text-body-2 text-medium-emphasis mb-0">
            Yazılmazsa gün tarihten hesaplanır. Elle yazılan gün için gerekçe zorunludur.
            Hesaplanan gün: {{ selected ? grcDelayDays(selected.aksiyonTarihi, false) : 0 }}
          </p>
          <v-text-field v-model.number="delayDaysDraft" label="Gecikme günü" type="number" min="0" variant="outlined" density="compact" />
          <v-textarea v-model="delayNote" label="Gerekçe" variant="outlined" rows="3" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="delayOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveDelay">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="deleteOpen" max-width="480">
      <v-card>
        <v-card-title>Bulguyu sil</v-card-title>
        <v-card-text>
          {{ finding.kod }} {{ finding.ozet }} kaydı silinecek. Aksiyon veya akış bağlıysa silinmez.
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
