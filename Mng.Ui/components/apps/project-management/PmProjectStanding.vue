<script setup lang="ts">
import PmPeriodDigest from '@/components/apps/project-management/PmPeriodDigest.vue';
import { computed } from 'vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { usePmDate } from '@/composables/usePmDate';
import type { PmProjectPulse } from '@/types/apps/projectManagement';

const props = defineProps<{
  projectId: string;
  pulse: PmProjectPulse | null;
  loading?: boolean;
}>();

const emit = defineEmits<{
  navigate: [tab: string];
  'open-meeting': [id: string];
}>();

const { t } = useAppI18n();
const { formatPmDate } = usePmDate();

const percent = computed(() => Math.round(props.pulse?.percentComplete || 0));

const statusLabel = computed(() => labeled(`projectManagement.status.${props.pulse?.status || ''}`, props.pulse?.status || ''));
const healthLabel = computed(() => labeled(`projectManagement.dashboard.health.${props.pulse?.health || 'ok'}`, props.pulse?.health || ''));
const healthColor = computed(() => {
  if (props.pulse?.health === 'alert') return 'error';
  if (props.pulse?.health === 'watch') return 'warning';
  return 'success';
});

const whenLabel = computed(() => {
  const days = props.pulse?.daysToFinish;
  if (days == null) return t('projectManagement.dashboard.noFinishDate');
  if (days < 0) return t('projectManagement.dashboard.overdueDays', { n: Math.abs(days) });
  if (days === 0) return t('projectManagement.dashboard.dueToday');
  return t('projectManagement.dashboard.daysLeft', { n: days });
});

const gateLabel = computed(() => props.pulse?.nextGate?.name || t('projectManagement.standing.noGate'));

const lead = computed(() => {
  if (!props.pulse) return '';
  return t('projectManagement.standing.lead', {
    status: statusLabel.value,
    percent: percent.value,
    health: healthLabel.value,
    when: whenLabel.value,
    gate: gateLabel.value,
  });
});

const openItems = computed(() => props.pulse?.actions ?? []);

function labeled(key: string, fallback: string) {
  const label = t(key);
  return label === key ? fallback : label;
}

function flagLabel(flag: string) {
  return labeled(`projectManagement.statusPack.flag.${flag}`, flag);
}

function actionTab(tab: string, flag: string) {
  if (tab === 'status' || flag === 'delayed') return 'wbs';
  return tab || 'wbs';
}
</script>

<template>
  <div>
    <v-skeleton-loader v-if="loading && !pulse" type="article" />

    <template v-else-if="pulse">
      <p class="text-body-1 font-weight-medium mb-4">{{ lead }}</p>

      <div class="pm-facts mb-6">
        <div class="pm-fact">
          <div class="pm-fact__label">{{ t('projectManagement.standing.percent') }}</div>
          <div class="pm-fact__value">%{{ percent }}</div>
        </div>
        <div class="pm-fact" :class="`pm-fact--${healthColor}`">
          <div class="pm-fact__label">{{ t('projectManagement.standing.health') }}</div>
          <div class="pm-fact__value">{{ healthLabel }}</div>
        </div>
        <button type="button" class="pm-fact" @click="emit('navigate', 'gantt')">
          <div class="pm-fact__label">{{ t('projectManagement.standing.calendar') }}</div>
          <div class="pm-fact__value">{{ whenLabel }}</div>
        </button>
        <button type="button" class="pm-fact" @click="emit('navigate', 'gates')">
          <div class="pm-fact__label">{{ t('projectManagement.standing.gate') }}</div>
          <div class="pm-fact__value">{{ gateLabel }}</div>
        </button>
      </div>

      <div class="d-flex align-center justify-space-between mb-2">
        <div class="text-subtitle-2">{{ t('projectManagement.standing.weekTitle') }}</div>
        <v-btn variant="text" size="small" @click="emit('navigate', 'status')">
          {{ t('projectManagement.standing.openStatus') }}
        </v-btn>
      </div>
      <PmPeriodDigest
        compact
        :project-id="projectId"
        @navigate="emit('navigate', $event)"
        @open-meeting="emit('open-meeting', $event)"
      />

      <div class="text-subtitle-2 mt-6 mb-2">{{ t('projectManagement.standing.openTitle') }}</div>
      <p v-if="openItems.length === 0" class="text-body-2 text-medium-emphasis mb-0">
        {{ t('projectManagement.standing.openEmpty') }}
      </p>
      <button
        v-for="(item, index) in openItems"
        :key="`${item.flag}-${item.title}-${index}`"
        type="button"
        class="pm-open"
        @click="emit('navigate', actionTab(item.tab, item.flag))"
      >
        <span class="pm-open__flag">{{ flagLabel(item.flag) }}</span>
        <span class="pm-open__title">
          <span v-if="item.detail">{{ item.detail }} </span>{{ item.title }}
        </span>
        <span v-if="item.due" class="pm-open__due">{{ formatPmDate(item.due) }}</span>
      </button>
    </template>
  </div>
</template>

<style scoped>
.pm-facts {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: 8px;
}

.pm-fact {
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 10px;
  background: rgb(var(--v-theme-surface));
  color: rgb(var(--v-theme-on-surface));
  padding: 12px 14px;
  min-height: 84px;
}

button.pm-fact {
  font: inherit;
  cursor: pointer;
  width: 100%;
}

button.pm-fact:hover {
  border-color: rgb(var(--v-theme-primary));
}

.pm-fact__label {
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
  margin-bottom: 6px;
}

.pm-fact__value {
  font-weight: 650;
  font-size: 1.05rem;
}

.pm-fact--success { border-top: 3px solid rgb(var(--v-theme-success)); }
.pm-fact--warning { border-top: 3px solid rgb(var(--v-theme-warning)); }
.pm-fact--error { border-top: 3px solid rgb(var(--v-theme-error)); }

.pm-open {
  width: 100%;
  display: flex;
  align-items: baseline;
  gap: 12px;
  text-align: left;
  border: 0;
  border-bottom: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  background: none;
  color: inherit;
  font: inherit;
  padding: 10px 2px;
  cursor: pointer;
}

.pm-open:hover .pm-open__title {
  color: rgb(var(--v-theme-primary));
}

.pm-open__flag {
  flex: none;
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
  min-width: 7.5rem;
}

.pm-open__title {
  flex: 1;
}

.pm-open__due {
  flex: none;
  font-size: 0.75rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
}
</style>
