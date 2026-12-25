<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue';

const props = defineProps<{
  modelValue: boolean;
  datasetName: string;
  dataId: string;
  folderId: string;
  relationType: string;
  lines?: { label: string; value: string }[];
}>();

const emit = defineEmits<{
  'update:modelValue': [boolean];
  arrived: [resourceIds: string[]];
}>();

type DesktopStatus = {
  status: string;
  uploaded: number;
  remaining: number;
  resourceIds: string[];
};

const open = computed({
  get: () => props.modelValue,
  set: (value: boolean) => emit('update:modelValue', value),
});

const qrUrl = ref('');
const errorText = ref('');
const status = ref('waiting');
const uploaded = ref(0);
const creating = ref(false);
let code = '';
let cancelKey = '';
let generation = 0;
let timer: ReturnType<typeof setInterval> | null = null;
let seenIds: string[] = [];

const statusText = computed(() => {
  if (status.value === 'opened' && uploaded.value > 0) return `${uploaded.value} fotoğraf geldi.`;
  if (status.value === 'opened') return 'Telefon sayfayı açtı. Fotoğraf bekleniyor.';
  if (status.value === 'uploading') return 'Fotoğraflar geliyor.';
  if (status.value === 'done') return uploaded.value ? `${uploaded.value} fotoğraf bu satıra bağlandı.` : 'Fotoğraflar bu satıra bağlandı.';
  if (status.value === 'expired') return 'Kodun süresi doldu.';
  if (status.value === 'cancelled') return 'Kod kapatıldı.';
  return 'Telefonun kamerasıyla okutun. Kod 10 dakika geçerli.';
});

function stopPoll() {
  if (timer) clearInterval(timer);
  timer = null;
}

async function cancelSession() {
  const currentCode = code;
  const currentKey = cancelKey;
  code = '';
  cancelKey = '';
  if (!currentCode || !currentKey) return;
  try {
    await $fetch(`/api/capture/sessions/${encodeURIComponent(currentCode)}`, {
      method: 'DELETE',
      headers: { 'x-capture-key': currentKey },
    });
  } catch {
    // The code expires on its own.
  }
}

async function poll() {
  if (!code || !cancelKey) return;
  try {
    const view = await $fetch<DesktopStatus>(`/api/capture/sessions/${encodeURIComponent(code)}`, {
      headers: { 'x-capture-key': cancelKey },
    });
    status.value = view.status;
    uploaded.value = view.uploaded;
    const fresh = view.resourceIds.filter((id) => !seenIds.includes(id));
    if (fresh.length) {
      seenIds = [...view.resourceIds];
      emit('arrived', fresh);
    }
    if (view.status === 'done' || view.status === 'expired' || view.status === 'cancelled') stopPoll();
  } catch {
    status.value = 'expired';
    stopPoll();
  }
}

async function openSession() {
  const ticket = ++generation;
  if (!open.value) return;
  creating.value = true;
  errorText.value = '';
  qrUrl.value = '';
  status.value = 'waiting';
  uploaded.value = 0;
  seenIds = [];
  try {
    const created = await $fetch<{ code: string; cancelKey: string; url: string }>('/api/capture/sessions', {
      method: 'POST',
      body: {
        datasetName: props.datasetName,
        dataId: props.dataId,
        folderId: props.folderId,
        relationType: props.relationType || 'reference',
        lines: props.lines || [],
      },
    });
    if (ticket !== generation || !open.value) {
      code = created.code;
      cancelKey = created.cancelKey;
      await cancelSession();
      return;
    }
    code = created.code;
    cancelKey = created.cancelKey;
    const QRCode = (await import('qrcode')).default;
    qrUrl.value = await QRCode.toDataURL(created.url, { margin: 1, width: 280, errorCorrectionLevel: 'M' });
    stopPoll();
    timer = setInterval(() => { void poll(); }, 2000);
  } catch (error: unknown) {
    if (ticket !== generation) return;
    const row = error as { data?: { statusMessage?: string; message?: string }; statusMessage?: string; message?: string };
    errorText.value = row.data?.message || row.data?.statusMessage || row.statusMessage || row.message || 'Kod açılamadı.';
  } finally {
    creating.value = false;
  }
}

function onPageHide() {
  if (!code || !cancelKey) return;
  void fetch(`/api/capture/sessions/${encodeURIComponent(code)}`, {
    method: 'DELETE',
    headers: { 'x-capture-key': cancelKey },
    keepalive: true,
  });
}

watch(open, (value) => {
  if (value) {
    window.addEventListener('pagehide', onPageHide);
    void openSession();
    return;
  }
  generation += 1;
  window.removeEventListener('pagehide', onPageHide);
  stopPoll();
  void cancelSession();
}, { immediate: true });

onBeforeUnmount(() => {
  window.removeEventListener('pagehide', onPageHide);
  stopPoll();
  void cancelSession();
});
</script>

<template>
  <v-dialog v-model="open" max-width="420">
    <v-card rounded="lg">
      <v-card-title class="text-h6">Telefondan fotoğraf</v-card-title>
      <v-card-text class="text-center">
        <v-progress-linear v-if="creating" indeterminate color="primary" class="mb-4" />
        <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3 text-left">
          {{ errorText }}
        </v-alert>
        <img v-if="qrUrl" :src="qrUrl" alt="Fotoğraf kodu" class="capture-qr" />
        <p class="text-body-2 mt-3 mb-0">{{ statusText }}</p>
      </v-card-text>
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="text" class="text-none" @click="open = false">Kapat</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.capture-qr {
  width: 260px;
  height: 260px;
}
</style>
