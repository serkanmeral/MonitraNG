<script setup lang="ts">
import { ref } from 'vue';
import DiFilePreviewDialog from '@/components/apps/document-intelligence/DiFilePreviewDialog.vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import DiResourceEditorDialog from '@/components/apps/document-intelligence/DiResourceEditorDialog.vue';
import { diDownloadResource, diGetById } from '@/services/documentIntelligenceService';
import { DI_RESOURCE_TYPE, type DiResource } from '@/types/apps/documentIntelligence';
import { isDiOfficeEditable } from '@/utils/diFilePreview';

const props = defineProps<{
  name: string;
  resourceId: string;
}>();

const busy = ref(false);
const filePreviewOpen = ref(false);
const filePreviewResource = ref<DiResource | null>(null);
const editorOpen = ref(false);
const editorResource = ref<DiResource | null>(null);
const markdownOpen = ref(false);
const markdownResource = ref<DiResource | null>(null);

async function openDocument() {
  const resourceId = props.resourceId.trim();
  if (!resourceId || busy.value) return;
  busy.value = true;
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
  } finally {
    busy.value = false;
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
  <v-chip size="small" variant="tonal" color="primary" :disabled="busy" @click.stop="openDocument">
    <v-progress-circular v-if="busy" indeterminate size="14" width="2" class="mr-1" />
    <v-icon v-else icon="mdi-file-document-outline" start />
    <span class="text-truncate" style="max-width: 160px">{{ name }}</span>
  </v-chip>
  <DiFilePreviewDialog v-model="filePreviewOpen" :resource="filePreviewResource" @download="downloadResource" />
  <DiMarkdownPreviewDialog v-model="markdownOpen" :resource="markdownResource" />
  <DiResourceEditorDialog v-model="editorOpen" :resource="editorResource" />
</template>
