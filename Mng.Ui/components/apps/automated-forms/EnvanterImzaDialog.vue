<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue';
import { loadEnvanterTutanak, type EnvanterTutanakView } from '@/composables/useEnvanterTutanak';
import { useAuthStore } from '@/stores/auth';
import type { AfTutanakConfig } from '@/stores/apps/automatedForms';

const props = defineProps<{
  modelValue: boolean;
  slipId: string;
  role: 'teslim_eden' | 'teslim_alan' | '';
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

const view = ref<EnvanterTutanakView | null>(null);
const loading = ref(false);
const creating = ref(false);
const errorText = ref('');
const qrUrl = ref('');
const pin = ref('');
const status = ref('');
let code = '';
let cancelKey = '';
let generation = 0;
let timer: ReturnType<typeof setInterval> | null = null;
let finished = false;

const title = computed(() => props.role === 'teslim_eden' ? 'Teslim eden imzası' : 'Teslim alan imzası');
const waiting = computed(() => Boolean(qrUrl.value) && status.value !== 'done');
const statusText = computed(() => {
  if (status.value === 'opened') return 'Telefon sayfayı açtı. İmza bekleniyor.';
  if (status.value === 'signing') return 'İmza tutanağa yazılıyor.';
  if (status.value === 'done') return 'İmza tamam.';
  if (status.value === 'expired') return 'Kodun süresi doldu.';
  if (status.value === 'cancelled') return 'Kod kapatıldı.';
  return 'Telefonun kamerasıyla okutun. Kod 10 dakika geçerli.';
});

function signerName(): string {
  const user = useAuthStore().userInfo;
  return user?.name?.trim()
    || `${user?.given_name || ''} ${user?.family_name || ''}`.trim()
    || user?.preferred_username
    || user?.username
    || '';
}

function messageOf(error: unknown, fallback: string): string {
  const row = error as { data?: { message?: string; statusMessage?: string }; message?: string; statusMessage?: string };
  return row.data?.message || row.data?.statusMessage || row.message || row.statusMessage || fallback;
}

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

function stopPoll() {
  if (timer) clearInterval(timer);
  timer = null;
}

async function cancelSession() {
  const currentCode = code;
  const currentKey = cancelKey;
  code = '';
  cancelKey = '';
  if (!currentCode || !currentKey || finished) return;
  try {
    await $fetch(`/api/sign/sessions/${encodeURIComponent(currentCode)}`, {
      method: 'DELETE',
      headers: { 'x-sign-key': currentKey },
    });
  } catch {
    // The code expires on its own.
  }
}

async function poll() {
  if (!code || !cancelKey) return;
  try {
    const row = await $fetch<{ status: string }>(
      `/api/sign/sessions/${encodeURIComponent(code)}`,
      { headers: { 'x-sign-key': cancelKey } },
    );
    status.value = row.status;
    if (row.status === 'done') {
      finished = true;
      stopPoll();
      emit('changed');
    }
    if (row.status === 'expired' || row.status === 'cancelled') stopPoll();
  } catch {
    status.value = 'expired';
    stopPoll();
  }
}

async function connectPhone() {
  if (!view.value?.current || !props.role || creating.value) return;
  const ticket = ++generation;
  creating.value = true;
  errorText.value = '';
  try {
    const created = await $fetch<Record<string, string>>('/api/sign/sessions', {
      method: 'POST',
      body: {
        slipId: props.slipId,
        resourceId: view.value.current.resourceId,
        officerName: signerName() || title.value,
        personName: view.value.personName,
        role: props.role,
      },
    });
    const sessionCode = String(created.code || created.Code || '').trim();
    const sessionKey = String(created.cancelKey || created.CancelKey || '').trim();
    const sessionPin = String(created.pin || created.Pin || '').trim();
    if (!sessionCode || !sessionKey || !sessionPin) throw new Error('İmza kodu açılamadı.');
    if (ticket !== generation || !open.value) {
      code = sessionCode;
      cancelKey = sessionKey;
      await cancelSession();
      return;
    }
    code = sessionCode;
    cancelKey = sessionKey;
    pin.value = sessionPin;
    const base = String(useRuntimeConfig().public.capturePublicBase || 'https://mng.ankarabt.com').replace(/\/$/, '');
    const signUrl = `${base}/envanter/imza?n=${encodeURIComponent(sessionCode)}`;
    const QRCode = (await import('qrcode')).default;
    qrUrl.value = await QRCode.toDataURL(signUrl, { margin: 1, width: 280, errorCorrectionLevel: 'M' });
    status.value = 'waiting';
    stopPoll();
    timer = setInterval(() => { void poll(); }, 2000);
  } catch (error: unknown) {
    if (ticket !== generation) return;
    const text = messageOf(error, 'Telefon bağlanamadı.');
    errorText.value = text.includes('getContext') ? 'Kod görüntülenemedi.' : text;
  } finally {
    creating.value = false;
  }
}

watch(() => [props.modelValue, props.slipId, props.role] as const, ([isOpen]) => {
  if (!isOpen) {
    generation += 1;
    stopPoll();
    void cancelSession();
    qrUrl.value = '';
    pin.value = '';
    status.value = '';
    finished = false;
    return;
  }
  void refresh();
});

onBeforeUnmount(() => {
  stopPoll();
  void cancelSession();
});
</script>

<template>
  <v-dialog v-model="open" max-width="720">
    <v-card>
      <v-card-title class="d-flex align-center">
        {{ title }}
        <v-spacer />
        <v-btn icon variant="text" @click="open = false">
          <v-icon icon="mdi-close" />
        </v-btn>
      </v-card-title>
      <v-card-text>
        <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-3" />
        <v-alert v-if="errorText" type="error" variant="tonal" class="mb-3">{{ errorText }}</v-alert>
        <template v-if="view">
          <div class="text-body-2 mb-3">{{ view.slipNo }} · {{ view.personName }} · {{ view.lineCount }} satır</div>
          <v-alert v-if="!view.current" type="info" variant="tonal">Önce zimmet tutanağını üretin.</v-alert>
          <div v-else-if="qrUrl" class="d-flex flex-wrap ga-4 align-center">
            <img :src="qrUrl" width="220" height="220" alt="İmza kodu" />
            <div>
              <div class="text-caption text-medium-emphasis">Dört hane</div>
              <div class="text-h3 font-weight-bold">{{ pin }}</div>
              <div class="text-body-2 mt-2">{{ statusText }}</div>
            </div>
          </div>
          <div v-else class="text-body-2 text-medium-emphasis">İmza telefonda atılır.</div>
        </template>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="open = false">Kapat</v-btn>
        <v-btn
          v-if="view?.current && !qrUrl"
          color="primary"
          variant="flat"
          :loading="creating"
          :disabled="loading || waiting"
          @click="connectPhone"
        >
          Telefonu bağla
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
