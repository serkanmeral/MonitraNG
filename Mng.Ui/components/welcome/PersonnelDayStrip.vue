<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useAuthStore } from '@/stores/auth';
import { useAppI18n } from '@/composables/useAppI18n';

type DayEvent = {
  time: string;
  direction: string;
  door: string;
  location: string;
  mark: string;
  note: string;
};

type DayPayload = {
  member?: boolean;
  status?: string;
  entry?: string;
  exit?: string;
  breakMinutes?: number;
  open?: boolean;
  events?: DayEvent[];
  message?: string;
};

const auth = useAuthStore();
const config = useRuntimeConfig();
const { t } = useAppI18n();

const member = ref(false);
const status = ref('none');
const entry = ref('');
const exit = ref('');
const breakMinutes = ref(0);
const open = ref(false);
const events = ref<DayEvent[]>([]);
const errorText = ref('');
const loading = ref(false);

const visible = computed(() => member.value || !!errorText.value);

const nodes = computed(() => {
  const rows = events.value.map((item) => ({
    key: `${item.time}-${item.direction}-${item.note}`,
    time: item.time,
    label: directionLabel(item.direction),
    detail: [item.door, item.location].filter(Boolean).join(' · '),
    note: item.note,
    tone: tone(item.mark, item.direction),
    muted: item.note === 'Geri alındı',
  }));
  if (open.value && status.value !== 'none') {
    rows.push({
      key: 'open',
      time: '',
      label: t('welcome.personnel.day.open'),
      detail: '',
      note: '',
      tone: '',
      muted: true,
    });
  }
  return rows;
});

const summary = computed(() => {
  if (status.value === 'none') return t('welcome.personnel.day.absent');
  const parts = [t(`welcome.personnel.day.status.${status.value}`)];
  if (entry.value) parts.push(`${t('welcome.personnel.day.arrived')} ${entry.value}`);
  if (status.value === 'left' && exit.value) parts.push(exit.value);
  if (breakMinutes.value > 0) parts.push(t('welcome.personnel.day.breakSpan', { time: span(breakMinutes.value) }));
  return parts.join(' · ');
});

function directionLabel(direction: string) {
  const key = `welcome.personnel.day.direction.${direction}`;
  const label = t(key);
  return label === key ? direction : label;
}

function tone(mark: string, direction: string) {
  if (direction === 'in' && mark === 'gec') return 'late';
  if (mark === 'zamaninda') return 'on-time';
  if (direction === 'out' && mark === 'erken') return 'early';
  if (direction === 'out' && mark === 'gec') return 'late-out';
  return '';
}

function span(minutes: number) {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours > 0 && rest > 0) return `${hours} sa ${rest} dk`;
  if (hours > 0) return `${hours} sa`;
  return `${rest} dk`;
}

async function reload() {
  const token = auth.accessToken;
  const gateway = String(config.public.gatewayUrl || '').replace(/\/$/, '');
  if (!token || !gateway) {
    member.value = false;
    return;
  }
  loading.value = true;
  errorText.value = '';
  try {
    const payload = await $fetch<DayPayload>(`${gateway}/extensions/api/v1/pdks/me/today`, {
      headers: { Authorization: `Bearer ${token}` },
    });
    member.value = payload.member === true;
    status.value = payload.status || 'none';
    entry.value = payload.entry || '';
    exit.value = payload.exit || '';
    breakMinutes.value = payload.breakMinutes || 0;
    open.value = payload.open === true;
    events.value = Array.isArray(payload.events) ? payload.events : [];
  } catch {
    member.value = false;
    errorText.value = t('welcome.personnel.day.loadError');
  } finally {
    loading.value = false;
  }
}

onMounted(() => {
  void reload();
});

defineExpose({ reload });
</script>

<template>
  <v-card v-if="visible" variant="outlined" class="mb-4 personnel-day">
    <div class="d-flex align-center ga-2 px-4 pt-3">
      <v-icon icon="mdi-clock-outline" size="18" color="primary" />
      <span class="text-subtitle-2">{{ t('welcome.personnel.day.title') }}</span>
    </div>
    <v-card-text class="pt-2">
      <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-2" />
      <p v-if="errorText" class="text-body-2 text-medium-emphasis mb-0">{{ errorText }}</p>
      <template v-else-if="member">
        <p class="text-body-2 mb-3">{{ summary }}</p>
        <ol v-if="nodes.length" class="personnel-day__line">
          <li v-for="node in nodes" :key="node.key" :class="{ muted: node.muted }">
            <span class="time">{{ node.time }}</span>
            <span class="mark" :class="node.tone">{{ node.label }}</span>
            <span v-if="node.detail" class="detail">{{ node.detail }}</span>
            <span v-if="node.note" class="detail">{{ node.note }}</span>
          </li>
        </ol>
      </template>
    </v-card-text>
  </v-card>
</template>

<style scoped>
.personnel-day__line {
  list-style: none;
  margin: 0;
  padding: 0 0 0 12px;
  border-left: 2px solid rgba(var(--v-theme-primary), 0.35);
}

.personnel-day__line li {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 10px;
  align-items: baseline;
  padding: 0 0 10px 12px;
  position: relative;
}

.personnel-day__line li::before {
  content: '';
  position: absolute;
  left: -17px;
  top: 6px;
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: rgb(var(--v-theme-primary));
}

.personnel-day__line li.muted {
  color: rgba(var(--v-theme-on-surface), 0.62);
}

.personnel-day__line li.muted::before {
  background: rgba(var(--v-theme-on-surface), 0.38);
}

.time {
  min-width: 42px;
  font-variant-numeric: tabular-nums;
  font-weight: 600;
}

.mark.late,
.mark.early {
  color: #9a6700;
}

.mark.on-time {
  color: #0f9f6e;
}

.mark.late-out {
  color: rgb(var(--v-theme-primary));
}

.detail {
  color: rgba(var(--v-theme-on-surface), 0.7);
}
</style>
