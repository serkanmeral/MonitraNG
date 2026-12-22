<script setup lang="ts">
import { defineAsyncComponent, onMounted, ref, watch } from 'vue';
import { grcProcessFolder } from '@/composables/useGrcIc';

const PmDiLibrary = defineAsyncComponent(
  () => import('@/components/apps/project-management/PmDiLibrary.vue'),
);

const props = defineProps<{
  kod: string;
  canWrite: boolean;
}>();

const loading = ref(true);
const errorText = ref('');
const hubId = ref('');

async function open() {
  const kod = props.kod.trim();
  loading.value = true;
  errorText.value = '';
  hubId.value = '';
  if (!kod) {
    errorText.value = 'Süreç kodu yok.';
    loading.value = false;
    return;
  }
  try {
    const folder = await grcProcessFolder(kod, props.canWrite);
    if (!folder.id) {
      errorText.value = props.canWrite
        ? 'Süreç klasörü açılamadı.'
        : 'Bu süreç için klasör yok.';
      return;
    }
    hubId.value = folder.id;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Klasör açılamadı.';
  } finally {
    loading.value = false;
  }
}

onMounted(open);
watch(() => props.kod, open);
</script>

<template>
  <v-progress-linear v-if="loading" indeterminate color="primary" />
  <v-alert v-else-if="errorText" type="warning" variant="tonal">{{ errorText }}</v-alert>
  <div v-else-if="hubId" class="grc-surec-library">
    <PmDiLibrary
      :locked-hub-id="hubId"
      :allow-bind="false"
      hint="Bu sürecin Document Intelligence klasörü. Sayfa, döküman ve dosyalar bu sekmede açılır."
      root-label="Süreç klasörü"
    />
  </div>
</template>

<style scoped>
.grc-surec-library {
  min-height: 560px;
}
</style>
