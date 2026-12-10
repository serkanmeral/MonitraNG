<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import DiFilePreviewDialog from '@/components/apps/document-intelligence/DiFilePreviewDialog.vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import DiResourceEditorDialog from '@/components/apps/document-intelligence/DiResourceEditorDialog.vue';
import OcLinkDocumentDialog from '@/components/apps/operation-core/OcLinkDocumentDialog.vue';
import {
  adoptEnvanterTutanak,
  generateEnvanterTutanak,
  loadEnvanterTutanak,
  type EnvanterTutanakView,
} from '@/composables/useEnvanterTutanak';
import { diDownloadResource, diGetById } from '@/services/documentIntelligenceService';
import type { AfTutanakConfig } from '@/stores/apps/automatedForms';
import { DI_RESOURCE_TYPE, type DiResource } from '@/types/apps/documentIntelligence';
import { isDiOfficeEditable } from '@/utils/diFilePreview';

const props = defineProps<{
  modelValue: boolean;
  slipId: string;
  config: AfTutanakConfig | null;
}>();

const emit = defineEmits<{
  'update:modelValue': [boolean];
  changed: [];
}>();

const open = computed({
  get: () => props.modelValue,
  set: (value: boolean) => emit('update:modelValue', value),
});

const loading = ref(false);
const busy = ref(false);
const errorText = ref('');
const view = ref<EnvanterTutanakView | null>(null);
const confirmOpen = ref(false);
const pickerOpen = ref(false);
const pickerPreviousIds = ref<string[]>([]);
const previewBusy = ref(false);
const filePreviewOpen = ref(false);
const filePreviewResource = ref<DiResource | null>(null);
const editorOpen = ref(false);
const editorResource = ref<DiResource | null>(null);
const markdownOpen = ref(false);
const markdownResource = ref<DiResource | null>(null);

const confirmText = computed(() => {
  const current = view.value?.current;
  if (!current) return '';
  if (current.templateCode.trim().toUpperCase() === props.config?.templateCode.trim().toUpperCase()) {
    return 'Mevcut tutanağın üzerine yazılacak.';
  }
  return 'Mevcut tutanak bağı kalkacak. Kütüphanedeki dosya durur.';
});

async function refresh() {
  if (!props.config || !props.slipId) return;
  loading.value = true;
  errorText.value = '';
  try {
    view.value = await loadEnvanterTutanak(props.slipId, props.config);
  } catch (error: unknown) {
    view.value = null;
    errorText.value = error instanceof Error ? error.message : 'Tutanak okunamadı.';
  } finally {
    loading.value = false;
  }
}

watch(() => [props.modelValue, props.slipId] as const, ([isOpen]) => {
  if (!isOpen) return;
  confirmOpen.value = false;
  pickerOpen.value = false;
  void refresh();
});

function askGenerate() {
  if (view.value?.current) {
    confirmOpen.value = true;
    return;
  }
  void runGenerate();
}

async function runGenerate() {
  if (!props.config || !props.slipId) return;
  confirmOpen.value = false;
  busy.value = true;
  errorText.value = '';
  try {
    await generateEnvanterTutanak(props.slipId, props.config);
    await refresh();
    emit('changed');
  } catch (error: unknown) {
    errorText.value = error instanceof Error ? error.message : 'Tutanak üretilemedi.';
  } finally {
    busy.value = false;
  }
}

function openPicker() {
  pickerPreviousIds.value = view.value?.current ? [view.value.current.resourceId] : [];
  pickerOpen.value = true;
}

async function onPicked() {
  if (!props.config || !props.slipId) return;
  busy.value = true;
  errorText.value = '';
  try {
    await adoptEnvanterTutanak(props.slipId, props.config, pickerPreviousIds.value);
    await refresh();
    emit('changed');
  } catch (error: unknown) {
    errorText.value = error instanceof Error ? error.message : 'Tutanak bağlanamadı.';
  } finally {
    busy.value = false;
  }
}

async function viewCurrent() {
  const resourceId = view.value?.current?.resourceId;
  if (!resourceId) return;
  previewBusy.value = true;
  errorText.value = '';
  try {
    const resource = await diGetById(resourceId);
    if (resource.type === DI_RESOURCE_TYPE.markdown) {
      markdownResource.value = resource;
      markdownOpen.value = true;
      return;
    }
    if (resource.type === DI_RESOURCE_TYPE.file && isDiOfficeEditable(resource)) {
      editorResource.value = resource;
      editorOpen.value = true;
      return;
    }
    filePreviewResource.value = resource;
    filePreviewOpen.value = true;
  } catch (error: unknown) {
    errorText.value = error instanceof Error ? error.message : 'Belge açılamadı.';
  } finally {
    previewBusy.value = false;
  }
}

async function downloadResource(resource: DiResource) {
  const { blob, fileName } = await diDownloadResource(resource.id, resource.fileName || resource.name);
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName || resource.fileName || resource.name || 'tutanak';
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}
</script>

<template>
  <v-dialog v-model="open" max-width="640">
    <v-card>
      <v-card-title class="d-flex align-center">
        Zimmet tutanağı
        <v-spacer />
        <v-btn icon variant="text" :disabled="busy" @click="open = false">
          <v-icon icon="mdi-close" />
        </v-btn>
      </v-card-title>
      <v-card-text>
        <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-3" />
        <v-alert v-if="errorText" type="error" variant="tonal" class="mb-3">{{ errorText }}</v-alert>
        <template v-if="view">
          <div class="text-body-2 mb-3">
            {{ view.slipNo }} · {{ view.personName }} · {{ view.lineCount }} satır
          </div>
          <div v-if="view.current" class="d-flex align-center ga-2 mb-4">
            <v-chip color="primary" variant="tonal" :disabled="previewBusy" @click="viewCurrent">
              <v-icon icon="mdi-file-document-outline" start />
              {{ view.current.name }}
            </v-chip>
            <v-progress-circular v-if="previewBusy" indeterminate size="18" width="2" />
          </div>
          <div v-else class="text-body-2 text-medium-emphasis mb-4">Bu fişin tutanağı yok.</div>
          <div v-if="view.signed" class="text-body-2">Bu tutanak imzalandı. Dosya kilitli.</div>
          <div v-else class="text-caption text-medium-emphasis">
            Üretim şablondan <span class="font-weight-medium">tutanak</span> dosyasını yazar.
            Yüklenen belge aynı yuvaya bağlanır. Yuvada tek tutanak durur.
          </div>
        </template>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" :disabled="busy" @click="open = false">Kapat</v-btn>
        <v-btn v-if="!view?.signed" variant="outlined" :disabled="busy || loading || !view" @click="openPicker">Belge seç</v-btn>
        <v-btn v-if="!view?.signed" color="primary" variant="flat" :loading="busy" :disabled="loading || !view" @click="askGenerate">
          Tutanak üret
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="confirmOpen" max-width="440">
    <v-card>
      <v-card-title>Tutanak yenilensin mi?</v-card-title>
      <v-card-text>{{ confirmText }}</v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" :disabled="busy" @click="confirmOpen = false">Vazgeç</v-btn>
        <v-btn color="primary" variant="flat" :loading="busy" @click="runGenerate">Üret</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <OcLinkDocumentDialog
    v-if="view && config"
    v-model="pickerOpen"
    :dataset-name="config.slipDataset"
    :data-id="slipId"
    :root-folder-id="view.folderId"
    :relation-types="['tutanak']"
    :excluded-resource-ids="pickerPreviousIds"
    @linked="onPicked"
  />
  <DiFilePreviewDialog v-model="filePreviewOpen" :resource="filePreviewResource" @download="downloadResource" />
  <DiMarkdownPreviewDialog v-model="markdownOpen" :resource="markdownResource" />
  <DiResourceEditorDialog v-model="editorOpen" :resource="editorResource" />
</template>
