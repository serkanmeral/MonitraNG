<script setup lang="ts">
import { defineAsyncComponent, onMounted, ref } from 'vue';
import { fetchFromDataGateway } from '@/services/apiService';
import { useAppI18n } from '@/composables/useAppI18n';
import {
  ensureCrmAccountLibrary,
  isCrmLibraryMissingRoot,
  readRelationId,
} from '@/utils/crmAccountLibrary';

const PmDiLibrary = defineAsyncComponent(
  () => import('@/components/apps/project-management/PmDiLibrary.vue'),
);

const props = defineProps<{
  recordId: string;
  header: Record<string, unknown>;
  library: {
    idField: string;
    nameField: string;
    viaField?: string;
    viaDataset?: string;
  };
}>();

const emit = defineEmits<{
  hub: [id: string];
}>();

const { t } = useAppI18n();
const loading = ref(true);
const missing = ref(false);
const failed = ref(false);
const hubId = ref<string | null>(null);

onMounted(() => {
  void open();
});

async function open() {
  loading.value = true;
  missing.value = false;
  failed.value = false;
  hubId.value = null;
  try {
    const account = await resolveAccount();
    if (!account) {
      missing.value = true;
      return;
    }
    const id = await ensureCrmAccountLibrary(account.id, account.shortName, account.hubId);
    hubId.value = id;
    emit('hub', id);
  } catch (error) {
    if (isCrmLibraryMissingRoot(error)) missing.value = true;
    else failed.value = true;
  } finally {
    loading.value = false;
  }
}

async function resolveAccount(): Promise<{ id: string; shortName: string; hubId: string | null } | null> {
  const via = props.library.viaField?.trim();
  if (via) {
    const accountId = readRelationId(props.header[via]);
    if (!accountId) return null;
    const row = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(props.library.viaDataset || 'crm_accounts')}/${encodeURIComponent(accountId)}?expand=false`,
      'GET',
    );
    const record = (row || {}) as Record<string, unknown>;
    const shortName = String(record[props.library.nameField] || '').trim();
    const hubId = String(record[props.library.idField] || '').trim();
    if (!shortName) return null;
    return { id: accountId, shortName, hubId: hubId || null };
  }

  const id = props.recordId.trim();
  const shortName = String(props.header[props.library.nameField] || '').trim();
  const hubId = String(props.header[props.library.idField] || '').trim();
  if (!id || !shortName) return null;
  return { id, shortName, hubId: hubId || null };
}
</script>

<template>
  <div>
    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-3" />
    <v-alert v-else-if="missing" type="warning" variant="tonal">
      {{ t('automated-forms.view.library.missing') }}
    </v-alert>
    <v-alert v-else-if="failed" type="error" variant="tonal">
      {{ t('automated-forms.view.library.failed') }}
    </v-alert>
    <div v-else-if="hubId" style="min-height: 520px">
      <PmDiLibrary :locked-hub-id="hubId" />
    </div>
  </div>
</template>
