<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import { fetchFromDataGateway } from '@/services/apiService';
import type { SurfaceTimePreset } from '@/utils/widgets/surfaceTimeRange';
import type { DashboardSurfaceVariableDef } from '@/utils/widgets/dashboardSurfaceVariables';

const props = defineProps<{
  timePreset: SurfaceTimePreset;
  severity: number | null;
  workspaceId: string;
  refreshSeconds: number;
  loading?: boolean;
  /** MO workspace dashboard'ları için; SIEM gibi yüzeylerde false */
  showWorkspaceId?: boolean;
  variables?: DashboardSurfaceVariableDef[];
  personId?: string | null;
  assetId?: string;
  rangeFrom?: string;
  rangeTo?: string;
  personLocked?: boolean;
  t?: (key: string) => string;
}>();

const declared = computed(() => props.variables ?? []);
const showPerson = computed(() => declared.value.some((item) => item.kind === 'person'));
const showDates = computed(() => declared.value.some((item) => item.kind === 'dateRange'));
const assetDef = computed(() => declared.value.find((item) => item.kind === 'asset'));
const showLegacy = computed(() => declared.value.length === 0);
const showTime = computed(() => showLegacy.value || !!assetDef.value);

const showWorkspace = computed(() => props.showWorkspaceId !== false);

const emit = defineEmits<{
  'update:timePreset': [value: SurfaceTimePreset];
  'update:severity': [value: number | null];
  'update:workspaceId': [value: string];
  'update:refreshSeconds': [value: number];
  'update:personId': [value: string | null];
  'update:assetId': [value: string];
  'update:rangeFrom': [value: string];
  'update:rangeTo': [value: string];
  refresh: [];
}>();

const lbl = (key: string) => {
  const raw = props.t?.(`dashboards.surface.${key}`) ?? key;
  if (typeof raw === 'string') return raw;
  return key;
};

const timeOptions = computed(() =>
  (['1h', '6h', '24h', '7d'] as SurfaceTimePreset[]).map((value) => ({
    value,
    title: lbl(`timePreset.${value}`),
  })),
);

const severityOptions = computed(() => [
  { value: null, title: lbl('severityAll') },
  { value: 3, title: lbl('severityHigh') },
  { value: 4, title: lbl('severityCritical') },
]);

const assetItems = ref<Array<{ title: string; value: string }>>([]);

watch(assetDef, async (def) => {
  if (!def) {
    assetItems.value = [];
    return;
  }
  try {
    const ids = Array.isArray(def.assetTypeIds) && def.assetTypeIds.length
      ? def.assetTypeIds
      : (def.assetTypeId ? [def.assetTypeId] : []);
    const filter = ids.length === 1
      ? `type:eq:${ids[0]}`
      : ids.length > 1
        ? `type:in:[${ids.map((id) => `"${id.replace(/"/g, '')}"`).join(',')}]`
        : '';
    const query = filter ? `?filter=${encodeURIComponent(filter)}&limit=200` : '?limit=200';
    const raw = await fetchFromDataGateway(`/api/v1/data/mon_assets${query}`);
    const rows = Array.isArray(raw) ? raw : raw?.items ?? raw?.data ?? [];
    assetItems.value = rows
      .filter((row: any) => row?.status !== 'decommissioned' && row?.__dataId)
      .map((row: any) => ({ title: String(row.name || row.__dataId), value: String(row.__dataId) }))
      .sort((a: { title: string }, b: { title: string }) => a.title.localeCompare(b.title));
    if (!props.assetId && assetItems.value[0]) emit('update:assetId', assetItems.value[0].value);
  } catch {
    assetItems.value = [];
  }
}, { immediate: true });

const refreshOptions = computed(() => [
  { value: 0, title: lbl('refreshOff') },
  { value: 30, title: lbl('refresh30s') },
  { value: 60, title: lbl('refresh1m') },
  { value: 300, title: lbl('refresh5m') },
]);
</script>

<template>
  <v-card variant="outlined" class="pa-2 dashboard-surface-toolbar">
    <div class="d-flex flex-wrap align-center ga-2">
      <v-icon size="20" color="primary">mdi-tune-variant</v-icon>
      <span class="text-body-2 text-medium-emphasis d-none d-sm-inline">{{ lbl('title') }}</span>

      <MngDirectoryPickerField
        v-if="showPerson"
        :model-value="personId"
        entity="user"
        density="compact"
        hide-details
        :disabled="personLocked"
        :label="lbl('person')"
        style="min-width: 220px; max-width: 280px;"
        @update:model-value="emit('update:personId', ($event as string | null) || null)"
      />

      <v-text-field
        v-if="showDates"
        :model-value="rangeFrom"
        :label="lbl('from')"
        type="date"
        variant="outlined"
        density="compact"
        hide-details
        style="min-width: 150px; max-width: 170px;"
        @update:model-value="emit('update:rangeFrom', $event ?? '')"
      />
      <v-text-field
        v-if="showDates"
        :model-value="rangeTo"
        :label="lbl('to')"
        type="date"
        variant="outlined"
        density="compact"
        hide-details
        style="min-width: 150px; max-width: 170px;"
        @update:model-value="emit('update:rangeTo', $event ?? '')"
      />

      <v-select
        v-if="assetDef"
        :model-value="assetId"
        :items="assetItems"
        item-title="title"
        item-value="value"
        :label="lbl('asset')"
        variant="outlined"
        density="compact"
        hide-details
        style="min-width: 220px; max-width: 320px;"
        @update:model-value="emit('update:assetId', $event || '')"
      />

      <v-select
        v-if="showTime"
        :model-value="timePreset"
        :items="timeOptions"
        item-title="title"
        item-value="value"
        :label="lbl('timeRange')"
        variant="outlined"
        density="compact"
        hide-details
        style="min-width: 120px; max-width: 140px;"
        @update:model-value="emit('update:timePreset', $event)"
      />

      <v-select
        v-if="showLegacy"
        :model-value="severity"
        :items="severityOptions"
        item-title="title"
        item-value="value"
        :label="lbl('severity')"
        variant="outlined"
        density="compact"
        hide-details
        clearable
        style="min-width: 130px; max-width: 160px;"
        @update:model-value="emit('update:severity', $event)"
      />

      <v-text-field
        v-if="showLegacy && showWorkspace"
        :model-value="workspaceId"
        :label="lbl('workspaceId')"
        :placeholder="lbl('workspaceIdPlaceholder')"
        variant="outlined"
        density="compact"
        hide-details
        clearable
        style="min-width: 180px; max-width: 240px;"
        @update:model-value="emit('update:workspaceId', $event)"
      />

      <v-select
        :model-value="refreshSeconds"
        :items="refreshOptions"
        item-title="title"
        item-value="value"
        :label="lbl('autoRefresh')"
        variant="outlined"
        density="compact"
        hide-details
        style="min-width: 120px; max-width: 140px;"
        @update:model-value="emit('update:refreshSeconds', $event)"
      />

      <v-btn
        icon
        variant="text"
        size="small"
        :loading="loading"
        @click="emit('refresh')"
      >
        <v-icon>mdi-refresh</v-icon>
        <v-tooltip activator="parent" location="bottom">{{ lbl('refreshNow') }}</v-tooltip>
      </v-btn>
    </div>
  </v-card>
</template>

<style scoped>
.dashboard-surface-toolbar {
  flex: 1;
  min-width: 280px;
}
</style>
