<script setup lang="ts">
import { defineAsyncComponent, onMounted, ref } from 'vue';
import { fetchFromDataGateway } from '@/services/apiService';
import { diGetById } from '@/services/documentIntelligenceService';
import { useAppI18n } from '@/composables/useAppI18n';
import {
  ensureCrmAccountLibrary,
  ensureCrmDefaultFolders,
  ensureCrmOpportunityLibrary,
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
    subjectField?: string;
    viaField?: string;
    viaDataset?: string;
  };
}>();

const emit = defineEmits<{
  hub: [id: string];
}>();

const { t } = useAppI18n();
const loading = ref(true);
const creating = ref(false);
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
    if (props.library.subjectField) {
      await openOpportunity();
      return;
    }
    const account = await resolveAccount();
    if (!account) {
      missing.value = true;
      return;
    }
    const id = await ensureCrmAccountLibrary(account.id, account.name, account.hubId);
    hubId.value = id;
    emit('hub', id);
  } catch (error) {
    if (isCrmLibraryMissingRoot(error)) missing.value = true;
    else failed.value = true;
  } finally {
    loading.value = false;
  }
}

async function openOpportunity() {
  const existing = text(props.header[props.library.idField]);
  if (existing) {
    try {
      const resource = await diGetById(existing);
      if (resource?.id && resource.type === 'folder') {
        await ensureCrmDefaultFolders(resource.id);
        hubId.value = resource.id;
        emit('hub', resource.id);
        return;
      }
    } catch {
      // The stored folder is gone. The button creates a new subject root.
    }
  }
  missing.value = true;
}

async function createRoot() {
  creating.value = true;
  failed.value = false;
  try {
    const account = await resolveAccount();
    const subject = text(props.header[props.library.subjectField || '']);
    if (!account?.name || !subject || !props.recordId.trim()) {
      failed.value = true;
      return;
    }
    const id = await ensureCrmOpportunityLibrary({
      opportunityId: props.recordId.trim(),
      accountId: account.id,
      subject,
      accountName: account.name,
      accountHubId: account.hubId,
      existingHubId: text(props.header[props.library.idField]) || null,
    });
    hubId.value = id;
    missing.value = false;
    emit('hub', id);
  } catch {
    failed.value = true;
  } finally {
    creating.value = false;
  }
}

async function resolveAccount(): Promise<{ id: string; name: string; shortName: string; hubId: string | null } | null> {
  const via = props.library.viaField?.trim();
  if (via) {
    const accountId = readRelationId(props.header[via]);
    if (!accountId) return null;
    const row = await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(props.library.viaDataset || 'crm_accounts')}/${encodeURIComponent(accountId)}?expand=false`,
      'GET',
    );
    const record = asRecord(row);
    const name = text(record.name);
    const shortName = text(record[props.library.nameField] || record.shortName);
    if (!name && !shortName) return null;
    return { id: accountId, name: name || shortName, shortName: shortName || name, hubId: text(record[props.library.idField]) || null };
  }

  const id = props.recordId.trim();
  const shortName = text(props.header[props.library.nameField]);
  const hubId = text(props.header[props.library.idField]);
  if (!id || !shortName) return null;
  return { id, name: shortName, shortName, hubId: hubId || null };
}

function text(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

function asRecord(raw: unknown): Record<string, unknown> {
  const row = Array.isArray(raw) ? raw[0] : raw;
  if (!row || typeof row !== 'object') return {};
  const record = row as Record<string, unknown>;
  const nested = record.data;
  if (nested && typeof nested === 'object' && !Array.isArray(nested) && !text(record.name) && !text(record.shortName)) {
    return nested as Record<string, unknown>;
  }
  return record;
}
</script>

<template>
  <div>
    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-3" />
    <v-alert v-else-if="missing" type="warning" variant="tonal">
      <div class="d-flex align-center justify-space-between flex-wrap ga-3">
        <span>{{ t('automated-forms.view.library.missing') }}</span>
        <v-btn
          v-if="library.subjectField"
          color="primary"
          variant="flat"
          :loading="creating"
          @click="createRoot"
        >
          {{ t('automated-forms.view.library.create') }}
        </v-btn>
      </div>
      <div v-if="failed" class="text-body-2 mt-3">{{ t('automated-forms.view.library.failed') }}</div>
    </v-alert>
    <v-alert v-else-if="failed" type="error" variant="tonal">
      {{ t('automated-forms.view.library.failed') }}
    </v-alert>
    <div v-else-if="hubId" style="min-height: 520px">
      <PmDiLibrary :locked-hub-id="hubId" />
    </div>
  </div>
</template>
