<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue';
import GrcIcAiPanel from '@/components/apps/grc/GrcIcAiPanel.vue';
import {
  grcIcAiAccept,
  grcIcAiCanSee,
  grcIcAiItemFields,
  grcIcAiJobLabel,
  grcIcAiParse,
  grcIcAiReject,
  grcIcAiSuggestStream,
  type GrcIcAiLogLine,
} from '@/composables/useGrcIcAi';
import {
  grcCanWriteSurecListe,
  grcCreate,
  grcCurrentPersonId,
  grcId,
  grcList,
  grcPersonName,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

type WorkItem = {
  key: string;
  kontrolAd: string;
  kontrolAciklama: string;
  aksiyonAciklama: string;
  rapor: string;
};

type WorkDraft = {
  baslik: string;
  ozet: string;
  maddeler: WorkItem[];
};

const props = defineProps<{
  surecId: string;
}>();

const emit = defineEmits<{ accepted: [] }>();

const canWrite = computed(() => grcCanWriteSurecListe());
const canAskAi = computed(() => grcIcAiCanSee());
const jobs = computed(() => {
  const rows = [{ value: 'eksiklikRaporu', title: 'Eksiklik raporu' }];
  if (canAskAi.value) rows.unshift({ value: 'kontrolNoktasi', title: 'Kontrol noktası' });
  return rows;
});
const job = ref(canAskAi.value ? 'kontrolNoktasi' : 'eksiklikRaporu');
const loading = ref(false);
const working = ref(false);
const errorText = ref('');
const tab = ref('calisma');
const lists = ref<GrcRow[]>([]);
const suggestions = ref<GrcRow[]>([]);
const draft = ref<WorkDraft>(emptyDraft());
const savedId = ref('');
const pendingId = ref('');
const dirty = ref(false);
const openKey = ref('');
const textOpen = ref(false);
const textRow = ref<GrcRow | null>(null);
const textTab = ref('model');
const logOpen = ref(false);
const logRunning = ref(false);
const logError = ref('');
const logLines = ref<GrcIcAiLogLine[]>([]);
const logBox = ref<HTMLElement | null>(null);

const selectedJobTitle = computed(() => jobs.value.find((item) => item.value === job.value)?.title || job.value);
const historyRows = computed(() =>
  suggestions.value
    .filter((row) => String(row.isTuru) === 'eksiklikRaporu' && String(row.durum) !== 'bekliyor')
    .slice()
    .sort((left, right) => suggestionTime(right) - suggestionTime(left)),
);
const sourceLabel = computed(() => {
  if (pendingId.value) return 'Model taslağı';
  if (!savedId.value) return dirty.value ? 'Kaydedilmedi' : 'Liste yok';
  return 'Kayıtlı liste';
});
const kontrolJobs = [{ value: 'kontrolNoktasi', title: 'Kontrol noktası' }];

function newKey(): string {
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

function emptyDraft(): WorkDraft {
  return { baslik: '', ozet: '', maddeler: [] };
}

function toItem(item: unknown): WorkItem {
  return {
    key: newKey(),
    ...grcIcAiItemFields(item),
  };
}

function parseDraft(value: unknown): WorkDraft {
  const parsed = grcIcAiParse(value);
  const rawItems = Array.isArray(parsed.maddeler)
    ? parsed.maddeler
    : (() => {
        try {
          const list = JSON.parse(String(value || '[]')) as unknown;
          return Array.isArray(list) ? list : [];
        } catch {
          return [];
        }
      })();
  return {
    baslik: String(parsed.baslik || ''),
    ozet: String(parsed.ozet || parsed.rapor || ''),
    maddeler: rawItems.map(toItem),
  };
}

function listDraft(row: GrcRow): WorkDraft {
  return {
    baslik: String(row.baslik || ''),
    ozet: String(row.ozet || ''),
    maddeler: parseDraft(row.maddelerJson).maddeler,
  };
}

function prettyJson(value: unknown): string {
  const parsed = grcIcAiParse(value);
  if (parsed && Object.keys(parsed).length) return JSON.stringify(parsed, null, 2);
  return String(value || '');
}

function itemTitle(item: WorkItem): string {
  return item.kontrolAd.trim() || item.kontrolAciklama.trim() || 'Adsız madde';
}

function itemPreview(item: WorkItem): string {
  return item.kontrolAciklama.trim() || item.aksiyonAciklama.trim() || item.rapor.trim() || 'Açıklama yok.';
}

function markDirty() {
  dirty.value = true;
}

function buildJson(): string {
  return JSON.stringify({
    baslik: draft.value.baslik.trim(),
    ozet: draft.value.ozet.trim(),
    maddeler: draft.value.maddeler.map((item) => ({
      kontrolAd: item.kontrolAd.trim(),
      kontrolAciklama: item.kontrolAciklama.trim(),
      aksiyonAciklama: item.aksiyonAciklama.trim(),
      rapor: item.rapor.trim(),
    })),
  });
}

function currentList(): GrcRow | undefined {
  return lists.value.find((row) => String(row.isTuru) === 'eksiklikRaporu');
}

function pendingSuggestion(): GrcRow | undefined {
  return suggestions.value.find((row) => String(row.isTuru) === 'eksiklikRaporu' && String(row.durum) === 'bekliyor');
}

function suggestionTime(row: GrcRow): number {
  return Date.parse(String(row.kabulZamani || '')) || 0;
}

function historyWhen(row: GrcRow): string {
  const raw = String(row.kabulZamani || '').trim();
  if (!raw) return 'Zaman yok';
  const date = new Date(raw);
  if (Number.isNaN(date.getTime())) return raw;
  return date.toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
}

function historyWho(row: GrcRow): string {
  const name = grcPersonName(row.kabulEdenId);
  return name === '—' ? '' : name;
}

function latestAccepted(): GrcRow | undefined {
  return suggestions.value
    .filter((row) => String(row.isTuru) === 'eksiklikRaporu' && String(row.durum) === 'kabul')
    .slice()
    .sort((left, right) => suggestionTime(right) - suggestionTime(left))[0];
}

function applyCurrent() {
  const pending = pendingSuggestion();
  const saved = currentList();
  savedId.value = saved ? grcId(saved) : '';
  pendingId.value = pending ? grcId(pending) : '';
  openKey.value = '';
  if (pending) {
    draft.value = parseDraft(pending.oneriJson);
    dirty.value = true;
    return;
  }
  if (saved) {
    draft.value = listDraft(saved);
    dirty.value = false;
    return;
  }
  const accepted = latestAccepted();
  if (accepted) {
    draft.value = parseDraft(accepted.kabulJson || accepted.oneriJson);
    dirty.value = true;
    return;
  }
  draft.value = emptyDraft();
  dirty.value = false;
}

async function load() {
  if (!props.surecId) return;
  loading.value = true;
  errorText.value = '';
  try {
    const [listRows, suggestionRows] = await Promise.all([
      grcList('grc_surec_listeleri', 'skip=0&limit=100&expand=false&sort=-__dataId'),
      canAskAi.value
        ? grcList('grc_ic_ai_oneriler', 'skip=0&limit=100&expand=true&sort=-__dataId')
        : Promise.resolve([] as GrcRow[]),
    ]);
    lists.value = listRows.filter((row) => grcId(row.surecId) === props.surecId || String(row.surecId) === props.surecId);
    suggestions.value = suggestionRows.filter((row) => String(row.kaynakTuru) === 'surec' && String(row.kaynakId) === props.surecId);
    applyCurrent();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreç listesi yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function startList() {
  if (!canWrite.value) return;
  draft.value = {
    baslik: 'Eksiklik raporu',
    ozet: '',
    maddeler: [],
  };
  dirty.value = true;
  addItem();
}

function addItem() {
  if (!canWrite.value) return;
  const item: WorkItem = {
    key: newKey(),
    kontrolAd: '',
    kontrolAciklama: '',
    aksiyonAciklama: '',
    rapor: '',
  };
  draft.value.maddeler.push(item);
  openKey.value = item.key;
  markDirty();
}

function removeItem(key: string) {
  draft.value.maddeler = draft.value.maddeler.filter((item) => item.key !== key);
  if (openKey.value === key) openKey.value = '';
  markDirty();
}

function toggleItem(key: string) {
  openKey.value = openKey.value === key ? '' : key;
}

async function save() {
  if (!canWrite.value) return;
  const maddeler = draft.value.maddeler.filter((item) => item.kontrolAd.trim() || item.kontrolAciklama.trim() || item.aksiyonAciklama.trim() || item.rapor.trim());
  if (!maddeler.length) {
    errorText.value = 'Kaydetmek için en az bir madde yazın.';
    return;
  }
  working.value = true;
  errorText.value = '';
  try {
    const body = {
      surecId: props.surecId,
      isTuru: 'eksiklikRaporu',
      baslik: draft.value.baslik.trim() || 'Eksiklik raporu',
      ozet: draft.value.ozet.trim(),
      maddelerJson: JSON.stringify(maddeler.map((item) => ({
        kontrolAd: item.kontrolAd.trim(),
        kontrolAciklama: item.kontrolAciklama.trim(),
        aksiyonAciklama: item.aksiyonAciklama.trim(),
        rapor: item.rapor.trim(),
      }))),
      kaynak: pendingId.value ? 'ai' : 'elle',
      oneriId: pendingId.value,
      guncelleyenId: grcCurrentPersonId(),
    };
    if (savedId.value) await grcUpdate('grc_surec_listeleri', savedId.value, body);
    else await grcCreate('grc_surec_listeleri', body);
    if (pendingId.value) await grcIcAiAccept(pendingId.value, buildJson());
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Liste kaydedilemedi.';
  } finally {
    working.value = false;
  }
}

async function discardDraft() {
  working.value = true;
  errorText.value = '';
  try {
    if (pendingId.value) await grcIcAiReject(pendingId.value);
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Taslak bırakılamadı.';
  } finally {
    working.value = false;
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

async function suggestReport() {
  if (!canAskAi.value) return;
  working.value = true;
  errorText.value = '';
  logError.value = '';
  logLines.value = [];
  logOpen.value = true;
  logRunning.value = true;
  pushLog({
    at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
    message: 'Öneri isteği gönderildi. İş: Eksiklik raporu.',
  });
  try {
    await grcIcAiSuggestStream('surec', props.surecId, 'eksiklikRaporu', pushLog);
    await load();
    tab.value = 'calisma';
    pushLog({
      at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
      message: 'Taslak listeye alındı. Kaydetmeden kalıcı olmaz.',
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

function openText(row: GrcRow) {
  textRow.value = row;
  textTab.value = String(row.durum) === 'kabul' ? 'kabul' : 'model';
  textOpen.value = true;
}

function onControlAccepted() {
  emit('accepted');
}

watch(() => props.surecId, load);
watch(canAskAi, (value) => {
  if (!value && job.value === 'kontrolNoktasi') job.value = 'eksiklikRaporu';
});
onMounted(load);
</script>

<template>
  <v-card variant="outlined" class="rounded-lg">
    <v-card-title>Süreç önerisi</v-card-title>
    <v-card-text>
      <v-alert type="info" variant="tonal" class="mb-4">
        Eksiklik raporunu kendiniz yazabilirsiniz. Kontrol noktası önerisi isteğe bağlıdır. Model kayıt açmaz. Öneri denetim kanıtı değildir.
      </v-alert>
      <div class="d-flex flex-wrap ga-3 align-center mb-4">
        <v-select v-model="job" :items="jobs" item-title="title" item-value="value" label="İş" variant="outlined" density="compact" hide-details style="max-width: 280px" />
        <v-btn v-if="canAskAi && job === 'eksiklikRaporu'" variant="tonal" :loading="working" @click="suggestReport">Öneri al</v-btn>
      </div>

      <GrcIcAiPanel
        v-if="job === 'kontrolNoktasi'"
        kaynak-turu="surec"
        :kaynak-id="surecId"
        :jobs="kontrolJobs"
        hide-job-select
        @accepted="onControlAccepted"
      />

      <template v-else>
        <v-tabs v-model="tab" density="compact" class="mb-4">
          <v-tab value="calisma">Çalışma</v-tab>
          <v-tab v-if="canAskAi" value="gecmis">Geçmiş</v-tab>
        </v-tabs>
        <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
        <div v-else-if="loading" class="text-body-2">Liste yükleniyor.</div>

        <div v-else-if="tab === 'calisma'">
          <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-3">
            <div class="text-caption">{{ selectedJobTitle }} · {{ sourceLabel }}</div>
            <div class="d-flex ga-2">
              <v-btn v-if="canWrite && !draft.maddeler.length && !dirty" size="small" color="primary" @click="startList">Liste oluştur</v-btn>
              <v-btn v-if="canWrite && (dirty || draft.maddeler.length)" size="small" variant="tonal" @click="addItem">Madde ekle</v-btn>
              <v-btn v-if="canWrite && dirty" size="small" color="primary" :loading="working" @click="save">Kaydet</v-btn>
              <v-btn v-if="canWrite && dirty" size="small" variant="text" :loading="working" @click="discardDraft">Vazgeç</v-btn>
            </div>
          </div>

          <div v-if="!draft.maddeler.length && !dirty" class="text-medium-emphasis">Bu iş için henüz liste yok.</div>
          <template v-else>
            <v-text-field v-model="draft.baslik" label="Başlık" variant="outlined" density="compact" class="mb-2" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
            <v-textarea v-model="draft.ozet" label="Özet" variant="outlined" density="compact" rows="2" class="mb-3" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
            <div
              v-for="(item, index) in draft.maddeler"
              :key="item.key"
              class="grc-ai-item mb-3"
              :class="{ 'grc-ai-item--open': openKey === item.key }"
            >
              <button type="button" class="grc-ai-item__head" @click="toggleItem(item.key)">
                <span class="grc-ai-item__index">{{ index + 1 }}</span>
                <span class="grc-ai-item__body">
                  <span class="text-body-2 font-weight-medium text-truncate">{{ itemTitle(item) }}</span>
                  <span class="text-caption text-medium-emphasis text-truncate">{{ itemPreview(item) }}</span>
                </span>
                <v-icon :icon="openKey === item.key ? 'mdi-chevron-up' : 'mdi-chevron-down'" size="18" />
              </button>
              <div v-if="openKey === item.key" class="grc-ai-item__edit" @click.stop>
                <div class="d-flex justify-end mb-2">
                  <v-btn v-if="canWrite" size="small" variant="text" color="error" @click="removeItem(item.key)">Çıkar</v-btn>
                </div>
                <v-text-field v-model="item.kontrolAd" label="Madde adı" variant="outlined" density="compact" class="mb-2" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
                <v-textarea v-model="item.kontrolAciklama" label="Açıklama" variant="outlined" density="compact" rows="2" class="mb-2" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
                <v-textarea v-model="item.aksiyonAciklama" label="Önerilen iş" variant="outlined" density="compact" rows="2" class="mb-2" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
                <v-textarea v-model="item.rapor" label="Belgeleme" variant="outlined" density="compact" rows="2" hide-details :readonly="!canWrite" @update:model-value="markDirty" />
              </div>
            </div>
          </template>
        </div>

        <div v-else>
          <div v-if="historyRows.length === 0" class="text-medium-emphasis">Bu iş için geçmiş öneri yok.</div>
          <v-card v-for="row in historyRows" :key="grcId(row)" variant="outlined" class="mb-3 pa-3">
            <div class="d-flex flex-wrap align-center justify-space-between ga-2 mb-2">
              <div>
                <div class="text-caption">{{ grcIcAiJobLabel(row.isTuru) }} · {{ String(row.durum) === 'kabul' ? 'kabul edildi' : 'reddedildi' }}</div>
                <div class="text-caption text-medium-emphasis">
                  {{ historyWhen(row) }}<span v-if="historyWho(row)"> · {{ historyWho(row) }}</span>
                </div>
              </div>
              <v-btn size="small" variant="tonal" @click="openText(row)">Tam metin</v-btn>
            </div>
            <div class="text-body-2">{{ parseDraft(row.kabulJson || row.oneriJson).ozet || parseDraft(row.oneriJson).baslik || 'Metin yok.' }}</div>
          </v-card>
        </div>
      </template>
    </v-card-text>
  </v-card>

  <v-dialog v-model="textOpen" max-width="860">
    <v-card v-if="textRow" rounded="lg">
      <v-card-title>Öneri tam metni</v-card-title>
      <v-card-text>
        <v-tabs v-model="textTab" density="compact" class="mb-3">
          <v-tab value="model">Model çıktısı</v-tab>
          <v-tab v-if="textRow.kabulJson" value="kabul">Kabul edilen</v-tab>
        </v-tabs>
        <pre class="grc-ai-json">{{ prettyJson(textTab === 'kabul' ? textRow.kabulJson : textRow.oneriJson) }}</pre>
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
          Eksiklik raporu için yapılan adımlar burada görünür. Model kayıt açmaz.
        </div>
        <div ref="logBox" class="grc-ai-log">
          <div v-for="(line, index) in logLines" :key="index" class="grc-ai-log__line">
            <span class="grc-ai-log__time">{{ line.at }}</span>
            <span>{{ line.message }}</span>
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
.grc-ai-item {
  border-radius: 10px;
  border: 1px solid rgba(var(--v-theme-on-surface), 0.1);
  background: rgba(var(--v-theme-surface), 0.72);
  overflow: hidden;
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
