<script setup lang="ts">
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import PdksPassagePhoto from '@/components/apps/pdks/PdksPassagePhoto.vue';
import { fetchFromDataGateway } from '@/services/apiService';

definePageMeta({ layout: 'default' });

type Row = Record<string, unknown>;
type Person = { personId: string; name: string };
type Passage = {
  id: string;
  time: string;
  direction: string;
  door: string;
  location: string;
  mark: string;
  note: string;
  hasPhoto: boolean;
  canAdjustReturn?: boolean;
  returnMinutes?: number;
  maxReturnMinutes?: number;
  returnOpen?: boolean;
  breakAt?: string;
};
type Day = {
  date: string;
  absent: boolean;
  open: boolean;
  breakCount: number;
  breakMinutes: number;
  workMinutes: number | null;
  events: Passage[];
};

const ZONE = 'Europe/Istanbul';
const LABELS: Record<string, string> = { in: 'Giriş', out: 'Çıkış', break: 'Mola', return: 'Dönüş' };
const auth = useAuthStore();
const config = useRuntimeConfig();
const route = useRoute();
const router = useRouter();

const today = todayInIstanbul();
const from = ref(textQuery('from') || monthStart(today));
const to = ref(textQuery('to') || monthEnd(today));
const locationKey = ref(textQuery('locationKey'));
const personId = ref(textQuery('personId'));
const locations = ref<Row[]>([]);
const people = ref<Person[]>([]);
const name = ref('');
const days = ref<Day[]>([]);
const openDays = ref<Record<string, boolean>>({});
const errorText = ref('');
const loading = ref(false);
const acting = ref(false);
const adjust = ref<Passage | null>(null);
const adjustMinutes = ref(1);

const breadcrumbs = [
  { text: 'AnkaraBT', disabled: false, href: '/dashboards/analytical' },
  { text: 'PDKS', disabled: true, href: '#' },
  { text: 'Kişi kaydı', disabled: true, href: '#' },
];

const locationItems = computed(() => [
  { title: 'Tümü', value: '' },
  ...locations.value.map((row) => ({
    title: String(row.title || row.locationKey || ''),
    value: String(row.locationKey || ''),
  })),
]);

const personItems = computed(() => people.value.map((person) => ({ title: person.name, value: person.personId })));

const reportTo = computed(() => ({
  path: '/apps/pdks/rapor',
  query: {
    from: from.value,
    to: to.value,
    ...(locationKey.value ? { locationKey: locationKey.value } : {}),
  },
}));

const preset = computed(() => {
  if (from.value === today && to.value === today) return 'today';
  if (from.value === weekStart(today) && to.value === today) return 'week';
  if (from.value === monthStart(today) && to.value === monthEnd(today)) return 'month';
  return '';
});

function textQuery(key: string) {
  const value = route.query[key];
  return typeof value === 'string' ? value : '';
}

function gateway() {
  return String(config.public.gatewayUrl || '').replace(/\/$/, '');
}

function todayInIstanbul() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: ZONE, year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
}

function shift(iso: string, daysToAdd: number) {
  const [year, month, day] = iso.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  date.setUTCDate(date.getUTCDate() + daysToAdd);
  return date.toISOString().slice(0, 10);
}

function weekStart(iso: string) {
  const [year, month, day] = iso.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  const weekday = date.getUTCDay();
  return shift(iso, weekday === 0 ? -6 : 1 - weekday);
}

function monthStart(iso: string) {
  return `${iso.slice(0, 8)}01`;
}

function monthEnd(iso: string) {
  const [year, month] = iso.split('-').map(Number);
  const date = new Date(Date.UTC(year, month, 0));
  return date.toISOString().slice(0, 10);
}

function asRows(payload: unknown): Row[] {
  if (Array.isArray(payload)) return payload as Row[];
  if (payload && typeof payload === 'object') {
    const data = (payload as { data?: unknown }).data;
    if (Array.isArray(data)) return data as Row[];
  }
  return [];
}

function messageOf(error: unknown) {
  const data = (error as { data?: { message?: string; error?: { message?: string } } })?.data;
  return data?.error?.message || data?.message || (error instanceof Error ? error.message : '');
}

function span(minutes: number) {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours > 0 && rest > 0) return `${hours} sa ${rest} dk`;
  if (hours > 0) return `${hours} sa`;
  return `${rest} dk`;
}

function status(day: Day) {
  if (day.absent) return 'Gelmedi';
  if (day.open) return 'Sürüyor';
  return 'Kapandı';
}

function dayLabel(iso: string) {
  const [year, month, day] = iso.split('-').map(Number);
  return new Intl.DateTimeFormat('tr-TR', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, day)));
}

function label(direction: string) {
  return LABELS[direction] || direction;
}

function showDays(next: Day[]) {
  days.value = next;
  const first = next.find((day) => !day.absent);
  openDays.value = first ? { [first.date]: true } : {};
}

function isOpen(date: string) {
  return openDays.value[date] === true;
}

function toggleDay(date: string) {
  openDays.value = { ...openDays.value, [date]: !isOpen(date) };
}

function tone(kind: string, direction: string) {
  if (direction === 'in' && kind === 'gec') return 'late-in';
  if (kind === 'zamaninda') return 'on-time';
  if (direction === 'out' && kind === 'erken') return 'early-out';
  if (direction === 'out' && kind === 'gec') return 'late-out';
  return '';
}

function markNote(kind: string, direction: string) {
  if (direction === 'in' && kind === 'gec') return 'geç';
  if (direction === 'out' && kind === 'erken') return 'erken';
  if (direction === 'out' && kind === 'gec') return 'geç';
  return '';
}

function clock(value: Date) {
  return new Intl.DateTimeFormat('tr-TR', {
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
    timeZone: ZONE,
  }).format(value);
}

function openAdjust(event: Passage) {
  if (acting.value) return;
  adjust.value = event;
  adjustMinutes.value = Math.max(1, event.returnMinutes || event.maxReturnMinutes || 1);
}

function adjustPreview() {
  const event = adjust.value;
  if (!event?.breakAt) return '';
  const max = event.maxReturnMinutes || 0;
  if (event.returnOpen && adjustMinutes.value >= max) return clock(new Date());
  return clock(new Date(new Date(event.breakAt).getTime() + adjustMinutes.value * 60000));
}

async function confirmAdjust() {
  const event = adjust.value;
  if (!event || !personId.value || acting.value) return;
  const max = event.maxReturnMinutes || 0;
  if (max >= 1 && (!Number.isInteger(adjustMinutes.value) || adjustMinutes.value < 1 || adjustMinutes.value > max)) {
    errorText.value = 'Süre, sonraki geçişten ve şu andan ileriye yazılamaz.';
    return;
  }
  const minutes = max >= 1 ? adjustMinutes.value : undefined;
  acting.value = true;
  errorText.value = '';
  try {
    await $fetch(`${gateway()}/extensions/api/v1/pdks/people/${encodeURIComponent(personId.value)}/breaks/${encodeURIComponent(event.id)}/return`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${auth.accessToken}` },
      body: {
        minutes,
        useNow: event.returnOpen === true && (max < 1 || adjustMinutes.value >= max),
      },
    });
    adjust.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = messageOf(error) || 'Dönüş güncellenemedi.';
  } finally {
    acting.value = false;
  }
}

function choose(start: string, end: string) {
  from.value = start;
  to.value = end;
  void load();
}

async function loadLocations() {
  const payload = await fetchFromDataGateway('/api/v1/data/pdks_lokasyonlar?limit=200&expand=false');
  locations.value = asRows(payload).filter((row) => row.active !== false && row.locationKey);
}

async function loadPeople() {
  const payload = await $fetch<{ people?: Person[] }>(`${gateway()}/extensions/api/v1/pdks/roster`, {
    headers: { Authorization: `Bearer ${auth.accessToken}` },
  });
    const roster = Array.isArray(payload.people) ? payload.people : [];
    const extra = people.value.filter((person) => !roster.some((item) => item.personId === person.personId));
    people.value = [...roster, ...extra];
}

async function load() {
  const query: Record<string, string> = { from: from.value, to: to.value };
  if (personId.value) query.personId = personId.value;
  if (locationKey.value) query.locationKey = locationKey.value;
  await router.replace({ query });

  if (!personId.value) {
    name.value = '';
    showDays([]);
    return;
  }

  loading.value = true;
  errorText.value = '';
  try {
    const payload = await $fetch<{ name?: string; days?: Day[] }>(
      `${gateway()}/extensions/api/v1/pdks/people/${encodeURIComponent(personId.value)}?from=${from.value}&to=${to.value}&locationKey=${encodeURIComponent(locationKey.value)}`,
      { headers: { Authorization: `Bearer ${auth.accessToken}` } },
    );
    name.value = payload.name || '';
    showDays(Array.isArray(payload.days) ? payload.days : []);
    if (name.value && !people.value.some((person) => person.personId === personId.value))
      people.value = [...people.value, { personId: personId.value, name: name.value }];
  } catch (error: unknown) {
    name.value = '';
    showDays([]);
    errorText.value = messageOf(error) || 'Kayıt alınamadı.';
  } finally {
    loading.value = false;
  }
}

onMounted(() => {
  void loadLocations().catch((error: unknown) => {
    errorText.value = messageOf(error) || 'Lokasyonlar alınamadı.';
  });
  void loadPeople().catch((error: unknown) => {
    errorText.value = messageOf(error) || 'Personel listesi alınamadı.';
  });
  void load();
});
</script>

<template>
  <div>
    <BaseBreadcrumb title="Kişi kaydı" :breadcrumbs="breadcrumbs" />
    <div class="d-flex flex-wrap align-end ga-3 mb-2">
      <v-select
        v-model="personId"
        :items="personItems"
        label="Personel"
        density="comfortable"
        hide-details
        style="min-width: 240px; max-width: 320px"
        @update:model-value="load"
      />
      <v-btn-toggle :model-value="preset" density="comfortable" divided variant="outlined" mandatory>
        <v-btn value="today" @click="choose(today, today)">Bugün</v-btn>
        <v-btn value="week" @click="choose(weekStart(today), today)">Bu hafta</v-btn>
        <v-btn value="month" @click="choose(monthStart(today), monthEnd(today))">Bu ay</v-btn>
      </v-btn-toggle>
      <v-text-field v-model="from" type="date" label="Başlangıç" density="comfortable" hide-details style="max-width: 180px" @update:model-value="load" />
      <v-text-field v-model="to" type="date" label="Bitiş" density="comfortable" hide-details style="max-width: 180px" @update:model-value="load" />
      <v-select
        v-model="locationKey"
        :items="locationItems"
        label="Lokasyon"
        density="comfortable"
        hide-details
        style="min-width: 220px; max-width: 280px"
        @update:model-value="load"
      />
      <v-btn variant="text" :to="reportTo">Rapora dön</v-btn>
    </div>
    <p class="text-body-2 text-medium-emphasis mb-4">
      <span class="legend late-in">Geç geliş</span>
      <span class="legend on-time">Zamanında</span>
      <span class="legend early-out">Erken çıkış</span>
      <span class="legend late-out">Geç çıkış</span>
      Geçiş karesi kimlik değildir. Doksan günden eski kare durmaz.
    </p>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <p v-if="!personId" class="text-body-2 text-medium-emphasis">Personel seçin.</p>

    <div v-else :class="{ 'opacity-50': loading }">
      <h2 class="text-h6 mb-4">{{ name }}</h2>
      <v-card v-for="day in days" :key="day.date" variant="outlined" class="rounded-lg mb-3">
        <button type="button" class="day-head" :aria-expanded="isOpen(day.date)" @click="toggleDay(day.date)">
          <span class="chevron" :class="{ open: isOpen(day.date) }" />
          <strong>{{ dayLabel(day.date) }}</strong>
          <span>{{ status(day) }}</span>
          <span v-if="day.workMinutes != null">Çalışma {{ span(day.workMinutes) }}</span>
          <span v-if="!day.absent">Mola {{ span(day.breakMinutes) }}</span>
        </button>
        <template v-if="isOpen(day.date)">
        <div v-for="event in day.events" :key="event.id" class="event">
          <PdksPassagePhoto :passage-id="event.id" :has-photo="event.hasPhoto" />
          <div>
            <div class="event-line" :class="tone(event.mark, event.direction)">
              <span class="time">{{ event.time }}</span>
              <strong>{{ label(event.direction) }}</strong>
              <span v-if="markNote(event.mark, event.direction)">{{ markNote(event.mark, event.direction) }}</span>
            </div>
            <div class="text-body-2 text-medium-emphasis">
              {{ event.door }}<span v-if="event.location"> · {{ event.location }}</span>
            </div>
            <div v-if="event.note" class="text-body-2">{{ event.note }}</div>
            <button v-if="event.canAdjustReturn" type="button" class="adjust" @click="openAdjust(event)">Dönüşü güncelle</button>
          </div>
        </div>
        </template>
      </v-card>
      <p v-if="!days.length && !loading" class="text-body-2 text-medium-emphasis">Bu aralıkta kayıt yok.</p>
    </div>

    <v-dialog :model-value="adjust != null" max-width="440" @update:model-value="(open) => { if (!open) adjust = null }">
      <v-card v-if="adjust" rounded="lg">
        <v-card-title class="text-h6">Dönüşü güncelle</v-card-title>
        <v-card-text>
          <p>{{ name }} molası {{ adjust.time }} başladı.</p>
          <v-text-field
            v-if="(adjust.maxReturnMinutes || 0) >= 1"
            v-model.number="adjustMinutes"
            type="number"
            :min="1"
            :max="adjust.maxReturnMinutes"
            label="Süre (dakika)"
            density="comfortable"
            hide-details
            class="mb-3"
          />
          <p class="mb-0">Dönüş {{ adjustPreview() }} olarak yazılır.</p>
        </v-card-text>
        <v-card-actions class="px-4 pb-4">
          <v-spacer />
          <v-btn variant="text" :disabled="acting" @click="adjust = null">Vazgeç</v-btn>
          <v-btn color="primary" variant="flat" :loading="acting" @click="confirmAdjust">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<style scoped>
.legend {
  margin-right: 14px;
  font-weight: 600;
}
.legend.late-in,
.event-line.late-in {
  color: #9a6700;
}
.legend.on-time,
.event-line.on-time {
  color: #0f9f6e;
}
.legend.early-out,
.event-line.early-out {
  color: #b91c1c;
}
.legend.late-out,
.event-line.late-out {
  color: rgb(var(--v-theme-primary));
}
.day-head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px 16px;
  width: 100%;
  padding: 12px 16px;
  border: 0;
  background: rgb(var(--v-theme-lightprimary));
  color: rgb(var(--v-theme-primary));
  text-align: left;
  cursor: pointer;
}
.chevron {
  width: 8px;
  height: 8px;
  border-right: 2px solid currentColor;
  border-bottom: 2px solid currentColor;
  transform: rotate(-45deg);
}
.chevron.open {
  transform: rotate(45deg);
}
.event {
  display: flex;
  gap: 14px;
  align-items: center;
  padding: 12px 16px;
  border-top: 1px solid rgb(var(--v-theme-borderColor));
}
.event-line {
  display: flex;
  gap: 8px;
  align-items: baseline;
}
.time {
  font-variant-numeric: tabular-nums;
}
.adjust {
  margin-top: 4px;
  padding: 0;
  border: 0;
  background: transparent;
  color: rgb(var(--v-theme-primary));
  font: inherit;
  cursor: pointer;
}
:global(.v-theme--dark) .legend.late-in,
:global(.v-theme--dark) .event-line.late-in {
  color: rgb(var(--v-theme-warning));
}
:global(.v-theme--dark) .legend.on-time,
:global(.v-theme--dark) .event-line.on-time {
  color: rgb(var(--v-theme-success));
}
:global(.v-theme--dark) .legend.early-out,
:global(.v-theme--dark) .event-line.early-out {
  color: rgb(var(--v-theme-error));
}
</style>
