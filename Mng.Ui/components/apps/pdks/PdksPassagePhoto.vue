<script setup lang="ts">
const props = defineProps<{ passageId: string; hasPhoto: boolean }>();

const auth = useAuthStore();
const config = useRuntimeConfig();
const frame = ref<HTMLElement | null>(null);
const src = ref('');
const missing = ref(false);
const open = ref(false);
let objectUrl = '';

function gateway() {
  return String(config.public.gatewayUrl || '').replace(/\/$/, '');
}

async function load() {
  if (!props.hasPhoto || src.value || missing.value) return;
  try {
    const response = await fetch(
      `${gateway()}/extensions/api/v1/pdks/passages/${encodeURIComponent(props.passageId)}/photo`,
      { headers: { Authorization: `Bearer ${auth.accessToken}` } },
    );
    if (!response.ok) {
      missing.value = true;
      return;
    }
    const blob = await response.blob();
    if (blob.size < 32 || (blob.type && !blob.type.startsWith('image/'))) {
      missing.value = true;
      return;
    }
    objectUrl = URL.createObjectURL(blob);
    src.value = objectUrl;
  } catch {
    missing.value = true;
  }
}

onMounted(() => {
  if (!props.hasPhoto || !frame.value) return;
  const observer = new IntersectionObserver((entries) => {
    if (!entries.some((entry) => entry.isIntersecting)) return;
    observer.disconnect();
    void load();
  });
  observer.observe(frame.value);
  onUnmounted(() => observer.disconnect());
});

onUnmounted(() => {
  if (objectUrl) URL.revokeObjectURL(objectUrl);
});
</script>

<template>
  <button ref="frame" type="button" class="frame" :disabled="!src" @click="open = true">
    <img v-if="src" :src="src" alt="Geçiş karesi" />
    <span v-else-if="!hasPhoto || missing">Fotoğraf yok</span>
  </button>
  <v-dialog v-model="open" max-width="440">
    <v-card v-if="src" class="pa-2">
      <img :src="src" alt="Geçiş karesi" class="large" />
    </v-card>
  </v-dialog>
</template>

<style scoped>
.frame {
  width: 72px;
  height: 96px;
  padding: 0;
  border: 0;
  border-radius: 8px;
  overflow: hidden;
  background: rgb(var(--v-theme-grey100));
  color: rgba(var(--v-theme-on-surface), var(--v-medium-emphasis-opacity));
  font-size: 0.7rem;
  line-height: 1.2;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  text-align: center;
}
.frame:disabled {
  cursor: default;
}
.frame img,
.large {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}
.large {
  max-height: 70vh;
  border-radius: 8px;
}
</style>
