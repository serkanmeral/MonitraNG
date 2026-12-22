<script setup lang="ts">
import { ref } from 'vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import { grcHelpResource } from '@/composables/useGrcHelp';
import type { DiResource } from '@/types/apps/documentIntelligence';

const props = withDefaults(
  defineProps<{
    tabKey: string;
    label?: string;
  }>(),
  { label: 'Yardım' },
);

const previewOpen = ref(false);
const errorOpen = ref(false);
const loading = ref(false);
const errorText = ref('');
const resource = ref<DiResource | null>(null);

async function showHelp() {
  errorText.value = '';
  previewOpen.value = false;
  errorOpen.value = false;
  loading.value = true;
  try {
    resource.value = await grcHelpResource(props.tabKey);
    previewOpen.value = true;
  } catch (error: unknown) {
    errorText.value = error instanceof Error ? error.message : 'Yardım sayfası açılamadı.';
    resource.value = null;
    errorOpen.value = true;
  } finally {
    loading.value = false;
  }
}
</script>

<template>
  <span class="d-inline-flex align-center">
    <v-btn
      variant="tonal"
      color="primary"
      class="text-none"
      :loading="loading"
      prepend-icon="mdi-help-circle-outline"
      @click="showHelp"
    >
      {{ label }}
    </v-btn>
    <DiMarkdownPreviewDialog v-model="previewOpen" :resource="resource" />
    <v-dialog v-model="errorOpen" max-width="480">
      <v-card rounded="lg">
        <v-card-title class="text-subtitle-1 font-weight-bold">Yardım</v-card-title>
        <v-card-text>
          <v-alert type="warning" variant="tonal" density="compact">
            {{ errorText || 'Eğitim sayfası açılamadı.' }}
          </v-alert>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="tonal" color="primary" class="text-none" @click="errorOpen = false">Kapat</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </span>
</template>
