<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcRiskCanManage,
  grcRiskEnsureScores,
  grcRiskNotify,
  grcRiskNumber,
  grcRiskPersonTitle,
  grcRiskRecompute,
  grcRiskRequestAcceptance,
  grcRiskSaveScore,
  grcRiskStatusMap,
  grcRiskSyncControls,
} from '@/composables/useGrcRisk';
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
const riskId = computed(() => String(route.params.id || ''));
const loading = ref(true);
const saving = ref(false);
const errorText = ref('');
const risk = ref<GrcRow>({});
const scores = ref<GrcRow[]>([]);
const actions = ref<GrcRow[]>([]);
const history = ref<GrcRow[]>([]);
const maps = ref<Record<string, GrcRow>>({});
const people = ref<{ id: string; title: string }[]>([]);
const titleText = ref('');
const tipler = ref<GrcRow[]>([]);
const faaliyetler = ref<GrcRow[]>([]);
const olasiliklar = ref<GrcRow[]>([]);
const cevaplar = ref<GrcRow[]>([]);
const kabuller = ref<GrcRow[]>([]);
const surecler = ref<GrcRow[]>([]);
const kontroller = ref<GrcRow[]>([]);
const actionOpen = ref(false);
const closeOpen = ref(false);
const selected = ref<GrcRow | null>(null);
const closeNote = ref('');
const closeFile = ref<File[] | File | null>(null);
const draft = ref({ aciklama: '', birim: '', hedefTarih: '', sorumluId: '' });
const form = ref({
  tanim: '',
  kokNeden: '',
  birim: '',
  sorumluId: '',
  surecId: '',
  tipId: '',
  faaliyetId: '',
  kontrolIds: [] as string[],
  olasilikId: '',
  kalanOlasilikId: '',
  cevapId: '',
  kabulSeviyeId: '',
  durum: 'taslak',
});

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/risk' },
  { text: 'Risk kartı', disabled: true, href: '#' },
];

const closedId = computed(() => grcId(maps.value.kapali));
const talepId = computed(() => grcId(maps.value.talep));
const acikId = computed(() => grcId(maps.value.acik));
const extraOn = computed(() => Boolean((risk.value.faaliyetId as GrcRow)?.ekDegerlendirme));
const naturalScores = computed(() => scores.value.filter((row) => String(row.asama) === 'dogal' && !row.ekDegerlendirme));
const extraScores = computed(() => scores.value.filter((row) => String(row.asama) === 'dogal' && row.ekDegerlendirme));
const residualScores = computed(() => scores.value.filter((row) => String(row.asama) === 'kalan'));

function dogalCap(row: GrcRow): number | null {
  const match = naturalScores.value.find((item) => grcId(item.sinifId) === grcId(row.sinifId));
  return match ? grcRiskNumber(match.puan) : null;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcRiskStatusMap();
    people.value = await grcPeople();
    await grcRiskEnsureScores(riskId.value);
    risk.value = await grcGet('grc_riskler', riskId.value, true);
    if (Boolean((risk.value.faaliyetId as GrcRow)?.ekDegerlendirme)) {
      const classes = await grcList('grc_risk_etki_siniflari', 'skip=0&limit=20&expand=false');
      const current = await grcList('grc_risk_puanlar', `skip=0&limit=200&expand=false&filter=${encodeURIComponent(`riskId:eq:${riskId.value}`)}`);
      for (const sinif of classes) {
        const exists = current.some((row) => grcId(row.sinifId) === grcId(sinif) && row.ekDegerlendirme);
        if (!exists) {
          await grcCreate('grc_risk_puanlar', { riskId: riskId.value, sinifId: grcId(sinif), asama: 'dogal', puan: 1, ekDegerlendirme: true });
        }
      }
    }
    scores.value = await grcList('grc_risk_puanlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`riskId:eq:${riskId.value}`)}`);
    actions.value = await grcList('grc_risk_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`riskId:eq:${riskId.value}`)}`);
    const [tipRows, faaliyetRows, olasilikRows, cevapRows, kabulRows, surecRows, kontrolRows] = await Promise.all([
      grcList('grc_risk_tipleri'),
      grcList('grc_risk_faaliyetleri'),
      grcList('grc_risk_olasiliklar'),
      grcList('grc_risk_cevaplar'),
      grcList('grc_risk_kabul_seviyeleri'),
      grcList('grc_surecler'),
      grcList('grc_kontroller'),
    ]);
    tipler.value = tipRows;
    faaliyetler.value = faaliyetRows;
    olasiliklar.value = olasilikRows;
    cevaplar.value = cevapRows;
    kabuller.value = kabulRows;
    surecler.value = surecRows;
    kontroller.value = kontrolRows;
    titleText.value = await grcRiskPersonTitle(grcId(risk.value.sorumluId));
    form.value = {
      tanim: String(risk.value.tanim || ''),
      kokNeden: String(risk.value.kokNeden || ''),
      birim: String(risk.value.birim || ''),
      sorumluId: grcId(risk.value.sorumluId),
      surecId: grcId(risk.value.surecId),
      tipId: grcId(risk.value.tipId),
      faaliyetId: grcId(risk.value.faaliyetId),
      kontrolIds: Array.isArray(risk.value.kontrolIds) ? risk.value.kontrolIds.map((item) => grcId(item)).filter(Boolean) : [],
      olasilikId: grcId(risk.value.olasilikId),
      kalanOlasilikId: grcId(risk.value.kalanOlasilikId),
      cevapId: grcId(risk.value.cevapId),
      kabulSeviyeId: grcId(risk.value.kabulSeviyeId),
      durum: String(risk.value.durum || 'taslak'),
    };
    const hist = risk.value.__history;
    history.value = Array.isArray(hist) ? (hist as GrcRow[]) : [];
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Risk yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function saveCard() {
  saving.value = true;
  errorText.value = '';
  try {
    await grcUpdate('grc_riskler', riskId.value, {
      tanim: form.value.tanim.trim(),
      kokNeden: form.value.kokNeden.trim(),
      birim: form.value.birim.trim(),
      sorumluId: form.value.sorumluId || null,
      surecId: form.value.surecId || null,
      tipId: form.value.tipId || null,
      faaliyetId: form.value.faaliyetId || null,
      kontrolIds: form.value.kontrolIds,
      olasilikId: form.value.olasilikId || null,
      kalanOlasilikId: form.value.kalanOlasilikId || null,
      cevapId: form.value.cevapId || null,
      kabulSeviyeId: form.value.kabulSeviyeId || null,
      durum: form.value.durum,
    });
    await grcRiskSyncControls(riskId.value, form.value.kontrolIds);
    const faaliyet = faaliyetler.value.find((row) => grcId(row) === form.value.faaliyetId);
    if (faaliyet?.ekDegerlendirme) {
      const classes = await grcList('grc_risk_etki_siniflari', 'skip=0&limit=20&expand=false');
      const current = await grcList('grc_risk_puanlar', `skip=0&limit=200&expand=false&filter=${encodeURIComponent(`riskId:eq:${riskId.value}`)}`);
      for (const sinif of classes) {
        const exists = current.some((row) => grcId(row.sinifId) === grcId(sinif) && row.ekDegerlendirme);
        if (!exists) {
          await grcCreate('grc_risk_puanlar', { riskId: riskId.value, sinifId: grcId(sinif), asama: 'dogal', puan: 1, ekDegerlendirme: true });
        }
      }
    }
    const updated = await grcRiskRecompute(riskId.value);
    if (updated.kabulDurum === 'talep' && risk.value.kabulDurum !== 'talep') {
      await grcRiskRequestAcceptance(riskId.value);
    }
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kart yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function changeScore(row: GrcRow, value: number) {
  saving.value = true;
  try {
    await grcRiskSaveScore(row, value, String(row.asama) === 'kalan' ? dogalCap(row) : null);
    const updated = await grcRiskRecompute(riskId.value);
    if (updated.kabulDurum === 'talep' && risk.value.kabulDurum !== 'talep') {
      await grcRiskRequestAcceptance(riskId.value);
    }
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Puan yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function addAction() {
  if (!draft.value.aciklama.trim()) return;
  saving.value = true;
  try {
    await grcCreate('grc_risk_aksiyonlar', {
      riskId: riskId.value,
      aciklama: draft.value.aciklama.trim(),
      birim: draft.value.birim.trim(),
      hedefTarih: dateOnlyToUtcIso(draft.value.hedefTarih),
      sorumluId: draft.value.sorumluId || grcCurrentPersonId(),
      durumId: acikId.value,
      gecikmeli: false,
      kanitIds: [],
    });
    await grcRiskNotify(draft.value.sorumluId || grcCurrentPersonId(), 'Risk aksiyonu', draft.value.aciklama, `/apps/grc/risk/${riskId.value}`);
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
    await grcUpdate('grc_risk_aksiyonlar', grcId(selected.value), {
      durumId: talepId.value,
      kapanisNotu: closeNote.value.trim(),
      kanitIds: ids,
      redGerekce: '',
    });
    closeOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kapanış talebi yazılamadı.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(risk.kod || 'Risk kartı')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Risk yükleniyor.</div>
    <template v-else>
      <v-alert type="info" variant="tonal" class="mb-4">
        Doğal skor maksimum etki çarpı sıklıktır. Kalan puan aynı sınıfın doğal puanını aşamaz. Kalan seviye kabul eşiğinin üstündeyse ve cevap Kabul ise talep açılır.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text class="d-flex flex-column ga-3">
          <div class="d-flex flex-wrap ga-2">
            <v-chip variant="tonal">{{ risk.dogalSkor || 0 }} · {{ risk.dogalSeviye || 'Doğal yok' }}</v-chip>
            <v-chip variant="tonal">{{ risk.kalanSkor || 0 }} · {{ risk.kalanSeviye || 'Kalan yok' }}</v-chip>
            <v-chip variant="outlined">Kabul: {{ risk.kabulDurum || 'yok' }}</v-chip>
            <v-chip variant="outlined">{{ risk.durum }}</v-chip>
          </div>
          <div class="text-body-2">Sorumlu: {{ grcPersonName(risk.sorumluId) }}<span v-if="titleText"> · {{ titleText }}</span></div>
          <div class="text-caption text-medium-emphasis">Son güncelleme: {{ (risk.__lastUpdateInfo as GrcRow)?.timestamp || risk.__lastUpdateInfo || '—' }}</div>
          <v-textarea v-model="form.tanim" label="Tanım" variant="outlined" rows="2" :readonly="!grcRiskCanManage()" />
          <v-textarea v-model="form.kokNeden" label="Kök neden" variant="outlined" rows="2" :readonly="!grcRiskCanManage()" />
          <div class="d-flex flex-wrap ga-3">
            <v-text-field v-model="form.birim" label="Birim" variant="outlined" density="compact" :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.sorumluId" :items="people" item-title="title" item-value="id" label="Sorumlu" variant="outlined" density="compact" :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.durum" :items="[{ title: 'Taslak', value: 'taslak' }, { title: 'Yayında', value: 'yayinda' }, { title: 'Arşiv', value: 'arsiv' }]" label="Durum" variant="outlined" density="compact" :readonly="!grcRiskCanManage()" />
          </div>
          <div class="d-flex flex-wrap ga-3">
            <v-select v-model="form.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.tipId" :items="tipler" item-title="ad" item-value="__dataId" label="Tip" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.faaliyetId" :items="faaliyetler" item-title="ad" item-value="__dataId" label="Faaliyet" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
          </div>
          <v-select v-model="form.kontrolIds" :items="kontroller" item-title="ad" item-value="__dataId" label="Kontroller" variant="outlined" density="compact" multiple chips :readonly="!grcRiskCanManage()" />
          <div class="d-flex flex-wrap ga-3">
            <v-select v-model="form.olasilikId" :items="olasiliklar" item-title="ad" item-value="__dataId" label="Doğal sıklık" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.kalanOlasilikId" :items="olasiliklar" item-title="ad" item-value="__dataId" label="Kalan sıklık" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.cevapId" :items="cevaplar" item-title="ad" item-value="__dataId" label="Cevap" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
            <v-select v-model="form.kabulSeviyeId" :items="kabuller" item-title="ad" item-value="__dataId" label="Kabul seviyesi" variant="outlined" density="compact" clearable :readonly="!grcRiskCanManage()" />
          </div>
          <div v-if="grcRiskCanManage()">
            <v-btn color="primary" :loading="saving" @click="saveCard">Kartı kaydet</v-btn>
          </div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Etki puanları</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Sınıf</th>
              <th>Doğal</th>
              <th>Kalan</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in naturalScores" :key="grcId(row)">
              <td>{{ grcText(row.sinifId) }}</td>
              <td>
                <v-text-field
                  :model-value="row.puan"
                  type="number"
                  min="1"
                  max="5"
                  density="compact"
                  variant="outlined"
                  hide-details
                  style="max-width: 90px"
                  :readonly="!grcRiskCanManage()"
                  @change="changeScore(row, Number(($event.target as HTMLInputElement).value))"
                />
              </td>
              <td>
                <v-text-field
                  v-if="residualScores.find((item) => grcId(item.sinifId) === grcId(row.sinifId))"
                  :model-value="residualScores.find((item) => grcId(item.sinifId) === grcId(row.sinifId))?.puan"
                  type="number"
                  min="1"
                  max="5"
                  density="compact"
                  variant="outlined"
                  hide-details
                  style="max-width: 90px"
                  :readonly="!grcRiskCanManage()"
                  @change="changeScore(residualScores.find((item) => grcId(item.sinifId) === grcId(row.sinifId)) as GrcRow, Number(($event.target as HTMLInputElement).value))"
                />
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card v-if="extraOn" variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Ek değerlendirme</v-card-title>
        <v-card-text class="text-body-2 mb-2">Faaliyet ek değerlendirme istiyor. Bu satırlar ana skora girmez; kartta ayrıca durur.</v-card-text>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr><th>Sınıf</th><th>Puan</th></tr>
          </thead>
          <tbody>
            <tr v-for="row in extraScores" :key="grcId(row)">
              <td>{{ grcText(row.sinifId) }}</td>
              <td>
                <v-text-field
                  :model-value="row.puan"
                  type="number"
                  min="1"
                  max="5"
                  density="compact"
                  variant="outlined"
                  hide-details
                  style="max-width: 90px"
                  :readonly="!grcRiskCanManage()"
                  @change="changeScore(row, Number(($event.target as HTMLInputElement).value))"
                />
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <div class="d-flex align-center mb-3">
        <div class="text-subtitle-1">Aksiyonlar</div>
        <v-spacer />
        <v-btn v-if="grcRiskCanManage()" size="small" color="primary" @click="actionOpen = true">Aksiyon ekle</v-btn>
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
              <td colspan="7" class="text-medium-emphasis">Bu riskte aksiyon yok.</td>
            </tr>
            <tr v-for="row in actions" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
              <td><GrcToneChip :label="grcText(row.durumId)" /></td>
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
          <div>1. Risk açılır ve etki puanları yazılır.</div>
          <div>2. Kontroller bağlanır; kalan skor tavanı doğal puandır.</div>
          <div>3. Cevap Kabul ve kalan seviye eşiğin üstündeyse kabul talebi açılır.</div>
          <div>4. Aksiyon kapanışı sorumlunun yöneticisi onaylar. Yönetici yoksa GRC Risk bakar. Yonetim de onaylar.</div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Tarihçe</v-card-title>
        <v-card-text>
          <div v-if="history.length === 0" class="text-medium-emphasis">Tarihçe satırı yok.</div>
          <div v-for="(item, index) in history" :key="index" class="text-body-2 mb-1">{{ item.timestamp || 'Kayıt' }}</div>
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
