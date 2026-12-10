<script setup lang="ts">
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { fetchFromOperations } from '@/services/apiService';
import { matchDeliveryWorkspaces, type ResolvedDeliveryWorkspace } from '@/utils/deliveryReportWorkspaces';
import { useTheme } from 'vuetify';

definePageMeta({ layout: 'default' });

type Team = 'yazilim' | 'tasarim';

interface Summary {
  closedCount: number;
  points: number;
  unpointedCount: number;
  closerCount: number;
  rejectedCount: number;
  openCount: number;
  openPoints: number;
  openUnpointedCount: number;
  previousClosedCount: number;
  previousPoints: number;
}

interface PersonRow {
  personId: string | null;
  name: string;
  department: string | null;
  closedCount: number;
  points: number;
  unpointedCount: number;
  workspaceCount: number;
}

interface WorkspaceRow {
  workspaceId: string;
  name: string;
  closedCount: number;
  points: number;
  unpointedCount: number;
  closerCount: number;
  topCloserId: string | null;
  topCloserName: string | null;
  openCount: number;
}

interface ItemRow {
  id: string;
  key: string;
  title: string;
  workspaceId: string;
  stateName: string | null;
  rejected: boolean;
  points: number | null;
  assigneeId: string | null;
  assigneeName: string | null;
  closerId: string | null;
  closerName: string | null;
  closedAt: string;
}

interface ReportBody {
  from: string;
  to: string;
  summary: Summary;
  people: PersonRow[];
  workspaces: WorkspaceRow[];
  items: ItemRow[];
  truncated: boolean;
}

const ZONE = 'Europe/Istanbul';
const auth = useAuthStore();

const breadcrumbs = [
  { text: 'AnkaraBT', disabled: false, href: '/dashboards/analytical' },
  { text: 'Haftalık üretim', disabled: true, href: '#' },
];

const allowed = computed(() => {
  if (auth.isAdmin || auth.isManager) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'admins' || group === 'managers');
});

const fromDay = ref('');
const toDay = ref('');
const toTime = ref('17:00');
const preset = ref<'week' | 'mail' | ''>('week');
const loading = ref(false);
const errorText = ref('');
const report = ref<ReportBody | null>(null);
const areas = ref<ResolvedDeliveryWorkspace[]>([]);
const missing = ref<string[]>([]);
const selectedCloser = ref<string | null>(null);
const showRejected = ref(false);

const personHeaders = [
  { title: 'Kişi', key: 'name' },
  { title: 'Departman', key: 'department' },
  { title: 'Kapanan', key: 'closedCount', align: 'end' as const },
  { title: 'Puan', key: 'points', align: 'end' as const },
  { title: 'Puansız', key: 'unpointedCount', align: 'end' as const },
  { title: 'Alan', key: 'workspaceCount', align: 'end' as const },
];

const areaHeaders = [
  { title: 'Çalışma alanı', key: 'name' },
  { title: 'Kapanan', key: 'closedCount', align: 'end' as const },
  { title: 'Puan', key: 'points', align: 'end' as const },
  { title: 'Puansız', key: 'unpointedCount', align: 'end' as const },
  { title: 'Kapatan', key: 'closerCount', align: 'end' as const },
  { title: 'En çok kapatan', key: 'topCloserName' },
  { title: 'Açık', key: 'openCount', align: 'end' as const },
];

const itemHeaders = [
  { title: 'Kod', key: 'key' },
  { title: 'İş', key: 'title' },
  { title: 'Alan', key: 'workspaceName' },
  { title: 'Küme', key: 'teamLabel' },
  { title: 'Durum', key: 'stateName' },
  { title: 'Puan', key: 'points', align: 'end' as const },
  { title: 'Atanan', key: 'assigneeName' },
  { title: 'Kapatan', key: 'closerName' },
  { title: 'Kapandı', key: 'closedLabel' },
];

const teams: { id: Team; label: string }[] = [
  { id: 'yazilim', label: 'Yazılım' },
  { id: 'tasarim', label: 'Tasarım' },
];

const windowLabel = computed(() => {
  if (!fromDay.value || !toDay.value) return '';
  return `${labelDay(fromDay.value)} 00:00 – ${labelDay(toDay.value)} ${toTime.value || '00:00'}, İstanbul`;
});

const previousLabel = computed(() => {
  const summary = report.value?.summary;
  if (!summary) return '';
  return `Önceki eşit aralıkta ${summary.previousClosedCount} iş ve ${formatPoints(summary.previousPoints)} puan kapandı.`;
});

const peopleRows = computed(() =>
  (report.value?.people ?? []).map((row) => ({ ...row, rowKey: row.personId ?? '' })),
);

const selectedPerson = computed(() =>
  peopleRows.value.find((row) => row.rowKey === (selectedCloser.value ?? '')) ?? null,
);

const visibleItems = computed(() => {
  const rows = report.value?.items ?? [];
  return rows
    .filter((row) => (showRejected.value ? row.rejected : !row.rejected))
    .filter((row) => selectedCloser.value == null || (row.closerId ?? '') === selectedCloser.value)
    .map((row) => {
      const area = areas.value.find((item) => item.id === row.workspaceId);
      return {
        ...row,
        workspaceName: area?.title || report.value?.workspaces.find((item) => item.workspaceId === row.workspaceId)?.name || '—',
        teamLabel: area?.team === 'tasarim' ? 'Tasarım' : area?.team === 'yazilim' ? 'Yazılım' : '—',
        closedLabel: formatWhen(row.closedAt),
        pointsLabel: row.points == null ? '—' : formatPoints(row.points),
        profileHref: `/apps/operation-core/work-items/${encodeURIComponent(row.id)}/profile`,
      };
    });
});

function rowsOf(team: Team) {
  const ids = new Set(areas.value.filter((area) => area.team === team).map((area) => area.id));
  return (report.value?.workspaces ?? []).filter((row) => ids.has(row.workspaceId));
}

const theme = useTheme();
const TEAM_COLOR: Record<Team, string> = { yazilim: '#5D87FF', tasarim: '#7C4DFF' };
const AREA_COLORS = ['#5D87FF', '#49BEFF', '#13DEB9', '#FFAE1F', '#FA896B', '#7C4DFF', '#26A69A', '#EC407A', '#8D6E63', '#42A5F5'];

const kpis = computed(() => {
  const summary = report.value?.summary;
  if (!summary) return [];
  return [
    { key: 'closed', label: 'Kapanan iş', value: String(summary.closedCount), hint: deltaHint(summary.closedCount, summary.previousClosedCount, 'iş'), color: 'success', icon: 'mdi-check-circle-outline' },
    { key: 'points', label: 'İş puanı', value: formatPoints(summary.points), hint: deltaHint(summary.points, summary.previousPoints, 'puan'), color: 'primary', icon: 'mdi-star-circle-outline' },
    { key: 'plain', label: 'Puansız kapanan', value: String(summary.unpointedCount), hint: 'Puanı yazılmamış kapanış', color: 'warning', icon: 'mdi-help-circle-outline' },
    { key: 'people', label: 'Kapatan kişi', value: String(summary.closerCount), hint: 'En az bir iş kapatan', color: 'info', icon: 'mdi-account-group-outline' },
    { key: 'rejected', label: 'Reddedilen', value: String(summary.rejectedCount), hint: 'Puana girmez', color: 'error', icon: 'mdi-close-circle-outline' },
    { key: 'open', label: 'Açık iş', value: String(summary.openCount), hint: `Açık puan ${formatPoints(summary.openPoints)}`, color: 'secondary', icon: 'mdi-clipboard-text-outline' },
  ];
});

const rankedPeople = computed(() =>
  [...peopleRows.value]
    .filter((row) => row.closedCount > 0)
    .sort((a, b) => b.points - a.points || b.closedCount - a.closedCount)
    .slice(0, 10),
);

const peopleMeasure = computed(() => (rankedPeople.value.some((row) => row.points > 0) ? 'points' : 'closed'));

const teamSlices = computed(() =>
  teams.map((team) => {
    const rows = rowsOf(team.id);
    return {
      label: team.label,
      color: TEAM_COLOR[team.id],
      points: rows.reduce((sum, row) => sum + row.points, 0),
      closed: rows.reduce((sum, row) => sum + row.closedCount, 0),
    };
  }),
);

const teamMeasure = computed(() => (teamSlices.value.some((row) => row.points > 0) ? 'points' : 'closed'));

const activeAreas = computed(() =>
  (report.value?.workspaces ?? [])
    .map((row) => ({
      ...row,
      team: areas.value.find((area) => area.id === row.workspaceId)?.team ?? 'yazilim' as Team,
    }))
    .filter((row) => row.closedCount > 0 || row.points > 0)
    .sort((a, b) => b.points - a.points || b.closedCount - a.closedCount),
);

const chartFore = computed(() => (theme.current.value.dark ? '#cbd5e1' : '#5a6a85'));
const chartGrid = computed(() => (theme.current.value.dark ? '#3a4558' : '#e8edf5'));

const personChart = computed(() => {
  const rows = [...rankedPeople.value].reverse();
  const usePoints = peopleMeasure.value === 'points';
  return {
    series: [{ name: usePoints ? 'Puan' : 'Kapanan iş', data: rows.map((row) => (usePoints ? row.points : row.closedCount)) }],
    options: {
      ...chartBase(),
      chart: { ...chartBase().chart, type: 'bar', height: Math.max(240, rows.length * 36) },
      colors: ['#5D87FF'],
      plotOptions: { bar: { horizontal: true, borderRadius: 6, barHeight: '62%' } },
      xaxis: { categories: rows.map((row) => row.name) },
      tooltip: { theme: theme.current.value.dark ? 'dark' : 'light' },
    },
  };
});

const teamChart = computed(() => {
  const usePoints = teamMeasure.value === 'points';
  return {
    series: teamSlices.value.map((row) => (usePoints ? row.points : row.closed)),
    options: {
      ...chartBase(),
      labels: teamSlices.value.map((row) => row.label),
      colors: teamSlices.value.map((row) => row.color),
      stroke: { width: 0 },
      plotOptions: {
        pie: {
          donut: {
            size: '68%',
            labels: {
              show: true,
              total: {
                show: true,
                label: usePoints ? 'Puan' : 'İş',
                color: chartFore.value,
                formatter: () => formatPoints(teamSlices.value.reduce((sum, row) => sum + (usePoints ? row.points : row.closed), 0)),
              },
            },
          },
        },
      },
      dataLabels: { enabled: true },
    },
  };
});

const areaChart = computed(() => ({
  series: [{ name: activeAreas.value.some((row) => row.points > 0) ? 'Puan' : 'Kapanan iş', data: activeAreas.value.map((row) => (row.points > 0 || activeAreas.value.some((item) => item.points > 0) ? row.points : row.closedCount)) }],
  options: {
    ...chartBase(),
    colors: activeAreas.value.map((row) => TEAM_COLOR[row.team]),
    plotOptions: { bar: { borderRadius: 6, columnWidth: '48%', distributed: true } },
    xaxis: {
      categories: activeAreas.value.map((row) => row.name),
      labels: { rotate: -30, trim: true, hideOverlappingLabels: false },
    },
    legend: { show: false },
    tooltip: { theme: theme.current.value.dark ? 'dark' : 'light' },
  },
}));

function chartBase() {
  return {
    chart: {
      fontFamily: 'inherit',
      foreColor: chartFore.value,
      background: 'transparent',
      toolbar: { show: false },
    },
    grid: { borderColor: chartGrid.value, strokeDashArray: 4 },
    dataLabels: { enabled: false },
    legend: { position: 'bottom' as const },
    tooltip: { theme: theme.current.value.dark ? 'dark' : 'light' },
  };
}

function deltaHint(current: number, previous: number, unit: string) {
  const diff = current - previous;
  if (Math.abs(diff) < 0.05) return `Önceki aralıkla aynı · ${formatPoints(previous)} ${unit}`;
  const sign = diff > 0 ? '+' : '';
  return `${sign}${formatPoints(diff)} ${unit} · önceki ${formatPoints(previous)}`;
}

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  return ((parts[0]?.[0] || '') + (parts[1]?.[0] || '')).toLocaleUpperCase('tr-TR') || '?';
}

function avatarColor(name: string) {
  const index = [...name].reduce((sum, char) => sum + char.charCodeAt(0), 0);
  return AREA_COLORS[index % AREA_COLORS.length];
}

function pointShare(points: number, team: Team) {
  const max = Math.max(...rowsOf(team).map((row) => row.points), 0);
  if (max <= 0) return 0;
  return Math.round((points / max) * 100);
}

function applyWeek() {
  const today = todayInIstanbul();
  const monday = mondayOf(today);
  fromDay.value = monday;
  toDay.value = today;
  toTime.value = timeInIstanbul(new Date());
  preset.value = 'week';
}

function applyMail() {
  const monday = mondayOf(fromDay.value || todayInIstanbul());
  fromDay.value = monday;
  toDay.value = fridayOf(monday);
  toTime.value = '17:00';
  preset.value = 'mail';
}

function markCustom() {
  preset.value = '';
}

async function loadAreas() {
  const payload = await fetchFromOperations('/api/v1/workspaces') as { items?: Record<string, unknown>[] };
  const items = (payload.items ?? []).map((row) => ({
    id: String(row.__dataId || row.dataId || ''),
    name: String(row.name || ''),
    prefix: String(row.workItemKeyPrefix || ''),
  })).filter((row) => row.id);
  const matched = matchDeliveryWorkspaces(items);
  areas.value = matched.found;
  missing.value = matched.missing.map((seed) => seed.name);
}

async function load() {
  if (!allowed.value) return;
  errorText.value = '';
  selectedCloser.value = null;
  if (!fromDay.value || !toDay.value || !toTime.value) {
    errorText.value = 'Başlangıç ve bitiş gerekli.';
    return;
  }
  const from = startOfDay(fromDay.value);
  const to = wallTime(toDay.value, toTime.value);
  if (to.getTime() <= from.getTime()) {
    errorText.value = 'Bitiş, başlangıçtan sonra olmalı.';
    report.value = null;
    return;
  }
  if (!areas.value.length) {
    errorText.value = 'Yazılım veya Tasarım çalışma alanı bulunamadı.';
    report.value = null;
    return;
  }
  loading.value = true;
  try {
    const ids = areas.value.map((area) => area.id).join(',');
    const query = `from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}&workspaceIds=${encodeURIComponent(ids)}`;
    report.value = await fetchFromOperations(`/api/v1/reports/delivery?${query}`) as ReportBody;
  } catch (error: unknown) {
    report.value = null;
    errorText.value = error instanceof Error ? error.message : 'Rapor alınamadı.';
  } finally {
    loading.value = false;
  }
}

function onPerson(_event: unknown, payload: { item: PersonRow }) {
  const key = payload.item.personId ?? '';
  selectedCloser.value = selectedCloser.value === key ? null : key;
}

function personRowProps(payload: { item: PersonRow }) {
  const key = payload.item.personId ?? '';
  return {
    class: selectedCloser.value === key ? 'bg-primary-lighten-5' : '',
    style: 'cursor: pointer',
  };
}

function formatPoints(value: number) {
  return new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 }).format(value);
}

function formatWhen(value: string) {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';
  return new Intl.DateTimeFormat('tr-TR', {
    timeZone: ZONE,
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date);
}

function labelDay(ymd: string) {
  const [year, month, day] = ymd.split('-');
  return `${day}.${month}.${year}`;
}

function todayInIstanbul() {
  return new Intl.DateTimeFormat('en-CA', {
    timeZone: ZONE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date());
}

function timeInIstanbul(instant: Date) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: ZONE,
    hourCycle: 'h23',
    hour: '2-digit',
    minute: '2-digit',
  }).formatToParts(instant);
  const pick = (type: string) => parts.find((part) => part.type === type)?.value || '00';
  return `${pick('hour')}:${pick('minute')}`;
}

function mondayOf(ymd: string) {
  const [year, month, day] = ymd.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  const weekday = date.getUTCDay();
  const delta = weekday === 0 ? 6 : weekday - 1;
  date.setUTCDate(date.getUTCDate() - delta);
  return ymdOf(date);
}

function fridayOf(monday: string) {
  const [year, month, day] = monday.split('-').map(Number);
  return ymdOf(new Date(Date.UTC(year, month - 1, day + 4)));
}

function ymdOf(date: Date) {
  const year = date.getUTCFullYear();
  const month = String(date.getUTCMonth() + 1).padStart(2, '0');
  const day = String(date.getUTCDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function zoneOffsetMs(instant: Date) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: ZONE,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  }).formatToParts(instant);
  const pick = (type: string) => Number(parts.find((part) => part.type === type)?.value || 0);
  const asUtc = Date.UTC(pick('year'), pick('month') - 1, pick('day'), pick('hour'), pick('minute'), pick('second'));
  return asUtc - instant.getTime();
}

function startOfDay(ymd: string) {
  const [year, month, day] = ymd.split('-').map(Number);
  const guess = new Date(Date.UTC(year, month - 1, day, 0, 0, 0));
  return new Date(guess.getTime() - zoneOffsetMs(guess));
}

function wallTime(ymd: string, hm: string) {
  const [year, month, day] = ymd.split('-').map(Number);
  const [hour, minute] = hm.split(':').map(Number);
  const guess = new Date(Date.UTC(year, month - 1, day, hour || 0, minute || 0, 0));
  return new Date(guess.getTime() - zoneOffsetMs(guess));
}

onMounted(async () => {
  applyWeek();
  if (!allowed.value) return;
  try {
    await loadAreas();
  } catch (error: unknown) {
    errorText.value = error instanceof Error ? error.message : 'Çalışma alanları alınamadı.';
    return;
  }
  await load();
});
</script>

<template>
  <div>
    <BaseBreadcrumb title="Haftalık üretim" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="!allowed" type="info" variant="tonal" class="mb-4">
      Bu raporu Yonetim, yöneticiler ve admins görür.
    </v-alert>
    <template v-else>
      <div class="d-flex flex-wrap align-end ga-3 mb-3">
        <v-btn-toggle :model-value="preset" density="comfortable" divided variant="outlined">
          <v-btn value="week" @click="applyWeek(); load()">Bu hafta</v-btn>
          <v-btn value="mail" @click="applyMail(); load()">Posta haftası</v-btn>
        </v-btn-toggle>
        <v-text-field
          v-model="fromDay"
          type="date"
          label="Başlangıç"
          density="comfortable"
          hide-details
          style="max-width: 170px"
          @update:model-value="markCustom(); load()"
        />
        <v-text-field
          v-model="toDay"
          type="date"
          label="Bitiş günü"
          density="comfortable"
          hide-details
          style="max-width: 170px"
          @update:model-value="markCustom(); load()"
        />
        <v-text-field
          v-model="toTime"
          type="time"
          label="Bitiş saati"
          density="comfortable"
          hide-details
          style="max-width: 140px"
          @update:model-value="markCustom(); load()"
        />
      </div>
      <p class="text-body-2 text-medium-emphasis mb-4">
        {{ windowLabel }} Sayı, işi kapatan kişiye yazılır. Reddedilen iş puana girmez. Açık iş, aralıktan bağımsız dönem sonu yüküdür.
      </p>
      <v-alert v-if="missing.length" type="warning" variant="tonal" class="mb-4">
        Listede olup bulunamayan alanlar: {{ missing.join(', ') }}.
      </v-alert>
      <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
      <v-alert v-if="report?.truncated" type="warning" variant="tonal" class="mb-4">
        Kayıt tavanına ulaşıldı. Sayılar bu aralığın tamamını kapsamayabilir.
      </v-alert>
      <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

      <template v-if="report">
        <v-row class="mb-2">
          <v-col v-for="card in kpis" :key="card.key" cols="12" sm="6" md="4" lg="2">
            <v-card class="delivery-kpi" :class="`delivery-kpi--${card.color}`" variant="flat">
              <v-card-text class="pa-4">
                <div class="d-flex align-center justify-space-between mb-3">
                  <span class="text-caption text-medium-emphasis">{{ card.label }}</span>
                  <v-avatar size="36" :color="card.color" variant="tonal">
                    <v-icon :icon="card.icon" size="20" />
                  </v-avatar>
                </div>
                <div class="text-h4 font-weight-bold">{{ card.value }}</div>
                <div class="text-caption text-medium-emphasis mt-1">{{ card.hint }}</div>
              </v-card-text>
            </v-card>
          </v-col>
        </v-row>
        <p class="text-body-2 text-medium-emphasis mb-4">{{ previousLabel }}</p>

        <v-row class="mb-2">
          <v-col cols="12" md="4">
            <v-card variant="outlined" class="h-100">
              <v-card-title class="text-subtitle-1">Kümelere göre {{ teamMeasure === 'points' ? 'puan' : 'kapanan iş' }}</v-card-title>
              <v-card-text>
                <ClientOnly>
                  <apexchart v-if="teamChart.series.some((value) => value > 0)" type="donut" height="280" :options="teamChart.options" :series="teamChart.series" />
                  <div v-else class="text-medium-emphasis text-center py-10">Bu aralıkta kapanan iş yok.</div>
                </ClientOnly>
              </v-card-text>
            </v-card>
          </v-col>
          <v-col cols="12" md="8">
            <v-card variant="outlined" class="h-100">
              <v-card-title class="text-subtitle-1">Kişilere göre {{ peopleMeasure === 'points' ? 'puan' : 'kapanan iş' }}</v-card-title>
              <v-card-text>
                <ClientOnly>
                  <apexchart v-if="rankedPeople.length" type="bar" :height="personChart.options.chart.height" :options="personChart.options" :series="personChart.series" />
                  <div v-else class="text-medium-emphasis text-center py-10">Bu aralıkta kapanan iş yok.</div>
                </ClientOnly>
              </v-card-text>
            </v-card>
          </v-col>
          <v-col cols="12">
            <v-card variant="outlined">
              <v-card-title class="text-subtitle-1 d-flex align-center ga-2">
                Çalışma alanları
                <v-chip size="x-small" color="primary" variant="flat">Yazılım</v-chip>
                <v-chip size="x-small" color="#7C4DFF" variant="flat">Tasarım</v-chip>
              </v-card-title>
              <v-card-text>
                <ClientOnly>
                  <apexchart v-if="activeAreas.length" type="bar" height="280" :options="areaChart.options" :series="areaChart.series" />
                  <div v-else class="text-medium-emphasis text-center py-8">Bu aralıkta alanı olan kapanış yok.</div>
                </ClientOnly>
              </v-card-text>
            </v-card>
          </v-col>
        </v-row>

        <v-card variant="outlined" class="mb-4">
          <v-card-title class="d-flex align-center text-subtitle-1">
            Kişiler
            <v-spacer />
            <v-btn v-if="selectedPerson" variant="text" size="small" @click="selectedCloser = null">Tümünü göster</v-btn>
          </v-card-title>
          <v-card-subtitle v-if="selectedPerson" class="pb-2">{{ selectedPerson.name }} kapatmaları listeleniyor.</v-card-subtitle>
          <v-data-table
            :headers="personHeaders"
            :items="peopleRows"
            item-value="rowKey"
            density="comfortable"
            :items-per-page="10"
            :row-props="personRowProps"
            @click:row="onPerson"
          >
            <template #item.name="{ item }">
              <div class="d-flex align-center ga-2 py-1">
                <v-avatar size="28" :color="avatarColor(item.name)">
                  <span class="text-caption font-weight-bold text-white">{{ initials(item.name) }}</span>
                </v-avatar>
                <span class="font-weight-medium">{{ item.name }}</span>
              </div>
            </template>
            <template #item.department="{ item }">{{ item.department || '—' }}</template>
            <template #item.points="{ item }">
              <v-chip size="small" color="primary" variant="tonal">{{ formatPoints(item.points) }}</v-chip>
            </template>
            <template #no-data>Bu aralıkta kapanan iş yok.</template>
          </v-data-table>
        </v-card>

        <template v-for="team in teams" :key="team.id">
          <v-card variant="outlined" class="mb-4">
            <v-card-title class="text-subtitle-1 d-flex align-center ga-2">
              <v-avatar size="12" :color="TEAM_COLOR[team.id]" />
              {{ team.label }}
            </v-card-title>
            <v-data-table
              :headers="areaHeaders"
              :items="rowsOf(team.id)"
              item-value="workspaceId"
              density="comfortable"
              :items-per-page="-1"
              hide-default-footer
            >
              <template #item.name="{ item }">
                <div class="py-1" style="min-width: 160px">
                  <div class="font-weight-medium">{{ item.name }}</div>
                  <v-progress-linear class="mt-1" :model-value="pointShare(item.points, team.id)" :color="TEAM_COLOR[team.id]" height="5" rounded />
                </div>
              </template>
              <template #item.points="{ item }">{{ formatPoints(item.points) }}</template>
              <template #item.topCloserName="{ item }">{{ item.topCloserName || '—' }}</template>
              <template #no-data>Bu kümede alan yok.</template>
            </v-data-table>
          </v-card>
        </template>

        <v-card variant="outlined">
          <v-card-title class="d-flex align-center text-subtitle-1">
            İşler
            <v-spacer />
            <v-switch v-model="showRejected" label="Reddedilenler" density="compact" hide-details color="error" />
          </v-card-title>
          <v-data-table
            :headers="itemHeaders"
            :items="visibleItems"
            item-value="id"
            density="comfortable"
            :items-per-page="15"
          >
            <template #item.key="{ item }">
              <NuxtLink :to="item.profileHref" class="text-primary font-weight-medium">{{ item.key || '—' }}</NuxtLink>
            </template>
            <template #item.teamLabel="{ item }">
              <v-chip size="small" :color="item.teamLabel === 'Tasarım' ? '#7C4DFF' : 'primary'" variant="tonal">{{ item.teamLabel }}</v-chip>
            </template>
            <template #item.points="{ item }">{{ item.pointsLabel }}</template>
            <template #item.assigneeName="{ item }">{{ item.assigneeName || '—' }}</template>
            <template #item.stateName="{ item }">
              <v-chip size="small" :color="item.rejected ? 'error' : 'success'" variant="tonal">{{ item.stateName || '—' }}</v-chip>
            </template>
            <template #no-data>Bu süzgeçte iş yok.</template>
          </v-data-table>
        </v-card>
      </template>
    </template>
  </div>
</template>

<style scoped>
.delivery-kpi {
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-top: 3px solid rgb(var(--v-theme-primary));
  background: rgb(var(--v-theme-surface));
}
.delivery-kpi--success { border-top-color: rgb(var(--v-theme-success)); }
.delivery-kpi--primary { border-top-color: rgb(var(--v-theme-primary)); }
.delivery-kpi--warning { border-top-color: rgb(var(--v-theme-warning)); }
.delivery-kpi--info { border-top-color: rgb(var(--v-theme-info)); }
.delivery-kpi--error { border-top-color: rgb(var(--v-theme-error)); }
.delivery-kpi--secondary { border-top-color: rgb(var(--v-theme-secondary)); }
</style>
