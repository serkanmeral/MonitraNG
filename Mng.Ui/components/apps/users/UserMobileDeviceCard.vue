<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useUserStore } from '@/stores/apps/user';

const props = defineProps<{
  userId: string;
  self: boolean;
}>();

const userStore = useUserStore();
const loading = ref(false);
const error = ref<string | null>(null);
const hasApproved = ref(false);
const hasPending = ref(false);
const photoRequired = ref(false);

const statusText = computed(() => {
  if (hasPending.value && hasApproved.value) return 'Onaylı telefon duruyor. Yeni telefon onay bekliyor.';
  if (hasPending.value) return 'Onay bekliyor';
  if (hasApproved.value) return 'Geçerli';
  return 'Yok';
});

async function load() {
  loading.value = true;
  error.value = null;
  try {
    const view = await userStore.fetchMobileDevice(props.userId);
    hasApproved.value = view.hasApproved === true;
    hasPending.value = view.hasPending === true;
    photoRequired.value = view.photoRequired === true;
  } catch (err: any) {
    error.value = err?.data?.error || err?.message || 'Telefon durumu okunamadı.';
  } finally {
    loading.value = false;
  }
}

async function run(action: () => Promise<any>) {
  loading.value = true;
  error.value = null;
  try {
    const view = await action();
    hasApproved.value = view.hasApproved === true;
    hasPending.value = view.hasPending === true;
    photoRequired.value = view.photoRequired === true;
  } catch (err: any) {
    error.value = err?.data?.error || err?.message || 'İşlem yapılamadı.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <v-card variant="outlined" class="pa-4">
    <div class="d-flex align-center mb-4">
      <v-icon class="mr-2" color="primary">mdi-cellphone-key</v-icon>
      <h6 class="text-h6 font-weight-semibold">Telefon</h6>
    </div>
    <div class="text-body-1 mb-4">{{ statusText }}</div>
    <v-switch
      :model-value="photoRequired"
      :disabled="self || loading"
      color="primary"
      hide-details
      class="mb-4"
      label="Geçişte fotoğraf iste"
      @update:model-value="(value) => run(() => userStore.setMobilePhoto(userId, value === true))"
    />
    <v-alert v-if="self" type="info" variant="tonal" class="mb-4">
      Personel kendi telefonunu onaylayamaz.
    </v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <div class="d-flex flex-wrap ga-2">
      <v-btn color="primary" :disabled="self || !hasPending || loading" :loading="loading" @click="run(() => userStore.approveMobileDevice(userId))">
        Onayla
      </v-btn>
      <v-btn variant="outlined" :disabled="self || !hasPending || loading" @click="run(() => userStore.rejectMobileDevice(userId))">
        Reddet
      </v-btn>
      <v-btn color="warning" variant="outlined" :disabled="self || (!hasApproved && !hasPending) || loading" @click="run(() => userStore.removeMobileDevice(userId))">
        Kaldır
      </v-btn>
      <v-btn variant="outlined" :disabled="self || (!hasApproved && !hasPending) || loading" @click="run(() => userStore.regenerateMobileDevice(userId))">
        Yeniden üretim iste
      </v-btn>
    </div>
  </v-card>
</template>
