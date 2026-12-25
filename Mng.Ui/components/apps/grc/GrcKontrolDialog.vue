<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import OcRichTextEditor from '@/components/apps/operation-core/OcRichTextEditor.client.vue';
import { grcCreate, grcFindSameKontrol, grcId, grcKontrolLabel, grcList, grcUpdate, type GrcRow } from '@/composables/useGrcIc';
import { isOcRichTextEmpty, normalizeOcRichTextHtml } from '@/utils/ocRichText';

const props = defineProps<{
  modelValue: boolean;
  record?: GrcRow | null;
  surecler: GrcRow[];
  turler: GrcRow[];
  sikliklar: GrcRow[];
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  saved: [id: string];
}>();

const saving = ref(false);
const errorText = ref('');
const draft = ref(emptyDraft());

const editing = computed(() => Boolean(props.record && grcId(props.record)));
const title = computed(() => (editing.value ? 'Kontrolü düzenle' : 'Yeni kontrol'));
const subtitle = computed(() =>
  editing.value
    ? 'Kimlik, uygulama ve açıklama bu pencereden güncellenir.'
    : 'Kod sistem üretir. Kontrol bir sürece bağlıdır.',
);

const seviyeItems = [
  { value: 'birinci', title: 'Birinci seviye' },
  { value: 'ikinci', title: 'İkinci seviye' },
];
const durumItems = [
  { value: 'taslak', title: 'Taslak' },
  { value: 'yayinda', title: 'Yayında' },
  { value: 'arsiv', title: 'Arşiv' },
];

function emptyDraft() {
  return {
    ad: '',
    aciklama: '',
    surecId: '',
    turId: '',
    siklikId: '',
    sahipId: '' as string | null,
    seviye: 'birinci',
    durum: 'taslak',
  };
}

function fillDraft(record?: GrcRow | null) {
  if (!record) {
    draft.value = emptyDraft();
    return;
  }
  draft.value = {
    ad: String(record.ad || ''),
    aciklama: String(record.aciklama || ''),
    surecId: grcId(record.surecId),
    turId: grcId(record.turId),
    siklikId: grcId(record.siklikId),
    sahipId: grcId(record.sahipId) || null,
    seviye: String(record.seviye || 'birinci'),
    durum: String(record.durum || 'taslak'),
  };
}

watch(
  () => [props.modelValue, props.record] as const,
  ([open]) => {
    if (!open) return;
    errorText.value = '';
    fillDraft(props.record);
  },
);

function close() {
  emit('update:modelValue', false);
}

function descriptionValue(): string {
  const html = normalizeOcRichTextHtml(draft.value.aciklama);
  return isOcRichTextEmpty(html) ? '' : html;
}

async function save() {
  if (!draft.value.ad.trim() || !draft.value.surecId) {
    errorText.value = 'Ad ve süreç zorunludur.';
    return;
  }
  saving.value = true;
  errorText.value = '';
  const body = {
    ad: draft.value.ad.trim(),
    aciklama: descriptionValue(),
    surecId: draft.value.surecId,
    turId: draft.value.turId || null,
    siklikId: draft.value.siklikId || null,
    sahipId: grcId(draft.value.sahipId) || null,
    seviye: draft.value.seviye,
    durum: draft.value.durum,
  };
  try {
    const controls = await grcList('grc_kontroller', 'skip=0&limit=500&expand=false');
    const exceptId = editing.value && props.record ? grcId(props.record) : '';
    const same = grcFindSameKontrol(controls, draft.value.surecId, body.ad, exceptId);
    if (same) {
      errorText.value = `Bu süreçte aynı adlı kontrol var (${grcKontrolLabel(same)}).`;
      return;
    }
    if (editing.value && props.record) {
      const id = grcId(props.record);
      await grcUpdate('grc_kontroller', id, body);
      emit('saved', id);
    } else {
      const created = await grcCreate('grc_kontroller', body);
      emit('saved', grcId(created));
    }
    close();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kontrol yazılamadı.';
  } finally {
    saving.value = false;
  }
}
</script>

<template>
  <v-dialog :model-value="modelValue" max-width="860" scrollable @update:model-value="emit('update:modelValue', $event)">
    <v-card class="grc-kontrol-dialog" rounded="lg">
      <div class="grc-kontrol-dialog__head px-6 pt-5 pb-4">
        <div class="d-flex align-start ga-3">
          <v-avatar color="primary" variant="tonal" size="42">
            <v-icon icon="mdi-shield-check-outline" />
          </v-avatar>
          <div class="flex-grow-1">
            <div class="d-flex align-center ga-2 flex-wrap">
              <div class="text-h6">{{ title }}</div>
              <v-chip v-if="editing" size="small" variant="tonal">{{ record?.kod }}</v-chip>
            </div>
            <div class="text-body-2 text-medium-emphasis mt-1">{{ subtitle }}</div>
          </div>
          <v-btn icon variant="text" size="small" title="Kapat" @click="close">
            <v-icon>mdi-close</v-icon>
          </v-btn>
        </div>
      </div>
      <v-divider />
      <v-card-text class="px-6 py-5">
        <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-4">{{ errorText }}</v-alert>

        <div class="text-caption text-medium-emphasis mb-3">Kimlik</div>
        <v-row dense>
          <v-col cols="12" md="8">
            <v-text-field v-model="draft.ad" label="Ad" variant="outlined" density="comfortable" hide-details="auto" />
          </v-col>
          <v-col cols="12" md="4">
            <v-select v-model="draft.durum" :items="durumItems" label="Durum" variant="outlined" density="comfortable" hide-details="auto" />
          </v-col>
        </v-row>

        <div class="text-caption text-medium-emphasis mt-5 mb-3">Uygulama</div>
        <v-row dense>
          <v-col cols="12" md="6">
            <v-select
              v-model="draft.surecId"
              :items="surecler"
              item-title="ad"
              item-value="__dataId"
              label="Süreç"
              variant="outlined"
              density="comfortable"
              hide-details="auto"
            />
          </v-col>
          <v-col cols="12" md="6">
            <v-select
              v-model="draft.turId"
              :items="turler"
              item-title="ad"
              item-value="__dataId"
              label="Tür"
              variant="outlined"
              density="comfortable"
              hide-details="auto"
              clearable
            />
          </v-col>
          <v-col cols="12" md="6">
            <v-select
              v-model="draft.siklikId"
              :items="sikliklar"
              item-title="ad"
              item-value="__dataId"
              label="Sıklık"
              variant="outlined"
              density="comfortable"
              hide-details="auto"
              clearable
            />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.seviye" :items="seviyeItems" label="Seviye" variant="outlined" density="comfortable" hide-details="auto" />
          </v-col>
          <v-col cols="12">
            <MngDirectoryPickerField
              v-model="draft.sahipId"
              entity="user"
              label="Sahip"
              placeholder="Kişi seçin"
              density="comfortable"
              variant="outlined"
              hide-details="auto"
            />
          </v-col>
        </v-row>

        <div class="text-caption text-medium-emphasis mt-5 mb-3">Açıklama</div>
        <OcRichTextEditor v-model="draft.aciklama" placeholder="Kontrolün nasıl uygulandığını yazın" :min-height="160" />
      </v-card-text>
      <v-divider />
      <v-card-actions class="px-6 py-4">
        <v-spacer />
        <v-btn variant="text" @click="close">Vazgeç</v-btn>
        <v-btn color="primary" :loading="saving" @click="save">Kaydet</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.grc-kontrol-dialog__head {
  background: rgba(var(--v-theme-primary), 0.05);
}
</style>
