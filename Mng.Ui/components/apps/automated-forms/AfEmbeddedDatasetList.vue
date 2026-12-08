<script setup lang="ts">
import { computed, defineAsyncComponent, provide } from 'vue';
import type { AfListFilter } from '@/utils/afListFilters';
import type { AfListPresentation } from '@/utils/afListView';

const AutomatedFormView = defineAsyncComponent(
  () => import('@/pages/apps/automated-forms/view/[formCode].vue'),
);

export interface AfEmbeddedListState {
  presentation?: AfListPresentation;
  mine?: boolean;
  filters: AfListFilter[];
  presets: Record<string, string>;
}

const props = defineProps<{
  formCode: string;
  linkField: string;
  parentId: string;
  presentation?: AfListPresentation;
}>();

const embeddedFormCode = computed(() => props.formCode);
const embeddedList = computed<AfEmbeddedListState>(() => ({
  presentation: props.presentation || 'table',
  mine: false,
  filters: [{ field: props.linkField, operator: 'eq', value: props.parentId }],
  presets: { [props.linkField]: props.parentId },
}));

provide('afEmbeddedFormCode', embeddedFormCode);
provide('afEmbeddedList', embeddedList);
</script>

<template>
  <AutomatedFormView />
</template>
