<script setup lang="ts">
import { ref, watch } from 'vue';
import { useAppI18n } from '@/composables/useAppI18n';
import OcWorkItemFormDialog from '@/components/apps/operation-core/OcWorkItemFormDialog.vue';
import { ocListBoardsForWorkspace, ocListVisibleWorkspaces } from '@/services/operationCoreService';
import type { OpBoard, OpWorkspace } from '@/types/apps/operationCore';

const open = defineModel<boolean>({ default: false });

const emit = defineEmits<{
  saved: [];
}>();

const { t } = useAppI18n();

const step = ref<'pick' | 'form'>('pick');
const workspaces = ref<OpWorkspace[]>([]);
const boards = ref<OpBoard[]>([]);
const workspaceId = ref<string | null>(null);
const boardId = ref<string | null>(null);
const loading = ref(false);
const loadingBoards = ref(false);
const errorText = ref('');
const holdOnPick = ref(false);

watch(open, (value) => {
  if (value) void loadWorkspaces();
  else reset();
});

function reset() {
  step.value = 'pick';
  workspaces.value = [];
  boards.value = [];
  workspaceId.value = null;
  boardId.value = null;
  errorText.value = '';
  holdOnPick.value = false;
  loading.value = false;
  loadingBoards.value = false;
}

async function loadWorkspaces() {
  reset();
  loading.value = true;
  try {
    const rows = await ocListVisibleWorkspaces();
    workspaces.value = rows.filter((row) => row.canCreate === true);
  } catch {
    errorText.value = t('welcome.personnel.newWork.loadError');
  } finally {
    loading.value = false;
  }
}

watch(workspaceId, (id) => {
  void loadBoards(id);
});

async function loadBoards(id: string | null) {
  boards.value = [];
  boardId.value = null;
  if (!id) return;
  loadingBoards.value = true;
  try {
    const rows = await ocListBoardsForWorkspace(id);
    if (workspaceId.value !== id) return;
    boards.value = rows;
    if (rows.length === 1) {
      boardId.value = rows[0].__dataId;
      if (!holdOnPick.value) step.value = 'form';
    }
  } catch {
    errorText.value = t('welcome.personnel.newWork.loadError');
  } finally {
    loadingBoards.value = false;
  }
}

function onWorkspaceChange(id: string | null) {
  holdOnPick.value = false;
  workspaceId.value = id;
}

function openForm() {
  if (!boardId.value) return;
  step.value = 'form';
}

function backToPick() {
  holdOnPick.value = true;
  step.value = 'pick';
}

function close() {
  open.value = false;
}

function onSaved() {
  emit('saved');
  close();
}
</script>

<template>
  <v-dialog
    v-model="open"
    :max-width="step === 'form' ? 1080 : 480"
    scrollable
    persistent
  >
    <OcWorkItemFormDialog
      v-if="step === 'form' && workspaceId && boardId"
      embedded
      show-back
      :model-value="true"
      mode="create"
      :workspace-id="workspaceId"
      :board-id="boardId"
      @back="backToPick"
      @update:model-value="(value) => { if (!value) close(); }"
      @saved="onSaved"
    />
    <v-card v-else rounded="xl">
      <v-card-title class="d-flex align-center ga-2 pt-4 px-5">
        <v-icon icon="mdi-plus" color="primary" />
        <span class="text-h6">{{ t('welcome.personnel.newWork.title') }}</span>
        <v-spacer />
        <v-btn icon="mdi-close" variant="text" size="small" @click="close" />
      </v-card-title>
      <v-card-text class="px-5">
        <p class="text-body-2 text-medium-emphasis mb-4">{{ t('welcome.personnel.newWork.hint') }}</p>
        <v-progress-linear v-if="loading || loadingBoards" indeterminate color="primary" class="mb-4" />
        <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-4">
          {{ errorText }}
        </v-alert>
        <v-alert
          v-else-if="!loading && !workspaces.length"
          type="info"
          variant="tonal"
          density="compact"
        >
          {{ t('welcome.personnel.newWork.empty') }}
        </v-alert>
        <template v-else-if="!loading">
          <v-select
            :model-value="workspaceId"
            :items="workspaces"
            item-title="name"
            item-value="__dataId"
            :label="t('welcome.personnel.newWork.workspace')"
            variant="outlined"
            density="comfortable"
            hide-details
            clearable
            @update:model-value="onWorkspaceChange"
          />
          <v-alert
            v-if="workspaceId && !loadingBoards && !boards.length"
            type="info"
            variant="tonal"
            density="compact"
            class="mt-4"
          >
            {{ t('welcome.personnel.newWork.noBoard') }}
          </v-alert>
          <v-select
            v-else-if="boards.length > 1"
            v-model="boardId"
            :items="boards"
            item-title="name"
            item-value="__dataId"
            :label="t('welcome.personnel.newWork.board')"
            variant="outlined"
            density="comfortable"
            hide-details
            class="mt-4"
          />
          <p v-else-if="boards.length === 1 && holdOnPick" class="text-body-2 mt-4 mb-0">
            {{ boards[0].name }}
          </p>
        </template>
      </v-card-text>
      <v-card-actions v-if="step === 'pick' && boards.length" class="px-5 pb-4">
        <v-spacer />
        <v-btn
          color="primary"
          variant="flat"
          class="text-none"
          :disabled="!boardId"
          @click="openForm"
        >
          {{ t('welcome.personnel.newWork.continue') }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
