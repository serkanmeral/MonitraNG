<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';

definePageMeta({ layout: 'blank' });

useHead({
  title: 'Fotoğraf',
  meta: [{ name: 'theme-color', content: '#f8fafc' }],
});

type CaptureLine = { label: string; value: string };
type PublicSession = {
  status: string;
  expiresAt: string;
  remaining: number;
  lines: CaptureLine[];
};

const route = useRoute();
const code = computed(() => String(route.query.n || '').trim());
const loading = ref(true);
const sending = ref(false);
const sent = ref(false);
const errorText = ref('');
const session = ref<PublicSession | null>(null);
const photos = ref<{ file: File; url: string }[]>([]);
const cameraInput = ref<HTMLInputElement | null>(null);
const galleryInput = ref<HTMLInputElement | null>(null);

const closed = computed(() => {
  const status = session.value?.status;
  return status === 'done' || status === 'expired' || status === 'cancelled';
});

const closedText = computed(() => {
  if (session.value?.status === 'done' || sent.value) return 'Fotoğraflar bağlandı. Bu sayfayı kapatabilirsiniz.';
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
    session.value = await $fetch<PublicSession>(`/api/capture/sessions/${encodeURIComponent(code.value)}`);
  } catch (error: unknown) {
    session.value = null;
    errorText.value = messageOf(error, 'Bu kodun süresi doldu.');
  } finally {
    loading.value = false;
  }
}

async function shrink(file: File): Promise<File> {
  try {
    const bitmap = await createImageBitmap(file);
    const max = 1920;
    const scale = Math.min(1, max / Math.max(bitmap.width, bitmap.height));
    const width = Math.max(1, Math.round(bitmap.width * scale));
    const height = Math.max(1, Math.round(bitmap.height * scale));
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext('2d');
    if (!context) return file;
    context.drawImage(bitmap, 0, 0, width, height);
    bitmap.close();
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.82));
    if (!blob || blob.size > file.size) return file;
    return new File([blob], `foto-${Date.now()}.jpg`, { type: 'image/jpeg' });
  } catch {
    return file;
  }
}

function addFiles(list: FileList | null) {
  if (!list?.length || !session.value) return;
  const room = Math.max(0, session.value.remaining - photos.value.length);
  for (const file of Array.from(list).slice(0, room)) {
    if (!file.type.startsWith('image/') && !/\.(jpe?g|png|webp|heic|heif)$/i.test(file.name)) continue;
    photos.value.push({ file, url: URL.createObjectURL(file) });
  }
}

function onCamera(event: Event) {
  const input = event.target as HTMLInputElement;
  addFiles(input.files);
  input.value = '';
}

function removePhoto(index: number) {
  if (index < 0) return;
  const item = photos.value[index];
  if (item) URL.revokeObjectURL(item.url);
  photos.value.splice(index, 1);
}

async function send() {
  if (!code.value || !photos.value.length || sending.value || closed.value) return;
  sending.value = true;
  errorText.value = '';
  const pending = [...photos.value];
  try {
    for (const item of pending) {
      const prepared = await shrink(item.file);
      const body = new FormData();
      body.append('file', prepared);
      await $fetch(`/api/capture/sessions/${encodeURIComponent(code.value)}/photos`, {
        method: 'POST',
        body,
      });
      removePhoto(photos.value.indexOf(item));
    }
    await $fetch(`/api/capture/sessions/${encodeURIComponent(code.value)}/finish`, { method: 'POST' });
    sent.value = true;
    if (session.value) session.value = { ...session.value, status: 'done', remaining: 0 };
  } catch (error: unknown) {
    errorText.value = messageOf(error, 'Fotoğraf gönderilemedi.');
  } finally {
    sending.value = false;
  }
}

onMounted(() => { void load(); });
</script>

<template>
  <main class="capture">
    <p v-if="loading" class="muted">Kod okunuyor…</p>
    <p v-else-if="errorText && !session" class="error">{{ errorText }}</p>
    <template v-else-if="session">
      <h1>Fotoğraf</h1>
      <dl v-if="session.lines.length" class="facts">
        <div v-for="line in session.lines" :key="line.label">
          <dt>{{ line.label }}</dt>
          <dd>{{ line.value }}</dd>
        </div>
      </dl>
      <p v-if="sent || closed" class="done">{{ closedText }}</p>
      <template v-else>
        <p class="muted">En fazla {{ session.remaining }} fotoğraf. Çekin, kontrol edin, sonra gönderin.</p>
        <div class="actions">
          <button type="button" class="primary" @click="cameraInput?.click()">Fotoğraf çek</button>
          <button type="button" @click="galleryInput?.click()">Galeriden seç</button>
        </div>
        <input ref="cameraInput" class="hidden" type="file" accept="image/*" capture="environment" @change="onCamera" />
        <input ref="galleryInput" class="hidden" type="file" accept="image/*" multiple @change="onCamera" />
        <ul v-if="photos.length" class="previews">
          <li v-for="(item, index) in photos" :key="item.url">
            <img :src="item.url" alt="" />
            <button type="button" @click="removePhoto(index)">Çıkar</button>
          </li>
        </ul>
        <p v-if="errorText" class="error">{{ errorText }}</p>
        <button type="button" class="send" :disabled="!photos.length || sending" @click="send">
          {{ sending ? 'Gönderiliyor…' : 'Gönder' }}
        </button>
      </template>
    </template>
  </main>
</template>

<style scoped>
.capture {
  max-width: 480px;
  margin: 0 auto;
  padding: 28px 16px 48px;
  color: #0f172a;
  font-family: "Segoe UI", sans-serif;
}
h1 {
  margin: 0 0 16px;
  font-size: 1.4rem;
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
.actions, .previews {
  display: flex;
  gap: 8px;
}
.actions {
  margin-bottom: 16px;
}
button {
  min-height: 48px;
  border: 1px solid #cbd5e1;
  border-radius: 12px;
  background: #fff;
  font: inherit;
}
.primary, .send {
  background: #1d4ed8;
  color: #fff;
  border-color: #1d4ed8;
}
.actions button {
  flex: 1;
}
.send {
  width: 100%;
  margin-top: 16px;
}
.send:disabled {
  opacity: 0.5;
}
.previews {
  list-style: none;
  padding: 0;
  margin: 0;
  flex-wrap: wrap;
}
.previews li {
  width: 104px;
}
.previews img {
  width: 104px;
  height: 104px;
  object-fit: cover;
  border-radius: 10px;
  display: block;
}
.previews button {
  width: 100%;
  min-height: 36px;
  margin-top: 4px;
}
.hidden {
  display: none;
}
.muted, .done, .error {
  line-height: 1.45;
}
.error {
  color: #b91c1c;
}
.done {
  font-size: 1.05rem;
}
</style>
