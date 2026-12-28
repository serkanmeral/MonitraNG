<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcIcAiPanel from '@/components/apps/grc/GrcIcAiPanel.vue';
import GrcIcBulguDialog from '@/components/apps/grc/GrcIcBulguDialog.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcActionDeleteBlock,
  grcActionEvidenceIds,
  grcActionIsOpen,
  grcCanDeleteAksiyon,
  grcCanDeleteBulgu,
  grcActionClosed,
  grcActionDelayDays,
  grcCanManage,
  grcCanManagerJob,
  grcCanRequestClose,
  grcCreate,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcDeleteIcAksiyon,
  grcDeleteIcBulgu,
  grcEvidenceHref,
  grcEvidenceLabel,
  grcEvidenceTitles,
  grcGet,
  grcHistoryOp,
  grcHistoryWhen,
  grcHistoryWho,
  grcId,
  grcList,
  grcManagerOf,
  grcNotify,
  grcPeople,
  grcPersonName,
  grcRecomputeFinding,
  grcSaveIcDelay,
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
const konular = ref<GrcRow[]>([]);
const riskler = ref<GrcRow[]>([]);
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
const draft = ref({ aciklama: '', birim: '', hedefTarih: '', sorumluId: '' });
const people = ref<{ id: string; title: string }[]>([]);
const evidenceTitles = ref<Record<string, string>>({});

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
const canWrite = computed(() => grcCanManage());
const canDelete = computed(() => grcCanDeleteBulgu());
const canDeleteAction = computed(() => grcCanDeleteAksiyon());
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
  const [konuRows, riskRows, surecRows, kontrolRows] = await Promise.all([
    grcList('grc_ic_konular'),
    grcList('grc_ic_risk_seviyeleri'),
    grcList('grc_surecler', 'skip=0&limit=500&expand=false&sort=kod'),
    grcList('grc_kontroller', 'skip=0&limit=500&expand=false&sort=kod'),
  ]);
  konular.value = konuRows;
  riskler.value = riskRows;
  surecler.value = surecRows;
  kontroller.value = kontrolRows;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcStatusMaps();
    people.value = await grcPeople();
    finding.value = await grcGet('grc_ic_bulgular', findingId.value, true);
    actions.value = await grcList('grc_ic_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId.value}`)}`);
    evidenceTitles.value = await grcEvidenceTitles(actions.value.flatMap((row) => grcActionEvidenceIds(row)));
    const hist = finding.value.__history;
    history.value = Array.isArray(hist) ? (hist as GrcRow[]) : [];
    canDelay.value = await grcCanManagerJob('ic');
    if (canWrite.value) await loadLookups();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function openCreateAction() {
  editingAction.value = null;
  draft.value = { aciklama: '', birim: '', hedefTarih: '', sorumluId: '' };
  actionOpen.value = true;
}

function openEditAction(row: GrcRow) {
  if (!grcActionIsOpen(row, closedId.value, talepId.value)) return;
  editingAction.value = row;
  draft.value = {
    aciklama: String(row.aciklama || ''),
    birim: String(row.birim || ''),
    hedefTarih: grcDay(row.hedefTarih),
    sorumluId: grcId(row.sorumluId),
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
      await grcUpdate('grc_ic_aksiyonlar', grcId(editingAction.value), {
        aciklama: draft.value.aciklama.trim(),
        birim: draft.value.birim.trim(),
        hedefTarih: dateOnlyToUtcIso(draft.value.hedefTarih),
        sorumluId: sorumlu,
      });
      if (sorumlu && sorumlu !== previous) {
        await grcNotify(sorumlu, 'İç kontrol aksiyonu', String(draft.value.aciklama), `/apps/grc/ic/${findingId.value}`);
      }
    } else {
      await grcCreate('grc_ic_aksiyonlar', {
        bulguId: findingId.value,
        aciklama: draft.value.aciklama.trim(),
        birim: draft.value.birim.trim(),
        hedefTarih: dateOnlyToUtcIso(draft.value.hedefTarih),
        sorumluId: sorumlu,
        durumId: acikId.value,
        gecikmeli: false,
        kanitIds: [],
      });
      await grcNotify(sorumlu, 'İç kontrol aksiyonu', String(draft.value.aciklama), `/apps/grc/ic/${findingId.value}`);
    }
    await grcRecomputeFinding(findingId.value);
    actionOpen.value = false;
    editingAction.value = null;
    draft.value = { aciklama: '', birim: '', hedefTarih: '', sorumluId: '' };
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
    await grcDeleteIcAksiyon(grcId(deletingAction.value), findingId.value, closedId.value, talepId.value);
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
  if (!grcCanRequestClose(row) || !grcActionIsOpen(row, closedId.value, talepId.value)) return;
  selected.value = row;
  closeNote.value = '';
  closeFile.value = null;
  closeOpen.value = true;
}

async function requestClose() {
  if (!selected.value) return;
  if (!grcCanRequestClose(selected.value)) {
    errorText.value = 'Kapanışı yalnız aksiyon sorumlusu isteyebilir.';
    return;
  }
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

function openDelay(row: GrcRow) {
  if (!canDelay.value) return;
  selected.value = row;
  delayNote.value = String(row.gecikmeGerekce || '');
  delayDaysDraft.value = delayDays(row) || grcDelayDays(row.hedefTarih, false);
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
    await grcSaveIcDelay(grcId(selected.value), findingId.value, Number(delayDaysDraft.value), delayNote.value);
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
    await grcDeleteIcBulgu(findingId.value);
    await navigateTo('/apps/grc/ic');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu silinemedi.';
    deleteOpen.value = false;
  } finally {
    savingDelete.value = false;
  }
}

function statusLabel(row: GrcRow): string {
  return grcText(row.durumId) || '—';
}

function delayDays(row: GrcRow): number {
  return grcActionDelayDays(row, row.hedefTarih, grcActionClosed(row, closedId.value));
}

function actionDeleteHint(row: GrcRow): string {
  return grcActionDeleteBlock(row, closedId.value, talepId.value);
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(finding.kod || 'Bulgu')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Bulgu yükleniyor.</div>
    <template v-else>
      <div class="d-flex flex-wrap ga-2 justify-end mb-3">
        <v-btn variant="outlined" to="/apps/grc/ic">Listeye dön</v-btn>
        <v-btn variant="outlined" to="/apps/grc/ic/onay">Onay kutusu</v-btn>
        <v-btn v-if="canWrite" color="primary" @click="dialogOpen = true">Düzenle</v-btn>
        <v-btn v-if="canDelete" color="error" variant="outlined" @click="deleteOpen = true">Sil</v-btn>
      </div>
      <v-alert type="info" variant="tonal" class="mb-4">
        Durum aksiyonlardan gelir. Kapanış için sorumlu kanıt yükler ve talep eder; onay ayrı kutudadır.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text>
          <div class="text-h6 mb-2">{{ finding.ozet }}</div>
          <p class="text-body-2">{{ finding.aciklama || 'Açıklama yok.' }}</p>
          <div class="d-flex flex-wrap ga-2 mt-3">
            <GrcToneChip :label="grcText(finding.durumId) || 'Durum yok'" />
            <v-chip v-if="finding.gecikmeli" color="warning" variant="tonal">Gecikmeli</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.konuId) || 'Konu yok' }}</v-chip>
            <v-chip variant="outlined">{{ grcText(finding.riskSeviyeId) || 'Risk yok' }}</v-chip>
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
          <div class="text-body-2 mt-3">Sahip: {{ grcPersonName(finding.sahipId) }} · Birim: {{ finding.birim || '—' }}</div>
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
              <th>Sorumlu</th>
              <th>Hedef</th>
              <th>Durum</th>
              <th>Gecikme</th>
              <th>Kanıt / not</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="actions.length === 0">
              <td colspan="8" class="text-medium-emphasis">Bu bulguda aksiyon yok. Durum Açık kalır.</td>
            </tr>
            <tr v-for="row in actions" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
              <td><GrcToneChip :label="statusLabel(row)" /></td>
              <td>
                <GrcToneChip v-if="delayDays(row)" :label="`${delayDays(row)} gün`" />
                <span v-else-if="row.gecikmeGerekce">{{ row.gecikmeGerekce }}</span>
                <span v-else>—</span>
              </td>
              <td>
                <div v-if="row.kapanisNotu" class="text-body-2">{{ row.kapanisNotu }}</div>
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
                <span v-if="!row.kapanisNotu && !row.redGerekce && grcActionEvidenceIds(row).length === 0">—</span>
              </td>
              <td class="text-no-wrap">
                <v-btn
                  v-if="grcActionIsOpen(row, closedId, talepId) && grcCanRequestClose(row)"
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
                  v-if="canDelay && (row.gecikmeli || delayDays(row) || row.hedefTarih)"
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
          <div>1. Bulgu açılır.</div>
          <div>2. Aksiyon atanır; sorumlu bilgilendirilir.</div>
          <div>3. Sorumlu kanıt yükler ve kapanış ister.</div>
          <div>4. Bulgu sahibinin yöneticisi onaylar veya reddeder. Yönetici yoksa manager kullanıcıları ve seçilen gruplar bakar.</div>
        </v-card-text>
      </v-card>

      <GrcIcAiPanel kaynak-turu="bulgu" :kaynak-id="findingId" :jobs="aiJobs" @accepted="load" />

      <v-card variant="outlined" class="rounded-lg mt-4">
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

    <GrcIcBulguDialog
      v-model="dialogOpen"
      :record="finding"
      :konular="konular"
      :riskler="riskler"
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
          <v-text-field v-model="draft.hedefTarih" label="Hedef tarih" type="date" variant="outlined" density="compact" />
          <v-select v-model="draft.sorumluId" :items="people" item-title="title" item-value="id" label="Sorumlu" variant="outlined" density="compact" clearable />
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

    <v-dialog v-model="delayOpen" max-width="520">
      <v-card>
        <v-card-title>Gecikme günü</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <p class="text-body-2 text-medium-emphasis mb-0">
            Yazılmazsa gün tarihten hesaplanır. Elle yazılan gün için gerekçe zorunludur.
            Hesaplanan gün: {{ selected ? grcDelayDays(selected.hedefTarih, false) : 0 }}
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
