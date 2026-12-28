<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import { grcCreate, grcGet, grcId, grcParentProcessOptions, grcProcessFolder, grcUpdate, grcWouldCycleParent, type GrcRow } from '@/composables/useGrcIc';

const props = defineProps<{
  modelValue: boolean;
  record?: GrcRow | null;
  surecler: GrcRow[];
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  saved: [id: string];
}>();

const saving = ref(false);
const errorText = ref('');
const draft = ref(emptyDraft());
const createdId = ref('');

const editing = computed(() => Boolean(props.record && grcId(props.record)));
const title = computed(() => (editing.value ? 'Süreci düzenle' : 'Yeni süreç'));
const subtitle = computed(() =>
  editing.value
    ? 'Kimlik, sahip ve süreç bağları bu pencereden güncellenir.'
    : 'Kod sistem üretir. Kontrol bu sürece bağlanır.',
);
const currentId = computed(() => (props.record ? grcId(props.record) : ''));
const otherSurecler = computed(() =>
  props.surecler.filter((row) => grcId(row) && grcId(row) !== currentId.value),
);
const parentSurecler = computed(() => grcParentProcessOptions(props.surecler, currentId.value));

const durumItems = [
  { value: 'taslak', title: 'Taslak' },
  { value: 'yayinda', title: 'Yayında' },
  { value: 'arsiv', title: 'Arşiv' },
];

function emptyDraft() {
  return {
    ad: '',
    ozet: '',
    birim: '',
    sahipId: '' as string | null,
    ustSurecId: '',
    etkilenenSurecIds: [] as string[],
    durum: 'taslak',
  };
}

function fillDraft(record?: GrcRow | null) {
  if (!record) {
    draft.value = emptyDraft();
    return;
  }
  const affected = Array.isArray(record.etkilenenSurecIds)
    ? record.etkilenenSurecIds.map((item) => grcId(item)).filter(Boolean)
    : [];
  draft.value = {
    ad: String(record.ad || ''),
    ozet: String(record.ozet || ''),
    birim: String(record.birim || ''),
    sahipId: grcId(record.sahipId) || null,
    ustSurecId: grcId(record.ustSurecId),
    etkilenenSurecIds: affected,
    durum: String(record.durum || 'taslak'),
  };
}

watch(
  () => [props.modelValue, props.record] as const,
  ([open]) => {
    if (!open) return;
    errorText.value = '';
    createdId.value = '';
    fillDraft(props.record);
  },
);

function close() {
  emit('update:modelValue', false);
}

async function save() {
  if (!draft.value.ad.trim()) {
    errorText.value = 'Ad zorunludur.';
    return;
  }
  if (currentId.value && grcWouldCycleParent(props.surecler, currentId.value, draft.value.ustSurecId)) {
    errorText.value = 'Üst süreç bu kaydın kendisi veya alt süreci olamaz.';
    return;
  }
  saving.value = true;
  errorText.value = '';
  const body = {
    ad: draft.value.ad.trim(),
    ozet: draft.value.ozet.trim(),
    birim: draft.value.birim.trim(),
    sahipId: grcId(draft.value.sahipId) || null,
    ustSurecId: draft.value.ustSurecId || null,
    etkilenenSurecIds: draft.value.etkilenenSurecIds,
    durum: draft.value.durum,
  };
  try {
    if (createdId.value) {
      await grcUpdate('grc_surecler', createdId.value, body);
      const row = await grcGet('grc_surecler', createdId.value);
      const folder = await grcProcessFolder(String(row.kod || ''), true);
      if (!folder.id) throw new Error('Süreç kaydı oluştu. Klasör açılamadı.');
      emit('saved', createdId.value);
    } else if (editing.value && props.record) {
      const id = grcId(props.record);
      await grcUpdate('grc_surecler', id, body);
      emit('saved', id);
    } else {
      const created = await grcCreate('grc_surecler', body);
      const id = grcId(created);
      createdId.value = id;
      let kod = String(created.kod || '').trim();
      if (!kod && id) {
        const row = await grcGet('grc_surecler', id);
        kod = String(row.kod || '').trim();
      }
      if (!id || !kod) throw new Error('Süreç kaydı oluştu. Kod okunamadı.');
      const folder = await grcProcessFolder(kod, true);
      if (!folder.id) throw new Error('Süreç kaydı oluştu. Klasör açılamadı.');
      emit('saved', id);
    }
    close();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Süreç yazılamadı.';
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
            <v-icon icon="mdi-sitemap-outline" />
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
          <v-col cols="12" md="6">
            <v-text-field v-model="draft.birim" label="Birim" variant="outlined" density="comfortable" hide-details="auto" />
          </v-col>
          <v-col cols="12" md="6">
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
          <v-col cols="12">
            <v-textarea v-model="draft.ozet" label="Özet" variant="outlined" density="comfortable" rows="3" hide-details="auto" />
          </v-col>
        </v-row>

        <div class="text-caption text-medium-emphasis mt-5 mb-3">Bağlar</div>
        <v-row dense>
          <v-col cols="12" md="6">
            <v-select
              v-model="draft.ustSurecId"
              :items="parentSurecler"
              item-title="ad"
              item-value="__dataId"
              label="Üst süreç"
              variant="outlined"
              density="comfortable"
              hide-details="auto"
              clearable
            />
          </v-col>
          <v-col cols="12" md="6">
            <v-select
              v-model="draft.etkilenenSurecIds"
              :items="otherSurecler"
              item-title="ad"
              item-value="__dataId"
              label="Etkilenen süreçler"
              variant="outlined"
              density="comfortable"
              hide-details="auto"
              multiple
              chips
              clearable
            />
          </v-col>
        </v-row>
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
