<script setup lang="ts">
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { fetchFromDataGateway } from '@/services/apiService';

definePageMeta({ layout: 'default' });

type Row = Record<string, unknown>;
type Card = { key: string; label: string; value: number };
type Person = { personId?: string; name: string; entry: string; exit: string; started: string; startedAt?: string | null };
type AbsentPerson = { personId?: string; name: string };
type LivePayload = {
  stamp?: number;
  unchanged?: boolean;
  cards?: Card[];
  inside?: Person[];
  breaks?: Person[];
  left?: Person[];
  absent?: AbsentPerson[];
  message?: string;
};

const auth = useAuthStore();
const config = useRuntimeConfig();

const locationKey = ref('');
const locations = ref<Row[]>([]);
const cards = ref<Card[]>([]);
const inside = ref<Person[]>([]);
const breaks = ref<Person[]>([]);
const left = ref<Person[]>([]);
const absent = ref<AbsentPerson[]>([]);
const errorText = ref('');
const loading = ref(false);
const acting = ref(false);
const ask = ref<{ kind: 'return' | 'withdraw'; person: Person } | null>(null);
const returnMinutes = ref(1);
const returnMax = ref(0);
const seenStamp = ref<number | null>(null);
const tick = ref(Date.now());

let pollTimer = 0;
let clockTimer = 0;

const breadcrumbs = [
  { text: 'AnkaraBT', disabled: false, href: '/dashboards/analytical' },
  { text: 'PDKS', disabled: true, href: '#' },
  { text: 'Anlık durum', disabled: true, href: '#' },
];

const locationItems = computed(() => locations.value.map((row) => ({
  title: String(row.title || row.locationKey || ''),
  value: String(row.locationKey || ''),
})));

function gateway() {
  return String(config.public.gatewayUrl || '').replace(/\/$/, '');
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

function elapsed(startedAt?: string | null) {
  if (!startedAt) return '';
  const start = new Date(startedAt).getTime();
  if (!Number.isFinite(start)) return '';
  const seconds = Math.max(0, Math.floor((tick.value - start) / 1000));
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const rest = seconds % 60;
  if (hours > 0) return `${hours} sa ${String(minutes).padStart(2, '0')} dk`;
  return `${minutes} dk ${String(rest).padStart(2, '0')} sn`;
}

async function loadLocations() {
  const payload = await fetchFromDataGateway('/api/v1/data/pdks_lokasyonlar?limit=200&expand=false');
  locations.value = asRows(payload).filter((row) => row.active !== false && row.locationKey);
  if (!locationKey.value && locationItems.value.length) locationKey.value = locationItems.value[0].value;
  if (!locationItems.value.length) errorText.value = 'Lokasyon bulunamadı.';
}

async function refresh(force = false) {
  if (!locationKey.value) return;
  const stamp = force ? '' : (seenStamp.value ?? '');
  const url = `${gateway()}/extensions/api/v1/pdks/live?locationKey=${encodeURIComponent(locationKey.value)}&stamp=${stamp}`;
  const payload = await $fetch<LivePayload>(url, {
    headers: { Authorization: `Bearer ${auth.accessToken}` },
  });
  if (typeof payload.stamp === 'number') seenStamp.value = payload.stamp;
  if (payload.unchanged) return;
  cards.value = Array.isArray(payload.cards) ? payload.cards : [];
  inside.value = Array.isArray(payload.inside) ? payload.inside : [];
  breaks.value = Array.isArray(payload.breaks) ? payload.breaks : [];
  left.value = Array.isArray(payload.left) ? payload.left : [];
  absent.value = Array.isArray(payload.absent) ? payload.absent : [];
}

function initial(name: string) {
  const letter = name.trim().charAt(0);
  return letter ? letter.toLocaleUpperCase('tr-TR') : '?';
}

function wholeMinutes(startedAt?: string | null, at = Date.now()) {
  if (!startedAt) return 0;
  const start = new Date(startedAt).getTime();
  if (!Number.isFinite(start)) return 0;
  return Math.max(0, Math.floor((at - start) / 60000));
}

function clock(value: Date) {
  void tick.value;
  return new Intl.DateTimeFormat('tr-TR', {
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
    timeZone: 'Europe/Istanbul',
  }).format(value);
}

function openAsk(kind: 'return' | 'withdraw', person: Person) {
  if (!person.personId || acting.value) return;
  ask.value = { kind, person };
  if (kind === 'return') {
    returnMax.value = wholeMinutes(person.startedAt);
    returnMinutes.value = Math.max(1, returnMax.value);
  }
}

function previewReturn() {
  const person = ask.value?.person;
  if (!person?.startedAt || returnMinutes.value >= returnMax.value) return clock(new Date());
  return clock(new Date(new Date(person.startedAt).getTime() + returnMinutes.value * 60000));
}

async function confirmAsk() {
  const current = ask.value;
  if (!current?.person.personId || acting.value) return;
  if (current.kind === 'return' && returnMax.value >= 1
    && (!Number.isInteger(returnMinutes.value) || returnMinutes.value < 1 || returnMinutes.value > returnMax.value)) {
    errorText.value = 'Süre, sonraki geçişten ve şu andan ileriye yazılamaz.';
    return;
  }
  acting.value = true;
  errorText.value = '';
  try {
    await $fetch(`${gateway()}/extensions/api/v1/pdks/live/${current.kind === 'return' ? 'return' : 'withdraw-exit'}`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${auth.accessToken}` },
      body: current.kind === 'return'
        ? {
            personId: current.person.personId,
            minutes: returnMax.value >= 1 ? Math.min(returnMax.value, Math.max(1, returnMinutes.value)) : undefined,
            useNow: returnMax.value < 1 || returnMinutes.value >= returnMax.value,
          }
        : { personId: current.person.personId },
    });
    ask.value = null;
    seenStamp.value = null;
    await reload(true);
  } catch (error: unknown) {
    errorText.value = messageOf(error) || 'İşlem yazılamadı.';
    ask.value = null;
  } finally {
    acting.value = false;
  }
}

async function reload(force = false) {
  if (force) loading.value = true;
  errorText.value = '';
  try {
    await refresh(force);
  } catch (error: unknown) {
    errorText.value = messageOf(error) || 'Anlık durum alınamadı.';
  } finally {
    loading.value = false;
  }
}

watch(locationKey, () => {
  seenStamp.value = null;
  cards.value = [];
  inside.value = [];
  breaks.value = [];
  left.value = [];
  absent.value = [];
  void reload(true);
});

onMounted(async () => {
  clockTimer = window.setInterval(() => { tick.value = Date.now(); }, 1000);
  try {
    await loadLocations();
  } catch (error: unknown) {
    errorText.value = messageOf(error) || 'Lokasyonlar alınamadı.';
  }
  pollTimer = window.setInterval(() => { void reload(false); }, 3000);
});

onUnmounted(() => {
  window.clearInterval(pollTimer);
  window.clearInterval(clockTimer);
});
</script>

<template>
  <div class="live-page" :aria-busy="loading">
    <BaseBreadcrumb title="Anlık durum" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div class="live-toolbar">
      <v-select
        v-model="locationKey"
        :items="locationItems"
        label="Lokasyon"
        density="comfortable"
        hide-details
        variant="outlined"
        class="live-location"
      />
      <span>Bugün, Europe/Istanbul. Liste kabul edilen her geçişte yenilenir.</span>
    </div>

    <div class="live-stats">
      <article v-for="card in cards" :key="card.key" class="live-stat" :class="`is-${card.key}`">
        <span>{{ card.label }}</span>
        <strong>{{ card.value }}</strong>
      </article>
    </div>

    <div class="live-board">
      <section class="live-panel is-inside">
        <header>
          <h2>İçeride</h2>
          <span>{{ inside.length }}</span>
        </header>
        <ul>
          <li v-for="(person, index) in inside" :key="`${person.personId || person.name}-${index}`">
            <i>{{ initial(person.name) }}</i>
            <div>
              <strong>{{ person.name }}</strong>
              <small>Giriş {{ person.entry }}</small>
            </div>
            <em class="chip chip-in">İçeride</em>
          </li>
          <li v-if="!inside.length" class="empty">İçeride kimse yok.</li>
        </ul>
      </section>

      <section class="live-panel is-break">
        <header>
          <h2>Molada</h2>
          <span>{{ breaks.length }}</span>
        </header>
        <ul>
          <li v-for="(person, index) in breaks" :key="`${person.personId || person.name}-${index}`">
            <i>{{ initial(person.name) }}</i>
            <div>
              <strong>{{ person.name }}</strong>
              <small>Başlangıç {{ person.started }}</small>
            </div>
            <em class="chip chip-break">{{ elapsed(person.startedAt) || 'Mola' }}</em>
            <button type="button" :disabled="acting || !person.personId" @click="openAsk('return', person)">Dönüş</button>
          </li>
          <li v-if="!breaks.length" class="empty">Molada kimse yok.</li>
        </ul>
      </section>

      <section class="live-panel is-left">
        <header>
          <h2>Çıkan</h2>
          <span>{{ left.length }}</span>
        </header>
        <ul>
          <li v-for="(person, index) in left" :key="`${person.personId || person.name}-${index}`">
            <i>{{ initial(person.name) }}</i>
            <div>
              <strong>{{ person.name }}</strong>
              <small>Giriş {{ person.entry }} · Çıkış {{ person.exit }}</small>
            </div>
            <button type="button" class="ghost" :disabled="acting || !person.personId" @click="openAsk('withdraw', person)">Çıkışı geri al</button>
          </li>
          <li v-if="!left.length" class="empty">Çıkan kimse yok.</li>
        </ul>
      </section>

      <section class="live-panel is-absent">
        <header>
          <h2>Gelmeyen</h2>
          <span>{{ absent.length }}</span>
        </header>
        <ul>
          <li v-for="(person, index) in absent" :key="`${person.personId || person.name}-${index}`">
            <i>{{ initial(person.name) }}</i>
            <div>
              <strong>{{ person.name }}</strong>
              <small>Bugün girişi yok</small>
            </div>
            <em class="chip chip-absent">Gelmedi</em>
          </li>
          <li v-if="!absent.length" class="empty">Herkesin bugün girişi var.</li>
        </ul>
      </section>
    </div>

    <v-dialog :model-value="ask != null" max-width="440" @update:model-value="(open) => { if (!open) ask = null }">
      <v-card v-if="ask" rounded="lg">
        <v-card-title class="text-h6">
          {{ ask.kind === 'return' ? 'Moladan dönüş' : 'Çıkışı geri al' }}
        </v-card-title>
        <v-card-text>
          <div v-if="ask.kind === 'return'">
            <p>{{ ask.person.name }} moladan dönsün mü? Mola {{ ask.person.started }} başladı.</p>
            <v-text-field
              v-if="returnMax >= 1"
              v-model.number="returnMinutes"
              type="number"
              :min="1"
              :max="returnMax"
              label="Süre (dakika)"
              density="comfortable"
              hide-details
              class="mb-3"
            />
            <p class="mb-0">Dönüş {{ returnMax >= 1 ? previewReturn() : clock(new Date()) }} olarak yazılır.</p>
          </div>
          <p v-else class="mb-0">
            {{ ask.person.name }} çıkışı geri alınsın mı? Çıkış {{ ask.person.exit }}. Satır durur, kabul düşer.
          </p>
        </v-card-text>
        <v-card-actions class="px-4 pb-4">
          <v-spacer />
          <v-btn variant="text" :disabled="acting" @click="ask = null">Vazgeç</v-btn>
          <v-btn color="primary" variant="flat" :loading="acting" @click="confirmAsk">
            {{ ask.kind === 'return' ? 'Dönüşü yaz' : 'Geri al' }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<style scoped>
.live-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 16px;
  margin-bottom: 16px;
}
.live-toolbar span {
  color: rgba(var(--v-theme-on-surface), 0.62);
  font-size: 0.92rem;
}
.live-location {
  min-width: 240px;
  max-width: 320px;
}
.live-stats {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 12px;
  margin-bottom: 16px;
}
.live-stat {
  border-radius: 16px;
  padding: 14px 16px 12px;
  background: rgb(var(--v-theme-surface));
  border: 1px solid rgba(var(--v-theme-on-surface), 0.08);
  box-shadow: 0 8px 24px rgba(15, 23, 42, 0.04);
}
.live-stat span {
  display: block;
  font-size: 0.82rem;
  color: rgba(var(--v-theme-on-surface), 0.62);
}
.live-stat strong {
  display: block;
  margin-top: 4px;
  font-size: 1.8rem;
  line-height: 1.1;
  font-variant-numeric: tabular-nums;
}
.live-stat.is-arrived strong { color: rgb(var(--v-theme-primary)); }
.live-stat.is-inside strong { color: rgb(var(--v-theme-success)); }
.live-stat.is-break strong { color: rgb(var(--v-theme-warning)); }
.live-stat.is-left strong { color: rgb(var(--v-theme-info)); }
.live-stat.is-absent strong { color: rgb(var(--v-theme-error)); }
.live-board {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}
.live-panel {
  border-radius: 16px;
  background: rgb(var(--v-theme-surface));
  border: 1px solid rgba(var(--v-theme-on-surface), 0.08);
  overflow: hidden;
}
.live-panel header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 14px 16px;
  border-bottom: 1px solid rgba(var(--v-theme-on-surface), 0.08);
}
.live-panel h2 {
  margin: 0;
  font-size: 1rem;
  font-weight: 650;
}
.live-panel header span {
  min-width: 28px;
  padding: 2px 8px;
  border-radius: 999px;
  text-align: center;
  font-size: 0.82rem;
  font-weight: 700;
}
.live-panel.is-inside header span { background: rgba(var(--v-theme-success), 0.16); color: rgb(var(--v-theme-success)); }
.live-panel.is-break header span { background: rgba(var(--v-theme-warning), 0.18); color: rgb(var(--v-theme-warning)); }
.live-panel.is-left header span { background: rgba(var(--v-theme-info), 0.16); color: rgb(var(--v-theme-info)); }
.live-panel.is-absent header span { background: rgba(var(--v-theme-error), 0.14); color: rgb(var(--v-theme-error)); }
.live-panel ul {
  list-style: none;
  margin: 0;
  padding: 6px 0;
}
.live-panel li {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 16px;
}
.live-panel li.empty {
  color: rgba(var(--v-theme-on-surface), 0.55);
}
.live-panel i {
  width: 36px;
  height: 36px;
  border-radius: 12px;
  display: grid;
  place-items: center;
  font-style: normal;
  font-weight: 700;
  background: rgba(var(--v-theme-primary), 0.12);
  color: rgb(var(--v-theme-primary));
  flex: 0 0 auto;
}
.live-panel.is-break i { background: rgba(var(--v-theme-warning), 0.16); color: rgb(var(--v-theme-warning)); }
.live-panel.is-left i { background: rgba(var(--v-theme-info), 0.14); color: rgb(var(--v-theme-info)); }
.live-panel.is-absent i { background: rgba(var(--v-theme-error), 0.12); color: rgb(var(--v-theme-error)); }
.live-panel li div { min-width: 0; flex: 1; }
.live-panel strong, .live-panel small { display: block; }
.live-panel small { color: rgba(var(--v-theme-on-surface), 0.58); }
.chip {
  font-style: normal;
  font-size: 0.75rem;
  font-weight: 700;
  padding: 4px 8px;
  border-radius: 999px;
  white-space: nowrap;
}
.chip-in { background: rgba(var(--v-theme-success), 0.14); color: rgb(var(--v-theme-success)); }
.chip-break { background: rgba(var(--v-theme-warning), 0.18); color: rgb(var(--v-theme-warning)); }
.chip-absent { background: rgba(var(--v-theme-error), 0.12); color: rgb(var(--v-theme-error)); }
.live-panel button {
  border: 0;
  border-radius: 999px;
  padding: 7px 12px;
  background: rgb(var(--v-theme-primary));
  color: rgb(var(--v-theme-on-primary));
  font-weight: 650;
  cursor: pointer;
}
.live-panel button.ghost {
  background: transparent;
  color: rgb(var(--v-theme-primary));
  border: 1px solid rgba(var(--v-theme-primary), 0.45);
}
.live-panel button:disabled { opacity: 0.5; cursor: default; }
@media (max-width: 1100px) {
  .live-stats { grid-template-columns: repeat(3, minmax(0, 1fr)); }
}
@media (max-width: 720px) {
  .live-stats, .live-board { grid-template-columns: 1fr; }
  .live-panel li { flex-wrap: wrap; }
}
</style>
