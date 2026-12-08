<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import OcBoardPanel from '@/components/apps/operation-core/OcBoardPanel.client.vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { ocListBoardsForWorkspace, ocListVisibleWorkspaces } from '@/services/operationCoreService';
import type { OpBoard } from '@/types/apps/operationCore';

const props = defineProps<{
  projectId: string;
  workspaceId: string;
  deliveryWorkspaceIds?: string[] | null;
}>();

const emit = defineEmits<{
  'open-overview': [];
}>();

const { t } = useAppI18n();
const loading = ref(false);
const forbidden = ref(false);
const failed = ref(false);
const boards = ref<OpBoard[]>([]);
const boardId = ref('');
const activeWorkspaceId = ref('');
const openLinks = ref<{ id: string; name: string }[]>([]);

const returnTo = computed(() => {
  const id = props.projectId.trim();
  return id ? `/apps/project-management/${encodeURIComponent(id)}?tab=operation` : '';
});

const workspaceLinks = computed(() => {
  const primary = props.workspaceId.trim();
  const links: string[] = [];
  const seen = new Set<string>();
  const add = (raw?: string | null) => {
    const id = (raw || '').trim();
    if (!id || seen.has(id)) return;
    seen.add(id);
    links.push(id);
  };
  add(primary);
  for (const id of props.deliveryWorkspaceIds || []) add(id);
  return links;
});

const activeName = computed(
  () => openLinks.value.find((row) => row.id === activeWorkspaceId.value)?.name || '',
);

async function loadBoards(workspaceId: string) {
  const listed = await ocListBoardsForWorkspace(workspaceId);
  boards.value = listed;
  boardId.value = listed.find((row) => row.isDefault)?.__dataId || listed[0]?.__dataId || '';
}

async function refresh() {
  forbidden.value = false;
  failed.value = false;
  boards.value = [];
  boardId.value = '';
  openLinks.value = [];
  const links = workspaceLinks.value;
  if (!links.length) {
    activeWorkspaceId.value = '';
    return;
  }

  loading.value = true;
  try {
    const visible = await ocListVisibleWorkspaces();
    const open = links.flatMap((id) => {
      const match = visible.find((row) => row.__dataId === id);
      return match ? [{ id, name: match.name || id }] : [];
    });
    openLinks.value = open;
    if (!open.length) {
      forbidden.value = true;
      activeWorkspaceId.value = '';
      return;
    }
    const current = activeWorkspaceId.value;
    const next = open.some((row) => row.id === current) ? current : open[0].id;
    activeWorkspaceId.value = next;
    await loadBoards(next);
  } catch {
    failed.value = true;
  } finally {
    loading.value = false;
  }
}

async function selectWorkspace(value: unknown) {
  const id = typeof value === 'string' ? value : '';
  if (!id || id === activeWorkspaceId.value) return;
  activeWorkspaceId.value = id;
  failed.value = false;
  boards.value = [];
  boardId.value = '';
  loading.value = true;
  try {
    await loadBoards(id);
  } catch {
    failed.value = true;
  } finally {
    loading.value = false;
  }
}

watch(() => workspaceLinks.value.join('\n'), () => {
  void refresh();
}, { immediate: true });
</script>

<template>
  <div class="pm-operation">
    <div v-if="!workspaceLinks.length" class="px-6 py-8 text-center">
      <p class="text-body-1 mb-4">{{ t('projectManagement.operation.empty') }}</p>
      <v-btn color="primary" variant="tonal" class="text-none" @click="emit('open-overview')">
        {{ t('projectManagement.operation.openOverview') }}
      </v-btn>
    </div>

    <div v-else-if="loading && !openLinks.length" class="px-6 py-8 d-flex justify-center">
      <v-progress-circular indeterminate color="primary" />
    </div>

    <v-alert v-else-if="forbidden" type="warning" variant="tonal" class="ma-4">
      {{ t('projectManagement.operation.forbidden') }}
    </v-alert>

    <v-alert v-else-if="failed && !boardId" type="error" variant="tonal" class="ma-4">
      {{ t('projectManagement.operation.loadFailed') }}
    </v-alert>

    <template v-else>
      <div class="d-flex align-center flex-wrap ga-2 px-4 pt-3">
        <v-btn-toggle
          v-if="openLinks.length > 1"
          :model-value="activeWorkspaceId"
          mandatory
          density="comfortable"
          color="primary"
          variant="outlined"
          divided
          @update:model-value="selectWorkspace"
        >
          <v-btn v-for="link in openLinks" :key="link.id" :value="link.id" class="text-none">
            {{ link.name }}
          </v-btn>
        </v-btn-toggle>
        <div v-else-if="activeName" class="text-subtitle-2">{{ activeName }}</div>
        <v-btn-toggle
          v-if="boards.length > 1"
          v-model="boardId"
          mandatory
          density="comfortable"
          color="primary"
          variant="outlined"
          divided
        >
          <v-btn v-for="board in boards" :key="board.__dataId" :value="board.__dataId" class="text-none">
            {{ board.name }}
          </v-btn>
        </v-btn-toggle>
        <v-progress-circular v-if="loading" indeterminate color="primary" size="20" width="2" />
      </div>

      <v-alert v-if="failed" type="error" variant="tonal" class="ma-4">
        {{ t('projectManagement.operation.loadFailed') }}
      </v-alert>
      <v-alert v-else-if="!boardId && !loading" type="info" variant="tonal" class="ma-4">
        {{ t('projectManagement.operation.noBoard') }}
      </v-alert>
      <ClientOnly v-else-if="boardId">
        <OcBoardPanel :key="boardId" :board-id="boardId" embedded :profile-return-to="returnTo" />
      </ClientOnly>
    </template>
  </div>
</template>
