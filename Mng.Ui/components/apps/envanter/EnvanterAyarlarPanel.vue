<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import { useAuthStore } from '@/stores/auth';
import { userHasManagerRole } from '@/utils/authRoles';
import { loadEnvanterAyarlar, saveEnvanterAyarlar } from '@/composables/useEnvanterAyarlar';

const auth = useAuthStore();
const canEdit = computed(() => userHasManagerRole(auth.userInfo));
const loading = ref(true);
const saving = ref(false);
const rowId = ref('');
const groups = ref<string[]>([]);
const message = ref('');
const error = ref('');

async function load() {
  loading.value = true;
  error.value = '';
  try {
    const row = await loadEnvanterAyarlar();
    rowId.value = row.id;
    groups.value = row.groups;
  } catch (cause: any) {
    error.value = cause?.data?.message || cause?.message || 'Ayarlar okunamadı.';
  } finally {
    loading.value = false;
  }
}

async function save() {
  if (!canEdit.value || saving.value) return;
  saving.value = true;
  message.value = '';
  error.value = '';
  try {
    rowId.value = await saveEnvanterAyarlar(rowId.value, groups.value);
    message.value = 'Envanter yönetim grupları kaydedildi.';
  } catch (cause: any) {
    error.value = cause?.data?.message || cause?.message || 'Ayarlar kaydedilemedi.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div class="pa-6" style="max-width: 760px">
    <h2 class="text-h6 mb-1">Envanter yönetim grupları</h2>
    <p class="text-body-2 text-medium-emphasis mb-6">
      Seçilen gruplar bütün teslim fişlerini görür. Manager grubu her zaman bütün kayıtları görür.
      Bunun dışındaki kişiler yalnız kendilerine ait teslimleri görür: personel oldukları veya teslim ettikleri fişler.
    </p>

    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-alert v-if="message" type="success" variant="tonal" class="mb-4">{{ message }}</v-alert>

    <MngDirectoryPickerField
      v-model="groups"
      entity="group"
      multiple
      group-value-key="name"
      label="Envanter yönetim grupları"
      :disabled="loading || !canEdit"
    />

    <p v-if="!canEdit" class="text-body-2 text-medium-emphasis mt-4 mb-0">
      Bu seçimi Manager grubu değiştirir.
    </p>
    <v-btn
      v-else
      class="mt-4"
      color="primary"
      :loading="saving"
      :disabled="loading"
      @click="save"
    >
      Kaydet
    </v-btn>
  </div>
</template>
