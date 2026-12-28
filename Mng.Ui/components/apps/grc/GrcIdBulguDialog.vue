<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import { gidRecomputeFinding, gidStatusMaps } from '@/composables/useGrcId';
import {
  grcCreate,
  grcCurrentPersonId,
  grcId,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

const props = defineProps<{
  modelValue: boolean;
  record?: GrcRow | null;
  gruplar: GrcRow[];
  riskler: GrcRow[];
  denetimler: GrcRow[];
  oneriler: GrcRow[];
  riskAciklamalari: GrcRow[];
  surecler: GrcRow[];
  kontroller: GrcRow[];
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  saved: [id: string];
}>();

const saving = ref(false);
const errorText = ref('');
const draft = ref(emptyDraft());

const editing = computed(() => Boolean(props.record && grcId(props.record)));
const title = computed(() => (editing.value ? 'Denetim bulgusunu düzenle' : 'Yeni iç denetim bulgusu'));
const subtitle = computed(() =>
  editing.value
    ? 'Özet, bağlar ve sahip bu pencereden güncellenir. Durum aksiyonlardan türer.'
    : 'Kod sistem üretir. Durum, aksiyon eklenince hesaplanır.',
);

const kontrolItems = computed(() => {
  const processId = draft.value.surecId;
  return props.kontroller.filter((row) => !processId || grcId(row.surecId) === processId);
});

function emptyDraft() {
  return {
    ozet: '',
    kriter: '',
    aciklama: '',
    grupId: '',
    riskSeviyeId: '',
    riskAciklamaId: '',
    oneriId: '',
    denetimId: '',
    surecId: '',
    kontrolId: '',
    sahipId: '' as string | null,
  };
}

function fillDraft(record?: GrcRow | null) {
  if (!record) {
    draft.value = { ...emptyDraft(), sahipId: grcCurrentPersonId() || null };
    return;
  }
  draft.value = {
    ozet: String(record.ozet || ''),
    kriter: String(record.kriter || ''),
    aciklama: String(record.aciklama || ''),
    grupId: grcId(record.grupId),
    riskSeviyeId: grcId(record.riskSeviyeId),
    riskAciklamaId: grcId(record.riskAciklamaId),
    oneriId: grcId(record.oneriId),
    denetimId: grcId(record.denetimId),
    surecId: grcId(record.surecId),
    kontrolId: grcId(record.kontrolId),
    sahipId: grcId(record.sahipId) || null,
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

watch(
  () => draft.value.surecId,
  (processId) => {
    if (!draft.value.kontrolId) return;
    const control = props.kontroller.find((row) => grcId(row) === draft.value.kontrolId);
    if (control && processId && grcId(control.surecId) !== processId) draft.value.kontrolId = '';
  },
);

watch(
  () => draft.value.kontrolId,
  (controlId) => {
    if (!controlId) return;
    const control = props.kontroller.find((row) => grcId(row) === controlId);
    const processId = control ? grcId(control.surecId) : '';
    if (processId && !draft.value.surecId) draft.value.surecId = processId;
  },
);

function close() {
  emit('update:modelValue', false);
}

async function save() {
  if (!draft.value.ozet.trim()) {
    errorText.value = 'Özet zorunludur.';
    return;
  }
  if (draft.value.kontrolId) {
    const control = props.kontroller.find((row) => grcId(row) === draft.value.kontrolId);
    if (control && draft.value.surecId && grcId(control.surecId) !== draft.value.surecId) {
      errorText.value = 'Seçilen kontrol bu sürece bağlı değil.';
      return;
    }
  }
  saving.value = true;
  errorText.value = '';
  const body = {
    ozet: draft.value.ozet.trim(),
    kriter: draft.value.kriter.trim(),
    aciklama: draft.value.aciklama.trim(),
    grupId: draft.value.grupId || null,
    riskSeviyeId: draft.value.riskSeviyeId || null,
    riskAciklamaId: draft.value.riskAciklamaId || null,
    oneriId: draft.value.oneriId || null,
    denetimId: draft.value.denetimId || null,
    surecId: draft.value.surecId || null,
    kontrolId: draft.value.kontrolId || null,
    sahipId: grcId(draft.value.sahipId) || null,
  };
  try {
    if (editing.value && props.record) {
      const id = grcId(props.record);
      await grcUpdate('grc_id_bulgular', id, body);
      await gidRecomputeFinding(id);
      emit('saved', id);
    } else {
      const maps = await gidStatusMaps();
      const created = await grcCreate('grc_id_bulgular', {
        ...body,
        durumId: grcId(maps.finding.acik),
        gecikmeli: false,
      });
      const id = grcId(created);
      if (id) await gidRecomputeFinding(id);
      emit('saved', id);
    }
    close();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Bulgu yazılamadı.';
  } finally {
    saving.value = false;
  }
}
</script>

<template>
  <v-dialog :model-value="modelValue" max-width="760" scrollable @update:model-value="emit('update:modelValue', $event)">
    <v-card rounded="lg">
      <div class="px-6 pt-5 pb-4">
        <div class="d-flex align-start ga-3">
          <v-avatar color="primary" variant="tonal" size="42">
            <v-icon icon="mdi-clipboard-text-search-outline" />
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
        <v-text-field v-model="draft.ozet" label="Özet" variant="outlined" density="comfortable" class="mb-3" hide-details="auto" />
        <v-text-field v-model="draft.kriter" label="Kriter" variant="outlined" density="comfortable" class="mb-3" hide-details="auto" />
        <v-textarea v-model="draft.aciklama" label="Açıklama" variant="outlined" rows="3" class="mb-3" hide-details="auto" />
        <v-row dense>
          <v-col cols="12" md="6">
            <v-select v-model="draft.denetimId" :items="denetimler" item-title="ad" item-value="__dataId" label="Denetim" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.grupId" :items="gruplar" item-title="ad" item-value="__dataId" label="Bulgu grubu" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.riskSeviyeId" :items="riskler" item-title="ad" item-value="__dataId" label="Risk seviyesi" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.riskAciklamaId" :items="riskAciklamalari" item-title="ad" item-value="__dataId" label="Risk açıklaması" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.oneriId" :items="oneriler" item-title="ad" item-value="__dataId" label="Öneri" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="comfortable" hide-details="auto" clearable />
          </v-col>
          <v-col cols="12" md="6">
            <v-select v-model="draft.kontrolId" :items="kontrolItems" item-title="ad" item-value="__dataId" label="Kontrol" variant="outlined" density="comfortable" hide-details="auto" clearable />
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
