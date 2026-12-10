<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import SignaturePad from '@/components/apps/automated-forms/SignaturePad.vue';

definePageMeta({ layout: 'blank' });

useHead({
  title: 'İmza',
  meta: [{ name: 'theme-color', content: '#f8fafc' }],
});

type SignLine = { label: string; value: string };
type PublicSession = {
  status: string;
  expiresAt: string;
  slipNo: string;
  personName: string;
  role?: string;
  lines: SignLine[];
};

const route = useRoute();
const code = computed(() => String(route.query.n || '').trim());
const pad = ref<{ png: () => string; clear: () => void; hasInk: boolean } | null>(null);
const loading = ref(true);
const sending = ref(false);
const sent = ref(false);
const errorText = ref('');
const pin = ref('');
const session = ref<PublicSession | null>(null);

const roleTitle = computed(() => session.value?.role === 'teslim_eden' ? 'Teslim eden imzası' : 'Teslim alan imzası');

const closed = computed(() => {
  const status = session.value?.status;
  return status === 'done' || status === 'expired' || status === 'cancelled';
});

const closedText = computed(() => {
  if (session.value?.status === 'done' || sent.value) return 'İmza kaydedildi. Bu sayfayı kapatabilirsiniz.';
  if (session.value?.status === 'cancelled') return 'Kod kapatıldı. Bilgisayardan yeni kod açın.';
  return 'Bu kodun süresi doldu. Bilgisayardan yeni kod açın.';
});

function messageOf(error: unknown, fallback: string): string {
  const row = error as { data?: { statusMessage?: string; message?: string }; statusMessage?: string; message?: string };
  return row.data?.statusMessage || row.data?.message || row.statusMessage || row.message || fallback;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  if (!code.value) {
    errorText.value = 'Kod tanınmadı.';
    loading.value = false;
    return;
  }
  try {
    session.value = await $fetch<PublicSession>(`/api/sign/sessions/${encodeURIComponent(code.value)}`);
  } catch (error: unknown) {
    session.value = null;
    errorText.value = messageOf(error, 'Bu kodun süresi doldu.');
  } finally {
    loading.value = false;
  }
}

async function send() {
  if (!code.value || !pad.value?.hasInk || pin.value.trim().length !== 4 || sending.value || closed.value) return;
  sending.value = true;
  errorText.value = '';
  try {
    await $fetch(`/api/sign/sessions/${encodeURIComponent(code.value)}`, {
      method: 'POST',
      body: { pin: pin.value.trim(), signature: pad.value.png() },
    });
    sent.value = true;
    if (session.value) session.value = { ...session.value, status: 'done' };
  } catch (error: unknown) {
    errorText.value = messageOf(error, 'İmza gönderilemedi.');
  } finally {
    sending.value = false;
  }
}

onMounted(() => { void load(); });
</script>

<template>
  <main class="sign">
    <p v-if="loading" class="muted">Kod okunuyor…</p>
    <p v-else-if="errorText && !session" class="error">{{ errorText }}</p>
    <template v-else-if="session">
      <h1>Zimmet tutanağı</h1>
      <p class="person">{{ session.personName }}</p>
      <dl v-if="session.lines.length" class="facts">
        <div v-for="line in session.lines" :key="line.label">
          <dt>{{ line.label }}</dt>
          <dd>{{ line.value }}</dd>
        </div>
      </dl>
      <p v-if="sent || closed" class="done">{{ closedText }}</p>
      <template v-else>
        <label class="pin-label" for="pin">Bilgisayardaki dört hane</label>
        <input id="pin" v-model="pin" class="pin" inputmode="numeric" maxlength="4" autocomplete="off" />
        <p class="muted">{{ roleTitle }}</p>
        <SignaturePad ref="pad" />
        <button type="button" class="clear" @click="pad?.clear()">Temizle</button>
        <p v-if="errorText" class="error">{{ errorText }}</p>
        <button type="button" class="send" :disabled="pin.trim().length !== 4 || sending" @click="send">
          {{ sending ? 'Kaydediliyor…' : 'İmzala' }}
        </button>
      </template>
    </template>
  </main>
</template>

<style scoped>
.sign {
  max-width: 480px;
  margin: 0 auto;
  padding: 28px 16px 48px;
  color: #0f172a;
  font-family: "Segoe UI", sans-serif;
}
h1 {
  margin: 0;
  font-size: 1.4rem;
}
.person {
  margin: 4px 0 16px;
  font-size: 1.15rem;
}
.facts {
  margin: 0 0 20px;
}
.facts div {
  padding: 8px 0;
  border-bottom: 1px solid #e2e8f0;
}
dt {
  color: #64748b;
  font-size: 0.8rem;
}
dd {
  margin: 2px 0 0;
  font-size: 1.05rem;
}
.pin-label, .muted, .done, .error {
  line-height: 1.45;
}
.pin {
  width: 100%;
  min-height: 56px;
  margin: 6px 0 16px;
  border: 1px solid #cbd5e1;
  border-radius: 12px;
  font: 700 1.8rem "Segoe UI", sans-serif;
  letter-spacing: 0.4rem;
  text-align: center;
}
.clear {
  width: 100%;
  min-height: 48px;
  margin-top: 12px;
  border: 1px solid #cbd5e1;
  border-radius: 12px;
  background: #fff;
  color: #0f172a;
  font: inherit;
}
.send {
  width: 100%;
  min-height: 48px;
  margin-top: 12px;
  border: 1px solid #1d4ed8;
  border-radius: 12px;
  background: #1d4ed8;
  color: #fff;
  font: inherit;
}
.send:disabled {
  opacity: 0.5;
}
.error {
  color: #b91c1c;
}
.done {
  font-size: 1.05rem;
}
</style>
