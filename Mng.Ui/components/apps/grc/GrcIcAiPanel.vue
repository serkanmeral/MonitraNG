<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue';
import {
  grcIcAiAccept,
  grcIcAiCanSee,
  grcIcAiDownloadReport,
  grcIcAiItemFields,
  grcIcAiJobLabel,
  grcIcAiParse,
  grcIcAiPublishReport,
  grcIcAiReportMarkdown,
  grcIcAiReject,
  grcIcAiSuggestStream,
  type GrcIcAiLogLine,
  type GrcIcAiReportDraft,
} from '@/composables/useGrcIcAi';
import { grcFindSameKontrol, grcGet, grcId, grcKontrolLabel, grcList, type GrcRow } from '@/composables/useGrcIc';

type ReviewItem = {
  key: string;
  selected: boolean;
  kontrolAd: string;
  kontrolAciklama: string;
  aksiyonAciklama: string;
  rapor: string;
};

type ReviewDraft = {
  baslik: string;
  ozet: string;
  rapor: string;
  maddeler: ReviewItem[];
};

const props = defineProps<{
  kaynakTuru: string;
  kaynakId: string;
  jobs: { value: string; title: string }[];
  hideJobSelect?: boolean;
}>();

const emit = defineEmits<{ accepted: [] }>();

const visible = computed(() => grcIcAiCanSee() && Boolean(props.kaynakId));
const loading = ref(false);
const working = ref(false);
const errorText = ref('');
const infoText = ref('');
const existingControls = ref<GrcRow[]>([]);
const processId = ref('');
const job = ref(props.jobs[0]?.value || '');
const rows = ref<GrcRow[]>([]);
const drafts = ref<Record<string, ReviewDraft>>({});
const acceptedDrafts = ref<Record<string, ReviewDraft>>({});
const openItem = ref<Record<string, string>>({});
const textOpen = ref(false);
const textRow = ref<GrcRow | null>(null);
const textTab = ref('maddeler');
const logOpen = ref(false);
const logRunning = ref(false);
const logError = ref('');
const logLines = ref<GrcIcAiLogLine[]>([]);
const logBox = ref<HTMLElement | null>(null);
const reportPageId = ref('');
const reportMarkdown = ref('');
const reportFilename = ref('eksiklik-raporu.md');

const pending = computed(() => rows.value.filter((row) => String(row.durum) === 'bekliyor' && String(row.isTuru) === job.value));
const accepted = computed(() => rows.value.filter((row) => String(row.durum) === 'kabul' && String(row.isTuru) === job.value).slice(0, 3));
const selectedJobTitle = computed(() => props.jobs.find((item) => item.value === job.value)?.title || job.value);

function newKey(): string {
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

function toItem(item: unknown): ReviewItem {
  return {
    key: newKey(),
    selected: true,
    ...grcIcAiItemFields(item),
  };
}

function parseDraft(value: unknown): ReviewDraft {
  const parsed = grcIcAiParse(value);
  const maddeler = Array.isArray(parsed.maddeler) ? parsed.maddeler.map(toItem) : [];
  return {
    baslik: String(parsed.baslik || ''),
    ozet: String(parsed.ozet || parsed.rapor || ''),
    rapor: String(parsed.rapor || ''),
    maddeler,
  };
}

function toDraft(row: GrcRow): ReviewDraft {
  return parseDraft(row.kabulJson || row.oneriJson);
}

function originalDraft(row: GrcRow): ReviewDraft {
  return parseDraft(row.oneriJson);
}

function prettyJson(value: unknown): string {
  const parsed = grcIcAiParse(value);
  if (parsed && Object.keys(parsed).length) return JSON.stringify(parsed, null, 2);
  return String(value || '');
}

function ensureDrafts() {
  const next = { ...drafts.value };
  for (const row of pending.value) {
    const id = grcId(row);
    if (!next[id]) {
      const draft = toDraft(row);
      if (String(row.isTuru) === 'kontrolNoktasi') markDuplicateItems(draft);
      next[id] = draft;
    }
  }
  drafts.value = next;
}

function draftOf(row: GrcRow): ReviewDraft {
  const id = grcId(row);
  if (!drafts.value[id]) {
    const draft = toDraft(row);
    if (String(row.isTuru) === 'kontrolNoktasi') markDuplicateItems(draft);
    drafts.value[id] = draft;
  }
  return drafts.value[id];
}

function selectedItems(row: GrcRow): ReviewItem[] {
  return draftOf(row).maddeler.filter((item) => item.selected);
}

function kpiOf(row: GrcRow) {
  const items = draftOf(row).maddeler;
  const selected = items.filter((item) => item.selected).length;
  return {
    total: items.length,
    selected,
    skipped: items.length - selected,
  };
}

function itemTitle(item: ReviewItem): string {
  return item.kontrolAd.trim() || item.kontrolAciklama.trim() || 'Adsız madde';
}

function itemPreview(item: ReviewItem): string {
  return item.kontrolAciklama.trim() || item.aksiyonAciklama.trim() || item.rapor.trim() || 'Açıklama yok.';
}

function itemName(item: ReviewItem): string {
  return item.kontrolAd.trim() || item.kontrolAciklama.trim();
}

function sameControl(item: ReviewItem): GrcRow | undefined {
  return grcFindSameKontrol(existingControls.value, processId.value, itemName(item));
}

function sameControlText(item: ReviewItem): string {
  const row = sameControl(item);
  return row ? `Bu madde mevcut kontrol ile aynı (${grcKontrolLabel(row)}).` : '';
}

function markDuplicateItems(draft: ReviewDraft) {
  for (const item of draft.maddeler) {
    if (sameControl(item)) item.selected = false;
  }
}

function isOpen(row: GrcRow, key: string): boolean {
  return openItem.value[grcId(row)] === key;
}

function toggleItem(row: GrcRow, key: string) {
  const id = grcId(row);
  openItem.value = { ...openItem.value, [id]: openItem.value[id] === key ? '' : key };
}

function openText(row: GrcRow) {
  textRow.value = row;
  textTab.value = String(row.durum) === 'kabul' ? 'kabul' : 'model';
  textOpen.value = true;
}

function buildKabulJson(row: GrcRow): string {
  const draft = draftOf(row);
  const maddeler = selectedItems(row).map((item) => ({
    kontrolAd: item.kontrolAd.trim(),
    kontrolAciklama: item.kontrolAciklama.trim(),
    aksiyonAciklama: item.aksiyonAciklama.trim(),
    rapor: item.rapor.trim(),
  }));
  return JSON.stringify({
    baslik: draft.baslik.trim(),
    ozet: draft.ozet.trim(),
    rapor: draft.rapor.trim(),
    maddeler,
  });
}

async function resolveProcessId(): Promise<string> {
  if (props.kaynakTuru === 'surec') return props.kaynakId;
  if (props.kaynakTuru === 'kontrol') {
    const control = await grcGet('grc_kontroller', props.kaynakId);
    return grcId(control.surecId);
  }
  if (props.kaynakTuru === 'bulgu') {
    try {
      const finding = await grcGet('grc_ic_bulgular', props.kaynakId);
      return grcId(finding.surecId);
    } catch {
      return '';
    }
  }
  return '';
}

async function loadExistingControls() {
  processId.value = await resolveProcessId();
  if (!processId.value) {
    existingControls.value = [];
    return;
  }
  const rows = await grcList('grc_kontroller', 'skip=0&limit=500&expand=false');
  existingControls.value = rows.filter((row) => grcId(row.surecId) === processId.value);
}

async function load() {
  if (!visible.value) return;
  loading.value = true;
  errorText.value = '';
  try {
    const all = await grcList('grc_ic_ai_oneriler', 'skip=0&limit=100&expand=false&sort=-__dataId');
    rows.value = all.filter((row) => String(row.kaynakTuru) === props.kaynakTuru && String(row.kaynakId) === props.kaynakId);
    await loadExistingControls();
    acceptedDrafts.value = {};
    ensureDrafts();
    for (const row of pending.value) {
      if (String(row.isTuru) !== 'kontrolNoktasi') continue;
      const draft = drafts.value[grcId(row)];
      if (draft) markDuplicateItems(draft);
    }
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Öneriler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function scrollLog() {
  await nextTick();
  if (logBox.value) logBox.value.scrollTop = logBox.value.scrollHeight;
}

function pushLog(line: GrcIcAiLogLine) {
  logLines.value = [...logLines.value, line];
  void scrollLog();
}

async function suggest() {
  if (!job.value) return;
  working.value = true;
  errorText.value = '';
  logError.value = '';
  logLines.value = [];
  logOpen.value = true;
  logRunning.value = true;
  pushLog({
    at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
    message: `Öneri isteği gönderildi. İş: ${selectedJobTitle.value}.`,
  });
  try {
    await grcIcAiSuggestStream(props.kaynakTuru, props.kaynakId, job.value, pushLog);
    pushLog({
      at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
      message: 'Öneri paneli yenileniyor.',
    });
    await load();
    pushLog({
      at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
      message: 'İşlem tamamlandı. Öneri bekleyenler listesine alındı.',
    });
  } catch (error: unknown) {
    const message = (error as { message?: string })?.message || 'Öneri üretilemedi.';
    logError.value = message;
    errorText.value = message;
    pushLog({
      at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
      message: `Hata: ${message}`,
    });
  } finally {
    logRunning.value = false;
    working.value = false;
  }
}

function addItem(row: GrcRow) {
  const item: ReviewItem = {
    key: newKey(),
    selected: true,
    kontrolAd: '',
    kontrolAciklama: '',
    aksiyonAciklama: '',
    rapor: '',
  };
  draftOf(row).maddeler.push(item);
  openItem.value = { ...openItem.value, [grcId(row)]: item.key };
}

function removeItem(row: GrcRow, key: string) {
  const draft = draftOf(row);
  draft.maddeler = draft.maddeler.filter((item) => item.key !== key);
  if (openItem.value[grcId(row)] === key) openItem.value = { ...openItem.value, [grcId(row)]: '' };
}

async function accept(row: GrcRow) {
  const draft = draftOf(row);
  const chosen = selectedItems(row);
  const reportJob = String(row.isTuru) === 'eksiklikRaporu';
  if (draft.maddeler.length > 0 && chosen.length === 0) {
    errorText.value = 'Kabul için en az bir madde seçin veya öneriyi red edin.';
    return;
  }
  if (chosen.some((item) => !item.kontrolAd.trim() && !item.kontrolAciklama.trim() && !item.aksiyonAciklama.trim() && !item.rapor.trim())) {
    errorText.value = 'Seçilen maddelerden biri boş. Doldurun veya çıkarın.';
    return;
  }
  if (reportJob && !draft.baslik.trim() && !draft.ozet.trim() && chosen.length === 0) {
    errorText.value = 'Rapor için başlık, özet veya madde gerekli.';
    return;
  }
  working.value = true;
  errorText.value = '';
  infoText.value = '';
  reportPageId.value = '';
  try {
    const result = await grcIcAiAccept(grcId(row), buildKabulJson(row));
    const skipped = Array.isArray(result.skippedDuplicates) ? result.skippedDuplicates.map((item) => String(item)) : [];
    delete drafts.value[grcId(row)];
    await load();
    emit('accepted');
    if (skipped.length) {
      infoText.value = `Mevcut kontrol ile aynı olan maddeler taslak açılmadan bırakıldı: ${skipped.join(', ')}.`;
    }
    if (reportJob) {
      await publishAcceptedReport({
        baslik: draft.baslik,
        ozet: draft.ozet,
        maddeler: chosen,
      });
    }
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Öneri kabul edilemedi.';
  } finally {
    working.value = false;
  }
}

function reportDraftOf(row: GrcRow): GrcIcAiReportDraft {
  const draft = acceptedDraft(row);
  return { baslik: draft.baslik, ozet: draft.ozet, maddeler: draft.maddeler };
}

async function publishAcceptedReport(draft: GrcIcAiReportDraft) {
  try {
    const published = await grcIcAiPublishReport(props.kaynakTuru, props.kaynakId, draft);
    reportMarkdown.value = published.markdown;
    reportFilename.value = published.filename;
    reportPageId.value = published.pageId;
    infoText.value = published.pageId
      ? 'Rapor kabul edildi. Süreç klasörüne yazıldı ve indirilebilir.'
      : 'Rapor kabul edildi. Süreç klasörü bulunamadı; metin indirilebilir.';
  } catch (error: unknown) {
    reportMarkdown.value = grcIcAiReportMarkdown(draft);
    infoText.value = (error as { message?: string })?.message || 'Rapor kabul edildi. Klasöre yazılamadı; metin indirilebilir.';
  }
}

function downloadReport(row?: GrcRow) {
  const markdown = row ? grcIcAiReportMarkdown(reportDraftOf(row)) : reportMarkdown.value;
  if (!markdown.trim()) return;
  grcIcAiDownloadReport(reportFilename.value, markdown.endsWith('\n') ? markdown : `${markdown}\n`);
}

async function reject(row: GrcRow) {
  working.value = true;
  errorText.value = '';
  try {
    await grcIcAiReject(grcId(row));
    delete drafts.value[grcId(row)];
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Öneri reddedilemedi.';
  } finally {
    working.value = false;
  }
}

function acceptedDraft(row: GrcRow): ReviewDraft {
  const id = grcId(row);
  if (!acceptedDrafts.value[id]) acceptedDrafts.value[id] = parseDraft(row.kabulJson || row.oneriJson);
  return acceptedDrafts.value[id];
}

watch(() => [props.kaynakTuru, props.kaynakId], load);
watch(() => props.jobs[0]?.value, (value) => {
  if (value) job.value = value;
});
watch(job, () => {
  ensureDrafts();
});
onMounted(load);
</script>

<template>
  <v-card v-if="visible" variant="outlined" class="rounded-lg mt-4">
    <v-card-title>İç kontrol önerisi</v-card-title>
    <v-card-text>
      <v-alert type="info" variant="tonal" class="mb-4">
        Öneri denetim kanıtı değildir. Model kayıt açmaz. Maddeyi düzeltin, ekleyin veya çıkarın. Kabul kişiye aittir. Eksiklik raporu kabul edilince süreç klasörüne yazılır ve indirilebilir.
      </v-alert>
      <div class="d-flex flex-wrap ga-3 align-center mb-4">
        <v-select v-if="!hideJobSelect" v-model="job" :items="jobs" item-title="title" item-value="value" label="İş" variant="outlined" density="compact" hide-details style="max-width: 280px" />
        <v-btn color="primary" :loading="working" @click="suggest">Öneri al</v-btn>
      </div>
      <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
      <v-alert v-if="infoText" type="info" variant="tonal" class="mb-4">
        {{ infoText }}
        <div v-if="reportPageId || reportMarkdown" class="d-flex flex-wrap ga-2 mt-2">
          <v-btn v-if="reportMarkdown" size="small" variant="tonal" @click="downloadReport()">İndir</v-btn>
          <v-btn v-if="reportPageId" size="small" variant="tonal" :to="`/apps/document-intelligence/r/${reportPageId}`">Rapor sayfası</v-btn>
        </div>
      </v-alert>
      <div v-else-if="loading" class="text-body-2">Öneriler yükleniyor.</div>
      <div v-else-if="pending.length === 0 && accepted.length === 0" class="text-medium-emphasis">Bekleyen öneri yok.</div>

      <v-card v-for="row in pending" :key="grcId(row)" variant="tonal" class="mb-3 pa-3">
        <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-3">
          <div class="text-caption">{{ grcIcAiJobLabel(row.isTuru) }} · inceleme</div>
          <v-btn size="small" variant="tonal" @click="openText(row)">Tam metin</v-btn>
        </div>
        <div class="grc-ai-kpi mb-3">
          <div class="grc-ai-kpi__card">
            <div class="text-caption text-medium-emphasis">Madde</div>
            <div class="text-h6">{{ kpiOf(row).total }}</div>
          </div>
          <div class="grc-ai-kpi__card">
            <div class="text-caption text-medium-emphasis">Seçilen</div>
            <div class="text-h6">{{ kpiOf(row).selected }}</div>
          </div>
          <div class="grc-ai-kpi__card">
            <div class="text-caption text-medium-emphasis">Dışarıda</div>
            <div class="text-h6">{{ kpiOf(row).skipped }}</div>
          </div>
        </div>
        <v-text-field v-model="draftOf(row).baslik" label="Başlık" variant="outlined" density="compact" class="mb-2" hide-details />
        <v-textarea v-model="draftOf(row).ozet" label="Özet" variant="outlined" density="compact" rows="2" class="mb-3" hide-details />

        <div
          v-for="(item, index) in draftOf(row).maddeler"
          :key="item.key"
          class="grc-ai-item mb-3"
          :class="{ 'grc-ai-item--off': !item.selected, 'grc-ai-item--open': isOpen(row, item.key) }"
        >
          <button type="button" class="grc-ai-item__head" @click="toggleItem(row, item.key)">
            <span class="grc-ai-item__index">{{ index + 1 }}</span>
            <span class="grc-ai-item__body">
              <span class="d-flex align-center ga-2 min-w-0">
                <span class="text-body-2 font-weight-medium text-truncate">{{ itemTitle(item) }}</span>
                <v-chip size="x-small" variant="tonal" :color="item.selected ? 'success' : 'grey'" label>
                  {{ item.selected ? 'Seçildi' : 'Dışarıda' }}
                </v-chip>
                <v-chip v-if="sameControl(item)" size="x-small" variant="tonal" color="warning" label>
                  Mevcut kontrol
                </v-chip>
              </span>
              <span class="text-caption text-medium-emphasis text-truncate">{{ sameControlText(item) || itemPreview(item) }}</span>
            </span>
            <v-icon :icon="isOpen(row, item.key) ? 'mdi-chevron-up' : 'mdi-chevron-down'" size="18" />
          </button>
          <div v-if="isOpen(row, item.key)" class="grc-ai-item__edit" @click.stop>
            <div class="d-flex align-center justify-space-between mb-2">
              <v-checkbox v-model="item.selected" label="Bu maddeyi kabul listesine al" density="compact" hide-details />
              <v-btn size="small" variant="text" color="error" @click="removeItem(row, item.key)">Çıkar</v-btn>
            </div>
            <v-alert v-if="sameControl(item)" type="warning" variant="tonal" density="compact" class="mb-2">
              {{ sameControlText(item) }} Kabulde yeni taslak açılmaz.
            </v-alert>
            <v-text-field v-model="item.kontrolAd" label="Madde adı" variant="outlined" density="compact" class="mb-2" hide-details :disabled="!item.selected" />
            <v-textarea v-model="item.kontrolAciklama" label="Açıklama" variant="outlined" density="compact" rows="2" class="mb-2" hide-details :disabled="!item.selected" />
            <v-textarea v-model="item.aksiyonAciklama" label="Önerilen iş" variant="outlined" density="compact" rows="2" class="mb-2" hide-details :disabled="!item.selected" />
            <v-textarea v-model="item.rapor" label="Belgeleme" variant="outlined" density="compact" rows="2" hide-details :disabled="!item.selected" />
          </div>
        </div>

        <div class="d-flex flex-wrap ga-2">
          <v-btn size="small" variant="tonal" @click="addItem(row)">Madde ekle</v-btn>
          <v-btn size="small" color="primary" :loading="working" @click="accept(row)">Seçilenleri kabul et</v-btn>
          <v-btn size="small" variant="tonal" :loading="working" @click="reject(row)">Tümünü red et</v-btn>
        </div>
      </v-card>

      <v-card v-for="row in accepted" :key="`kabul-${grcId(row)}`" variant="outlined" class="mb-3 pa-3">
        <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-3">
          <div class="text-caption">{{ grcIcAiJobLabel(row.isTuru) }} · kabul edildi</div>
          <div class="d-flex ga-2">
            <v-btn v-if="String(row.isTuru) === 'eksiklikRaporu'" size="small" variant="tonal" @click="downloadReport(row)">İndir</v-btn>
            <v-btn size="small" variant="tonal" @click="openText(row)">Tam metin</v-btn>
          </div>
        </div>
        <div class="text-body-2 mb-3">{{ acceptedDraft(row).ozet || acceptedDraft(row).baslik }}</div>
        <div
          v-for="(item, index) in acceptedDraft(row).maddeler"
          :key="item.key"
          class="grc-ai-item mb-2"
          :class="{ 'grc-ai-item--open': isOpen(row, item.key) }"
        >
          <button type="button" class="grc-ai-item__head" @click="toggleItem(row, item.key)">
            <span class="grc-ai-item__index">{{ index + 1 }}</span>
            <span class="grc-ai-item__body">
              <span class="text-body-2 font-weight-medium text-truncate">{{ itemTitle(item) }}</span>
              <span class="text-caption text-medium-emphasis text-truncate">{{ itemPreview(item) }}</span>
            </span>
            <v-icon :icon="isOpen(row, item.key) ? 'mdi-chevron-up' : 'mdi-chevron-down'" size="18" />
          </button>
          <div v-if="isOpen(row, item.key)" class="grc-ai-item__edit">
            <div class="text-caption text-medium-emphasis">Açıklama</div>
            <div class="text-body-2 mb-2">{{ item.kontrolAciklama || '—' }}</div>
            <div class="text-caption text-medium-emphasis">Önerilen iş</div>
            <div class="text-body-2 mb-2">{{ item.aksiyonAciklama || '—' }}</div>
            <div class="text-caption text-medium-emphasis">Belgeleme</div>
            <div class="text-body-2">{{ item.rapor || '—' }}</div>
          </div>
        </div>
      </v-card>
    </v-card-text>
  </v-card>

  <v-dialog v-model="textOpen" max-width="860">
    <v-card v-if="textRow" rounded="lg">
      <v-card-title>Öneri tam metni</v-card-title>
      <v-card-text>
        <v-tabs v-model="textTab" density="compact" class="mb-3">
          <v-tab value="model">Model çıktısı</v-tab>
          <v-tab v-if="textRow.kabulJson" value="kabul">Kabul edilen</v-tab>
          <v-tab value="maddeler">Maddeler</v-tab>
        </v-tabs>
        <pre v-if="textTab === 'model'" class="grc-ai-json">{{ prettyJson(textRow.oneriJson) }}</pre>
        <pre v-else-if="textTab === 'kabul'" class="grc-ai-json">{{ prettyJson(textRow.kabulJson) }}</pre>
        <div v-else>
          <div class="text-subtitle-2 mb-1">{{ (String(textRow.durum) === 'kabul' ? acceptedDraft(textRow) : originalDraft(textRow)).baslik || 'Başlıksız' }}</div>
          <div class="text-body-2 mb-3">{{ (String(textRow.durum) === 'kabul' ? acceptedDraft(textRow) : originalDraft(textRow)).ozet || '—' }}</div>
          <div
            v-for="(item, index) in (String(textRow.durum) === 'kabul' ? acceptedDraft(textRow) : originalDraft(textRow)).maddeler"
            :key="item.key"
            class="grc-ai-item mb-2 pa-3"
          >
            <div class="text-body-2 font-weight-medium mb-2">{{ index + 1 }}. {{ itemTitle(item) }}</div>
            <div class="text-caption text-medium-emphasis">Açıklama</div>
            <div class="text-body-2 mb-2">{{ item.kontrolAciklama || '—' }}</div>
            <div class="text-caption text-medium-emphasis">Önerilen iş</div>
            <div class="text-body-2 mb-2">{{ item.aksiyonAciklama || '—' }}</div>
            <div class="text-caption text-medium-emphasis">Belgeleme</div>
            <div class="text-body-2">{{ item.rapor || '—' }}</div>
          </div>
        </div>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="textOpen = false">Kapat</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="logOpen" max-width="720" :persistent="logRunning">
    <v-card rounded="lg">
      <v-card-title class="d-flex align-center justify-space-between">
        <span>Öneri günlüğü</span>
        <v-chip size="small" :color="logError ? 'error' : logRunning ? 'primary' : 'success'" variant="tonal">
          {{ logError ? 'Hata' : logRunning ? 'Çalışıyor' : 'Tamamlandı' }}
        </v-chip>
      </v-card-title>
      <v-card-text>
        <div class="text-body-2 text-medium-emphasis mb-3">
          {{ selectedJobTitle }} için yapılan adımlar burada görünür. Model kayıt açmaz.
        </div>
        <div ref="logBox" class="grc-ai-log">
          <div v-for="(line, index) in logLines" :key="index" class="grc-ai-log__line">
            <span class="grc-ai-log__time">{{ line.at }}</span>
            <span>{{ line.message }}</span>
          </div>
          <div v-if="logRunning" class="grc-ai-log__line text-medium-emphasis">
            <span class="grc-ai-log__time">…</span>
            <span>Sonraki adım bekleniyor.</span>
          </div>
        </div>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" :disabled="logRunning" @click="logOpen = false">Kapat</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.grc-ai-kpi {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.grc-ai-kpi__card {
  padding: 10px 12px;
  border-radius: 10px;
  background: rgba(var(--v-theme-surface), 0.7);
  border: 1px solid rgba(var(--v-theme-on-surface), 0.08);
}

.grc-ai-item {
  border-radius: 10px;
  border: 1px solid rgba(var(--v-theme-on-surface), 0.1);
  background: rgba(var(--v-theme-surface), 0.72);
  overflow: hidden;
}

.grc-ai-item--off {
  opacity: 0.72;
}

.grc-ai-item--open {
  border-color: rgba(var(--v-theme-primary), 0.45);
}

.grc-ai-item__head {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 10px 12px;
  text-align: left;
  background: transparent;
  border: 0;
  color: inherit;
  cursor: pointer;
}

.grc-ai-item__index {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  border-radius: 999px;
  background: rgba(var(--v-theme-primary), 0.14);
  font-size: 0.75rem;
  flex-shrink: 0;
}

.grc-ai-item__body {
  display: flex;
  flex-direction: column;
  min-width: 0;
  flex: 1;
}

.grc-ai-item__edit {
  padding: 0 12px 12px;
}

.grc-ai-json,
.grc-ai-log {
  max-height: 420px;
  overflow: auto;
  padding: 12px;
  border-radius: 8px;
  background: rgba(var(--v-theme-on-surface), 0.06);
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-size: 0.82rem;
  line-height: 1.45;
  white-space: pre-wrap;
}

.grc-ai-log {
  max-height: 360px;
}

.grc-ai-log__line {
  display: grid;
  grid-template-columns: 72px 1fr;
  gap: 10px;
  margin-bottom: 6px;
}

.grc-ai-log__time {
  color: rgba(var(--v-theme-on-surface), 0.55);
}
</style>
