<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { fetchFromDataGateway } from '@/services/apiService';
import { useUserStore } from '@/stores/apps/user';

definePageMeta({ layout: 'default' });

type Row = Record<string, unknown>;
type ViewName = 'list' | 'month' | 'day' | 'people';

const userStore = useUserStore();
const loading = ref(true);
const errorText = ref('');
const capped = ref(false);
const activities = ref<Row[]>([]);
const accounts = ref<Row[]>([]);
const sources = ref<Row[]>([]);
const programs = ref<Row[]>([]);
const personNames = ref<Record<string, string>>({});
const view = ref<ViewName>('list');
const programId = ref('');
const sourceId = ref('');
const state = ref('');
const personId = ref('');
const monthCursor = ref(new Date());
const dayCursor = ref(new Date());
const focusHour = ref<number | null>(null);

const breadcrumbs = [
  { text: 'AnkaraBT-CRM', disabled: false, href: '/apps/automated-forms/view/crm-accounts-form' },
  { text: 'Görüşmeler', disabled: true, href: '#' },
];

const weekdays = ['Pt', 'Sa', 'Ça', 'Pe', 'Cu', 'Ct', 'Pz'];
const hours = Array.from({ length: 12 }, (_, index) => index + 8);
const kindLabel: Record<string, string> = { call: 'Arama', meeting: 'Toplantı', email: 'E-posta', note: 'Not' };
const statusLabel: Record<string, string> = { planned: 'Planlandı', done: 'Yapıldı', cancelled: 'İptal' };
const outcomeLabel: Record<string, string> = { interested: 'İlgili', follow_up: 'Takip', unfit: 'Uygun değil' };
const statusColor: Record<string, string> = { planned: 'info', done: 'success', cancelled: 'secondary' };

function rowsOf(payload: unknown): Row[] {
  if (Array.isArray(payload)) return payload as Row[];
  if (payload && typeof payload === 'object') {
    const row = payload as Row;
    for (const key of ['data', 'items', 'results']) {
      if (Array.isArray(row[key])) return row[key] as Row[];
    }
  }
  return [];
}

function relationId(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (value && typeof value === 'object') {
    const row = value as Row;
    return String(row.__dataId || row.dataId || row.id || '').trim();
  }
  return '';
}

function personIds(value: unknown): string[] {
  const list = Array.isArray(value) ? value : value ? [value] : [];
  return list.map((item) => relationId(item)).filter(Boolean);
}

function parseWhen(value: unknown): Date | null {
  if (typeof value !== 'string' || !value.trim()) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

function sameDay(left: Date, right: Date): boolean {
  return left.getFullYear() === right.getFullYear()
    && left.getMonth() === right.getMonth()
    && left.getDate() === right.getDate();
}

const accountById = computed(() => {
  const map = new Map<string, Row>();
  for (const account of accounts.value) {
    const id = relationId(account.__dataId || account);
    if (id) map.set(id, account);
  }
  return map;
});

function accountOf(activity: Row): Row | undefined {
  return accountById.value.get(relationId(activity.accountId));
}

function accountName(activity: Row): string {
  const embedded = activity.accountId;
  if (embedded && typeof embedded === 'object') {
    const name = (embedded as Row).name;
    if (typeof name === 'string' && name.trim()) return name.trim();
  }
  const account = accountOf(activity);
  return String(account?.name || 'Müşteri');
}

function accountHref(activity: Row): string {
  const id = relationId(activity.accountId);
  return id ? `/apps/automated-forms/view/crm-accounts-form?editId=${encodeURIComponent(id)}` : '#';
}

const matched = computed(() => activities.value.filter((activity) => {
  const account = accountOf(activity);
  if (programId.value && relationId(account?.programId) !== programId.value) return false;
  if (sourceId.value && relationId(account?.sourceId) !== sourceId.value) return false;
  const count = Number(activity.postponeCount) || 0;
  if (state.value === 'postponed') return activity.status === 'planned' && count > 0;
  if (state.value && activity.status !== state.value) return false;
  if (personId.value && !personIds(activity.staffIds).includes(personId.value)) return false;
  return true;
}));

const summary = computed(() => {
  let planned = 0;
  let done = 0;
  let cancelled = 0;
  let postponed = 0;
  let total = 0;
  for (const activity of matched.value) {
    if (activity.kind === 'email') continue;
    total += 1;
    if (activity.status === 'planned') planned += 1;
    else if (activity.status === 'done') done += 1;
    else if (activity.status === 'cancelled') cancelled += 1;
    if (activity.status === 'planned' && (Number(activity.postponeCount) || 0) > 0) postponed += 1;
  }
  return { planned, done, cancelled, postponed, total };
});

const listed = computed(() => {
  return matched.value.filter((activity) => {
    const at = parseWhen(activity.occurredAt);
    if (!at) return focusHour.value == null;
    if (focusHour.value == null) return true;
    return sameDay(at, dayCursor.value) && at.getHours() === focusHour.value;
  }).sort((left, right) => String(right.occurredAt || '').localeCompare(String(left.occurredAt || '')));
});

const monthTitle = computed(() => monthCursor.value.toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' }));
const dayTitle = computed(() => dayCursor.value.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' }));

const monthCells = computed(() => {
  const first = new Date(monthCursor.value.getFullYear(), monthCursor.value.getMonth(), 1);
  const lead = (first.getDay() + 6) % 7;
  const start = new Date(first);
  start.setDate(1 - lead);
  return Array.from({ length: 42 }, (_, index) => {
    const day = new Date(start);
    day.setDate(start.getDate() + index);
    return day;
  });
});

function onDay(day: Date): Row[] {
  return matched.value.filter((activity) => {
    if (activity.kind === 'email') return false;
    const at = parseWhen(activity.occurredAt);
    return !!at && sameDay(at, day);
  });
}

function stateText(activity: Row): string {
  if (activity.kind === 'email') {
    if (activity.status === 'done') return 'Gönderildi';
    if (activity.status === 'planned') return 'Gönderilmedi';
  }
  return statusLabel[String(activity.status)] || String(activity.status || '');
}

function countStatus(rows: Row[], status: string): number {
  return rows.filter((row) => row.status === status).length;
}

function shiftMonth(amount: number) {
  const next = new Date(monthCursor.value);
  next.setMonth(next.getMonth() + amount);
  monthCursor.value = next;
}

function shiftDay(amount: number) {
  const next = new Date(dayCursor.value);
  next.setDate(next.getDate() + amount);
  dayCursor.value = next;
  focusHour.value = null;
}

function openDay(day: Date) {
  dayCursor.value = day;
  focusHour.value = null;
  view.value = 'day';
}

function openHour(hour: number) {
  focusHour.value = hour;
  view.value = 'list';
}

function clearHour() {
  focusHour.value = null;
}

const dayRows = computed(() => onDay(dayCursor.value));

function inHour(hour: number): Row[] {
  return dayRows.value.filter((activity) => parseWhen(activity.occurredAt)?.getHours() === hour);
}

const outsideHours = computed(() => dayRows.value.filter((activity) => {
  const hour = parseWhen(activity.occurredAt)?.getHours();
  return hour == null || hour < 8 || hour > 19;
}));

const people = computed(() => {
  const lanes = new Map<string, Row[]>();
  for (const activity of dayRows.value) {
    const ids = personIds(activity.staffIds);
    const keys = ids.length ? ids : [''];
    for (const id of keys) {
      const list = lanes.get(id) || [];
      list.push(activity);
      lanes.set(id, list);
    }
  }
  return [...lanes.entries()]
    .map(([id, rows]) => ({
      id,
      name: id ? (personNames.value[id] || id) : 'Atanmamış',
      rows: rows.sort((left, right) => String(left.occurredAt || '').localeCompare(String(right.occurredAt || ''))),
    }))
    .sort((left, right) => left.name.localeCompare(right.name, 'tr'));
});

const personOptions = computed(() => {
  const ids = new Set<string>();
  for (const activity of activities.value) {
    for (const id of personIds(activity.staffIds)) ids.add(id);
  }
  return [...ids]
    .map((id) => ({ id, name: personNames.value[id] || id }))
    .sort((left, right) => left.name.localeCompare(right.name, 'tr'));
});

function clock(activity: Row): string {
  const at = parseWhen(activity.occurredAt);
  if (!at) return '';
  return at.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
}

function whenText(activity: Row): string {
  const at = parseWhen(activity.occurredAt);
  if (!at) return '';
  return at.toLocaleString('tr-TR', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
}

async function resolvePeople() {
  const ids = new Set<string>();
  for (const activity of activities.value) {
    for (const id of personIds(activity.staffIds)) ids.add(id);
  }
  if (!ids.size) return;
  try {
    const users = await userStore.fetchUsersByIds([...ids]);
    const next: Record<string, string> = {};
    for (const user of users) {
      const label = [user.firstName, user.lastName].filter(Boolean).join(' ').trim() || user.username || user.email || '';
      if (!label) continue;
      for (const key of [user.id, user.userId, user.keycloakUserId]) {
        if (key) next[String(key)] = label;
      }
    }
    personNames.value = next;
  } catch {
    personNames.value = {};
  }
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [activityPayload, accountPayload, sourcePayload, programPayload] = await Promise.all([
      fetchFromDataGateway('/api/v1/data/crm_activities?skip=0&limit=500&expand=true&sort=-occurredAt', 'GET'),
      fetchFromDataGateway('/api/v1/data/crm_accounts?skip=0&limit=500&expand=false', 'GET'),
      fetchFromDataGateway('/api/v1/data/crm_sources?skip=0&limit=200', 'GET'),
      fetchFromDataGateway('/api/v1/data/crm_programs?skip=0&limit=200', 'GET'),
    ]);
    activities.value = rowsOf(activityPayload);
    accounts.value = rowsOf(accountPayload);
    sources.value = rowsOf(sourcePayload);
    programs.value = rowsOf(programPayload);
    capped.value = activities.value.length >= 500;
    await resolvePeople();
  } catch (error: unknown) {
    const row = error as { message?: string };
    errorText.value = row?.message || 'Görüşmeler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Görüşmeler" :breadcrumbs="breadcrumbs" />

    <v-card variant="outlined" class="rounded-lg mb-4">
      <v-card-text class="d-flex flex-wrap ga-3 align-center">
        <v-select
          v-model="programId"
          :items="programs"
          item-title="name"
          item-value="__dataId"
          label="Program"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 180px; max-width: 240px"
        />
        <v-select
          v-model="sourceId"
          :items="sources"
          item-title="name"
          item-value="__dataId"
          label="Kaynak"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 180px; max-width: 240px"
        />
        <v-select
          v-model="state"
          :items="[
            { title: 'Planlandı', value: 'planned' },
            { title: 'Ertelenen', value: 'postponed' },
            { title: 'Yapıldı', value: 'done' },
            { title: 'İptal', value: 'cancelled' },
          ]"
          label="Hal"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 160px; max-width: 200px"
        />
        <v-select
          v-model="personId"
          :items="personOptions"
          item-title="name"
          item-value="id"
          label="Bizim taraf"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          style="min-width: 180px; max-width: 240px"
        />
        <v-spacer />
        <v-btn-toggle v-model="view" mandatory density="compact" color="primary" variant="outlined" divided>
          <v-btn value="list" size="small">Liste</v-btn>
          <v-btn value="month" size="small">Ay</v-btn>
          <v-btn value="day" size="small">Gün</v-btn>
          <v-btn value="people" size="small">Kişiler</v-btn>
        </v-btn-toggle>
      </v-card-text>
    </v-card>

    <div class="d-flex flex-wrap ga-2 mb-4">
      <v-chip variant="tonal" color="info">Planlandı {{ summary.planned }}</v-chip>
      <v-chip variant="tonal" color="warning">Ertelenen {{ summary.postponed }}</v-chip>
      <v-chip variant="tonal" color="success">Yapıldı {{ summary.done }}</v-chip>
      <v-chip variant="tonal">İptal {{ summary.cancelled }}</v-chip>
      <v-chip v-if="capped" variant="outlined">Son 500 görüşme</v-chip>
    </div>

    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Görüşmeler yükleniyor.</div>

    <template v-else>
      <v-card v-if="view === 'list'" variant="outlined" class="rounded-lg">
        <v-card-title v-if="focusHour != null" class="d-flex align-center">
          <span class="text-body-1">{{ dayTitle }} {{ String(focusHour).padStart(2, '0') }}:00</span>
          <v-spacer />
          <v-btn size="small" variant="text" @click="clearHour">Saat süzgecini kaldır</v-btn>
        </v-card-title>
        <v-table density="comfortable">
          <thead>
            <tr>
              <th>Başlangıç</th>
              <th>Müşteri</th>
              <th>Tür</th>
              <th>Hal</th>
              <th>Sonuç</th>
              <th>Skor</th>
              <th>Bizim taraf</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="listed.length === 0">
              <td colspan="7" class="text-medium-emphasis">Bu süzgeçte görüşme yok.</td>
            </tr>
            <tr v-for="activity in listed" :key="String(activity.__dataId)">
              <td>{{ whenText(activity) }}</td>
              <td>
                <NuxtLink :to="accountHref(activity)" class="text-primary">{{ accountName(activity) }}</NuxtLink>
              </td>
              <td>{{ kindLabel[String(activity.kind)] || activity.kind }}</td>
              <td>
                <v-chip size="x-small" variant="tonal" :color="statusColor[String(activity.status)] || 'secondary'">
                  {{ stateText(activity) }}
                </v-chip>
                <v-chip v-if="Number(activity.postponeCount) > 0" size="x-small" variant="tonal" color="warning" class="ml-1">
                  ×{{ activity.postponeCount }}
                </v-chip>
              </td>
              <td>{{ outcomeLabel[String(activity.outcome || '')] || '—' }}</td>
              <td>{{ activity.score ?? '—' }}</td>
              <td>{{ personIds(activity.staffIds).map((id) => personNames[id] || id).join(', ') || '—' }}</td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card v-else-if="view === 'month'" variant="outlined" class="rounded-lg">
        <v-card-title class="d-flex align-center">
          <v-btn icon size="small" variant="text" @click="shiftMonth(-1)"><v-icon icon="mdi-chevron-left" /></v-btn>
          <span class="text-subtitle-1 text-capitalize">{{ monthTitle }}</span>
          <v-btn icon size="small" variant="text" @click="shiftMonth(1)"><v-icon icon="mdi-chevron-right" /></v-btn>
        </v-card-title>
        <v-card-text>
          <div class="crm-meetings-month">
            <div v-for="name in weekdays" :key="name" class="text-caption text-medium-emphasis text-center">{{ name }}</div>
            <button
              v-for="day in monthCells"
              :key="day.toISOString()"
              type="button"
              class="crm-meetings-day"
              :class="{ 'crm-meetings-day--muted': day.getMonth() !== monthCursor.getMonth() }"
              @click="openDay(day)"
            >
              <span class="text-caption">{{ day.getDate() }}</span>
              <span v-if="countStatus(onDay(day), 'planned')" class="text-info">{{ countStatus(onDay(day), 'planned') }} plan</span>
              <span v-if="countStatus(onDay(day), 'done')" class="text-success">{{ countStatus(onDay(day), 'done') }} yapıldı</span>
              <span v-if="countStatus(onDay(day), 'cancelled')" class="text-medium-emphasis">{{ countStatus(onDay(day), 'cancelled') }} iptal</span>
            </button>
          </div>
        </v-card-text>
      </v-card>

      <v-card v-else-if="view === 'day'" variant="outlined" class="rounded-lg">
        <v-card-title class="d-flex align-center">
          <v-btn icon size="small" variant="text" @click="shiftDay(-1)"><v-icon icon="mdi-chevron-left" /></v-btn>
          <span class="text-subtitle-1">{{ dayTitle }}</span>
          <v-btn icon size="small" variant="text" @click="shiftDay(1)"><v-icon icon="mdi-chevron-right" /></v-btn>
        </v-card-title>
        <v-card-text class="d-flex flex-column ga-2">
          <button
            v-for="hour in hours"
            :key="hour"
            type="button"
            class="crm-meetings-hour"
            @click="openHour(hour)"
          >
            <strong>{{ String(hour).padStart(2, '0') }}:00</strong>
            <v-chip size="x-small" variant="tonal" color="info">{{ countStatus(inHour(hour), 'planned') }}</v-chip>
            <v-chip size="x-small" variant="tonal" color="success">{{ countStatus(inHour(hour), 'done') }}</v-chip>
            <v-chip size="x-small" variant="tonal">{{ countStatus(inHour(hour), 'cancelled') }}</v-chip>
            <span class="text-caption text-medium-emphasis text-truncate">
              {{ inHour(hour).slice(0, 3).map((activity) => accountName(activity)).join(' · ') }}
            </span>
          </button>
          <div v-if="outsideHours.length" class="text-caption text-medium-emphasis">
            08:00–19:00 dışında {{ outsideHours.length }} görüşme var.
          </div>
        </v-card-text>
      </v-card>

      <div v-else>
        <div class="d-flex align-center mb-3">
          <v-btn icon size="small" variant="text" @click="shiftDay(-1)"><v-icon icon="mdi-chevron-left" /></v-btn>
          <span class="text-subtitle-1">{{ dayTitle }}</span>
          <v-btn icon size="small" variant="text" @click="shiftDay(1)"><v-icon icon="mdi-chevron-right" /></v-btn>
        </div>
        <p v-if="people.length === 0" class="text-body-2 text-medium-emphasis">Bu günde görüşme yok.</p>
        <v-row v-else>
          <v-col v-for="lane in people" :key="lane.id || 'none'" cols="12" md="4">
            <v-card variant="outlined" class="rounded-lg">
              <v-card-title class="text-subtitle-1">{{ lane.name }}</v-card-title>
              <v-card-text class="d-flex flex-column ga-2">
                <NuxtLink
                  v-for="activity in lane.rows"
                  :key="String(activity.__dataId) + lane.id"
                  :to="accountHref(activity)"
                  class="crm-meetings-lane text-decoration-none"
                >
                  <span>{{ clock(activity) }}</span>
                  <span class="text-truncate">{{ accountName(activity) }}</span>
                  <v-chip size="x-small" variant="tonal" :color="statusColor[String(activity.status)] || 'secondary'">
                    {{ statusLabel[String(activity.status)] || '' }}
                  </v-chip>
                </NuxtLink>
              </v-card-text>
            </v-card>
          </v-col>
        </v-row>
      </div>
    </template>
  </div>
</template>

<style scoped>
.crm-meetings-month {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 4px;
}

.crm-meetings-day,
.crm-meetings-hour {
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 8px;
  background: transparent;
  color: inherit;
  cursor: pointer;
}

.crm-meetings-day {
  min-height: 84px;
  padding: 4px;
  display: flex;
  flex-direction: column;
  gap: 2px;
  font-size: 11px;
}

.crm-meetings-day--muted {
  opacity: 0.45;
}

.crm-meetings-hour {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
}

.crm-meetings-lane {
  display: flex;
  align-items: center;
  gap: 8px;
  color: inherit;
}
</style>
