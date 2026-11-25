<script setup lang="ts">
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { fetchFromDataGateway } from '@/services/apiService';

definePageMeta({ layout: 'default' });

type Raw = Record<string, unknown>;
type Line = {
  id: string;
  expenseId: string;
  no: string;
  personId: string;
  person: string;
  date: string;
  bucket: string;
  vendor: string;
  typeId: string;
  typeName: string;
  account: string;
  centerId: string;
  center: string;
  payment: string;
  paymentStatus: string;
  decision: string;
  approved: number;
  net: number;
  vat: number;
  deductible: number;
  rejected: number;
  approvedLine: boolean;
};

const ZONE = 'Europe/Istanbul';
const PAGE = 200;
const CAP = 2000;
const PAYMENT_LABEL: Record<string, string> = {
  cepten: 'Cepten',
  sirket_karti: 'Şirket kartı',
  avans: 'Avans',
};
const PAYMENT_STATUS: Record<string, string> = {
  bekliyor: 'Bekliyor',
  odenecek: 'Ödenecek',
  odendi: 'Ödendi',
  mahsup: 'Mahsup',
  gerekmez: 'Gerekmez',
};

const auth = useAuthStore();
const route = useRoute();
const router = useRouter();

const today = todayInIstanbul();
const mode = ref<'harcama' | 'kasa'>(textQuery('mode') === 'kasa' ? 'kasa' : 'harcama');
const from = ref(textQuery('from') || monthStart(today));
const to = ref(textQuery('to') || monthEnd(today));
const personId = ref(textQuery('person'));
const centerId = ref(textQuery('center'));
const typeId = ref(textQuery('type'));
const payment = ref(textQuery('payment'));
const groupBy = ref(textQuery('group'));
const centers = ref<Record<string, string>>({});
const rows = ref<Line[]>([]);
const openGroups = ref<string[]>([]);
const errorText = ref('');
const loading = ref(false);
const capped = ref(false);

const breadcrumbs = [
  { text: 'AnkaraBT', disabled: false, href: '/dashboards/analytical' },
  { text: 'Masraf', disabled: true, href: '#' },
  { text: 'Rapor', disabled: true, href: '#' },
];

const allowed = computed(() => {
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'idari isler' || group === 'admins');
});

const preset = computed(() => {
  if (from.value === monthStart(today) && to.value === monthEnd(today)) return 'month';
  if (from.value === weekStart(today) && to.value === today) return 'week';
  return '';
});

const filtered = computed(() => rows.value.filter((row) => {
  if (personId.value && row.personId !== personId.value) return false;
  if (centerId.value && row.centerId !== centerId.value) return false;
  if (typeId.value && row.typeId !== typeId.value) return false;
  if (mode.value === 'harcama' && payment.value && row.payment !== payment.value) return false;
  return true;
}));

const summary = computed(() => filtered.value.reduce((total, row) => {
  total.approved += row.approved;
  total.net += row.net;
  total.vat += row.vat;
  total.deductible += row.deductible;
  total.rejected += row.rejected;
  return total;
}, { approved: 0, net: 0, vat: 0, deductible: 0, rejected: 0 }));

const cards = computed(() => [
  { label: 'Onaylanan', value: money(summary.value.approved), color: 'success' },
  { label: 'Matrah', value: money(summary.value.net), color: '' },
  { label: 'KDV', value: money(summary.value.vat), color: '' },
  { label: 'İndirilecek KDV', value: money(summary.value.deductible), color: 'info' },
  { label: 'Reddedilen', value: money(summary.value.rejected), color: 'error' },
]);

const personItems = computed(() => options(rows.value, (row) => row.personId, (row) => row.person));
const centerItems = computed(() => options(rows.value, (row) => row.centerId, (row) => row.center));
const typeItems = computed(() => options(rows.value, (row) => row.typeId, (row) => row.typeName));
const paymentItems = [
  { title: 'Tümü', value: '' },
  { title: 'Cepten', value: 'cepten' },
  { title: 'Şirket kartı', value: 'sirket_karti' },
  { title: 'Avans', value: 'avans' },
];
const groupItems = [
  { title: 'Grup yok', value: '' },
  { title: 'Kişi', value: 'person' },
  { title: 'Merkez', value: 'center' },
  { title: 'Tür', value: 'type' },
  { title: 'Ay', value: 'month' },
];

const groups = computed(() => {
  const buckets = new Map<string, Line[]>();
  for (const row of filtered.value) {
    const key = groupKey(row);
    const list = buckets.get(key) || [];
    list.push(row);
    buckets.set(key, list);
  }
  return [...buckets.entries()]
    .map(([key, lines]) => ({
      key,
      label: groupLabel(key, lines[0]),
      count: lines.length,
      approved: sum(lines, 'approved'),
      net: sum(lines, 'net'),
      vat: sum(lines, 'vat'),
      lines: lines.sort(byDate),
    }))
    .sort((a, b) => a.label.localeCompare(b.label, 'tr'));
});

const flatRows = computed(() => [...filtered.value].sort(byDate));

function textQuery(key: string) {
  const value = route.query[key];
  return typeof value === 'string' ? value : '';
}

function todayInIstanbul() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: ZONE, year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
}

function shift(iso: string, days: number) {
  const [year, month, day] = iso.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  date.setUTCDate(date.getUTCDate() + days);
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
  return new Date(Date.UTC(year, month, 0)).toISOString().slice(0, 10);
}

function asRows(payload: unknown): Raw[] {
  if (Array.isArray(payload)) return payload as Raw[];
  if (payload && typeof payload === 'object') {
    const data = (payload as { data?: unknown }).data;
    if (Array.isArray(data)) return data as Raw[];
  }
  return [];
}

function recordOf(value: unknown): Raw | null {
  if (value && typeof value === 'object' && !Array.isArray(value)) return value as Raw;
  return null;
}

function idOf(value: unknown) {
  if (typeof value === 'string') return value;
  const row = recordOf(value);
  return String(row?.__dataId || row?.id || '');
}

function dayOf(value: unknown) {
  return String(value || '').slice(0, 10);
}

function amount(value: unknown) {
  const number = Number(value);
  return Number.isFinite(number) ? number : 0;
}

function money(value: number) {
  return `${new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value)} ₺`;
}

function showDate(iso: string) {
  if (!iso) return '—';
  const [year, month, day] = iso.split('-').map(Number);
  return new Intl.DateTimeFormat('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' }).format(new Date(Date.UTC(year, month - 1, day)));
}

function monthName(iso: string) {
  if (!iso) return '—';
  const [year, month] = iso.split('-').map(Number);
  return new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date(Date.UTC(year, month - 1, 1)));
}

function personOf(value: unknown) {
  const row = recordOf(value);
  if (!row) return { id: typeof value === 'string' ? value : '', name: '—' };
  const name = `${String(row.firstName || '').trim()} ${String(row.lastName || '').trim()}`.trim();
  return { id: String(row.__dataId || ''), name: name || String(row.username || '—') };
}

function messageOf(error: unknown) {
  const data = (error as { data?: { message?: string; error?: { message?: string } }; message?: string })?.data;
  return data?.error?.message || data?.message || (error as { message?: string })?.message || '';
}

function options(source: Line[], id: (row: Line) => string, label: (row: Line) => string) {
  const map = new Map<string, string>();
  for (const row of source) {
    const key = id(row);
    if (key && !map.has(key)) map.set(key, label(row) || '—');
  }
  return [{ title: 'Tümü', value: '' }, ...[...map.entries()].map(([value, title]) => ({ title, value })).sort((a, b) => a.title.localeCompare(b.title, 'tr'))];
}

function sum(source: Line[], field: 'approved' | 'net' | 'vat') {
  return source.reduce((total, row) => total + row[field], 0);
}

function byDate(a: Line, b: Line) {
  return b.date.localeCompare(a.date) || a.no.localeCompare(b.no, 'tr');
}

function groupKey(row: Line) {
  if (groupBy.value === 'person') return row.personId || '—';
  if (groupBy.value === 'center') return row.centerId || '—';
  if (groupBy.value === 'type') return row.typeId || '—';
  if (groupBy.value === 'month') return row.bucket.slice(0, 7) || '—';
  return '';
}

function groupLabel(key: string, row: Line) {
  if (groupBy.value === 'person') return row.person;
  if (groupBy.value === 'center') return row.center;
  if (groupBy.value === 'type') return row.account ? `${row.typeName} · ${row.account}` : row.typeName;
  if (groupBy.value === 'month') return monthName(`${key}-01`);
  return key;
}

function paymentLabel(value: string) {
  return PAYMENT_LABEL[value] || value || '—';
}

function statusLabel(value: string) {
  return PAYMENT_STATUS[value] || value || '—';
}

function paymentChip(value: string) {
  const color = value === 'sirket_karti' ? 'info' : value === 'avans' ? 'secondary' : 'primary';
  return { color, label: paymentLabel(value) };
}

function decisionCode(lineStatus: string, headerStatus: string) {
  if (lineStatus === 'reddedildi') return 'reddedildi';
  if (headerStatus === 'kismen_onaylandi') return 'kismen_onaylandi';
  return headerStatus || lineStatus;
}

function decisionChip(value: string) {
  const tone: Record<string, { label: string; color: string }> = {
    onaylandi: { label: 'Onaylandı', color: 'success' },
    reddedildi: { label: 'Reddedildi', color: 'error' },
    kismen_onaylandi: { label: 'Kısmen onaylandı', color: 'warning' },
    onayda: { label: 'Onayda', color: 'info' },
    bekliyor: { label: 'Bekliyor', color: 'info' },
    taslak: { label: 'Taslak', color: 'grey' },
  };
  return tone[value] || { label: value || '—', color: 'grey' };
}

function statusChip(value: string) {
  const tone: Record<string, { color: string; variant: 'tonal' | 'outlined' }> = {
    bekliyor: { color: 'grey', variant: 'tonal' },
    odenecek: { color: 'warning', variant: 'tonal' },
    odendi: { color: 'success', variant: 'tonal' },
    mahsup: { color: 'info', variant: 'tonal' },
    gerekmez: { color: 'grey', variant: 'outlined' },
  };
  return { ...(tone[value] || { color: 'grey', variant: 'tonal' as const }), label: statusLabel(value) };
}

function expenseTo(id: string) {
  return { path: '/apps/automated-forms/view/masraf-form', query: { editId: id, mode: 'view' } };
}

function toggleGroup(key: string) {
  openGroups.value = openGroups.value.includes(key)
    ? openGroups.value.filter((item) => item !== key)
    : [...openGroups.value, key];
}

function chooseRange(start: string, end: string) {
  from.value = start;
  to.value = end;
  void load();
}

function chooseMode(next: 'harcama' | 'kasa') {
  mode.value = next;
  if (next === 'kasa') payment.value = '';
  void load();
}

async function fetchPages(dataset: string, filter: string) {
  const collected: Raw[] = [];
  let skip = 0;
  while (collected.length < CAP) {
    const url = `/api/v1/data/${dataset}?skip=${skip}&limit=${PAGE}&expand=true&filter=${encodeURIComponent(filter)}`;
    const batch = asRows(await fetchFromDataGateway(url));
    collected.push(...batch);
    if (batch.length < PAGE) return { rows: collected, capped: false };
    skip += PAGE;
  }
  return { rows: collected, capped: true };
}

function toLine(raw: Raw, bucket: string): Line | null {
  const header = recordOf(raw.masrafId);
  const expenseId = idOf(raw.masrafId);
  if (!header || !expenseId) return null;
  const type = recordOf(raw.turId);
  const lineCenter = recordOf(raw.merkezId);
  const center = idOf(lineCenter ? raw.merkezId : header.merkezId);
  const person = personOf(raw.kisiId);
  const approvedLine = raw.durum === 'onaylandi';
  const vat = approvedLine ? amount(raw.onaylananKdv) : 0;
  return {
    id: String(raw.__dataId || ''),
    expenseId,
    no: String(header.no || '—'),
    personId: person.id,
    person: person.name,
    date: dayOf(raw.tarih),
    bucket: bucket || dayOf(raw.tarih),
    vendor: String(raw.satici || '').trim() || '—',
    typeId: idOf(raw.turId),
    typeName: String(type?.ad || '—'),
    account: String(type?.giderHesabi || '').trim(),
    centerId: center,
    center: String(lineCenter?.ad || centers.value[center] || '—'),
    payment: String(header.odemeTipi || ''),
    paymentStatus: String(header.odemeDurumu || ''),
    decision: decisionCode(String(raw.durum || ''), String(header.durum || '')),
    approved: approvedLine ? amount(raw.onaylananTutar) : 0,
    net: approvedLine ? amount(raw.onaylananMatrah) : 0,
    vat,
    deductible: approvedLine && type?.kdvIndirilir !== false ? vat : 0,
    rejected: approvedLine ? 0 : amount(raw.talepTutari),
    approvedLine,
  };
}

async function load() {
  if (!allowed.value) return;
  if (from.value > to.value) {
    errorText.value = 'Bitiş, başlangıçtan önce.';
    rows.value = [];
    return;
  }
  loading.value = true;
  errorText.value = '';
  capped.value = false;
  openGroups.value = [];
  const query: Record<string, string> = { mode: mode.value, from: from.value, to: to.value };
  if (personId.value) query.person = personId.value;
  if (centerId.value) query.center = centerId.value;
  if (typeId.value) query.type = typeId.value;
  if (payment.value) query.payment = payment.value;
  if (groupBy.value) query.group = groupBy.value;
  await router.replace({ query });
  try {
    const lines: Line[] = [];
    if (mode.value === 'kasa') {
      const headers = await fetchPages('masraf', `odemeTipi:eq:cepten,odemeDurumu:eq:odendi,odemeTarihi:gte:${from.value},odemeTarihi:lte:${to.value}`);
      capped.value = headers.capped;
      const ids = headers.rows.map((row) => String(row.__dataId || '')).filter(Boolean);
      if (ids.length) {
        const list = `[${ids.map((id) => `"${id}"`).join(',')}]`;
        const approved = await fetchPages('masraf_kalemleri', `durum:eq:onaylandi,masrafId:in:${list}`);
        const rejected = await fetchPages('masraf_kalemleri', `durum:eq:reddedildi,masrafId:in:${list}`);
        capped.value = capped.value || approved.capped || rejected.capped;
        const paidOn = new Map(headers.rows.map((row) => [String(row.__dataId || ''), dayOf(row.odemeTarihi)]));
        for (const raw of [...approved.rows, ...rejected.rows]) {
          const line = toLine(raw, paidOn.get(idOf(raw.masrafId)) || '');
          if (line) lines.push(line);
        }
      }
    } else {
      const approved = await fetchPages('masraf_kalemleri', `durum:eq:onaylandi,tarih:gte:${from.value},tarih:lte:${to.value}`);
      const rejected = await fetchPages('masraf_kalemleri', `durum:eq:reddedildi,tarih:gte:${from.value},tarih:lte:${to.value}`);
      capped.value = approved.capped || rejected.capped;
      for (const raw of [...approved.rows, ...rejected.rows]) {
        const line = toLine(raw, dayOf(raw.tarih));
        if (line) lines.push(line);
      }
    }
    rows.value = lines;
  } catch (error: unknown) {
    rows.value = [];
    errorText.value = messageOf(error) || 'Rapor alınamadı.';
  } finally {
    loading.value = false;
  }
}

onMounted(async () => {
  if (!allowed.value) return;
  try {
    const payload = await fetchFromDataGateway('/api/v1/data/masraf_merkezleri?skip=0&limit=200');
    const map: Record<string, string> = {};
    for (const row of asRows(payload)) map[String(row.__dataId || '')] = String(row.ad || row.kod || '—');
    centers.value = map;
  } catch (error: unknown) {
    errorText.value = messageOf(error) || 'Merkezler alınamadı.';
  }
  await load();
});
</script>

<template>
  <div>
    <BaseBreadcrumb title="Masraf raporu" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="!allowed" type="info" variant="tonal" class="mb-4">
      Bu raporu Yonetim, idari işler ve admins görür.
    </v-alert>
    <template v-else>
      <div class="d-flex flex-wrap align-end ga-3 mb-3">
        <v-btn-toggle :model-value="mode" density="comfortable" divided variant="outlined" mandatory>
          <v-btn value="harcama" @click="chooseMode('harcama')">Harcama</v-btn>
          <v-btn value="kasa" @click="chooseMode('kasa')">Kasa</v-btn>
        </v-btn-toggle>
        <v-btn-toggle :model-value="preset" density="comfortable" divided variant="outlined">
          <v-btn value="week" @click="chooseRange(weekStart(today), today)">Bu hafta</v-btn>
          <v-btn value="month" @click="chooseRange(monthStart(today), monthEnd(today))">Bu ay</v-btn>
        </v-btn-toggle>
        <v-text-field v-model="from" type="date" label="Başlangıç" density="comfortable" hide-details style="max-width: 170px" @update:model-value="load" />
        <v-text-field v-model="to" type="date" label="Bitiş" density="comfortable" hide-details style="max-width: 170px" @update:model-value="load" />
        <v-select v-model="personId" :items="personItems" label="Kişi" density="comfortable" hide-details style="min-width: 180px; max-width: 220px" />
        <v-select v-model="centerId" :items="centerItems" label="Merkez" density="comfortable" hide-details style="min-width: 180px; max-width: 220px" />
        <v-select v-model="typeId" :items="typeItems" label="Tür" density="comfortable" hide-details style="min-width: 160px; max-width: 200px" />
        <v-select v-if="mode === 'harcama'" v-model="payment" :items="paymentItems" label="Ödeme" density="comfortable" hide-details style="min-width: 160px; max-width: 200px" />
        <v-select v-model="groupBy" :items="groupItems" label="Grup" density="comfortable" hide-details style="min-width: 150px; max-width: 180px" />
      </div>
      <p class="text-body-2 text-medium-emphasis mb-4">
        {{ mode === 'kasa'
          ? 'Cepten ödenmiş masrafların onaylı kalemleri, ödeme tarihine göre.'
          : 'Onaylı kalemler fiş tarihine göre. Kart ve avans da buradadır. Reddedilen tutar ayrıdır.' }}
      </p>
      <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
      <v-alert v-if="capped" type="warning" variant="tonal" class="mb-4">İlk 2000 kayıt gösteriliyor.</v-alert>
      <v-row class="mb-2">
        <v-col v-for="card in cards" :key="card.label" cols="6" sm="4" md="auto">
          <v-card variant="outlined" class="pa-3" rounded="lg">
            <div class="text-caption text-medium-emphasis">{{ card.label }}</div>
            <div class="text-subtitle-1 font-weight-medium" :class="card.color ? `text-${card.color}` : ''">{{ card.value }}</div>
          </v-card>
        </v-col>
      </v-row>
      <v-card variant="outlined" rounded="lg" :loading="loading">
        <v-table density="comfortable">
          <thead>
            <tr>
              <th>No</th>
              <th>Durum</th>
              <th>Kişi</th>
              <th>Tarih</th>
              <th>Satıcı</th>
              <th>Tür</th>
              <th>Gider hesabı</th>
              <th>Merkez</th>
              <th>Ödeme</th>
              <th class="text-right">Onaylanan</th>
              <th class="text-right">Matrah</th>
              <th class="text-right">KDV</th>
              <th>Ödeme durumu</th>
            </tr>
          </thead>
          <tbody>
            <template v-if="groupBy">
              <template v-for="group in groups" :key="group.key">
                <tr class="report-group" @click="toggleGroup(group.key)">
                  <td colspan="9">
                    <v-icon size="16" class="mr-1">{{ openGroups.includes(group.key) ? 'mdi-chevron-down' : 'mdi-chevron-right' }}</v-icon>
                    {{ group.label }}
                    <span class="text-medium-emphasis ml-2">{{ group.count }} kalem</span>
                  </td>
                  <td class="text-right">{{ money(group.approved) }}</td>
                  <td class="text-right">{{ money(group.net) }}</td>
                  <td class="text-right">{{ money(group.vat) }}</td>
                  <td></td>
                </tr>
                <tr v-for="line in (openGroups.includes(group.key) ? group.lines : [])" :key="line.id">
                  <td><NuxtLink class="report-link" :to="expenseTo(line.expenseId)">{{ line.no }}</NuxtLink></td>
                  <td>
                    <v-chip size="small" variant="tonal" :color="decisionChip(line.decision).color">{{ decisionChip(line.decision).label }}</v-chip>
                  </td>
                  <td>{{ line.person }}</td>
                  <td>{{ showDate(line.date) }}</td>
                  <td>{{ line.vendor }}</td>
                  <td>{{ line.typeName }}</td>
                  <td>{{ line.account || '—' }}</td>
                  <td>{{ line.center }}</td>
                  <td>
                    <v-chip size="small" variant="tonal" :color="paymentChip(line.payment).color">{{ paymentChip(line.payment).label }}</v-chip>
                  </td>
                  <td class="text-right">{{ money(line.approved) }}</td>
                  <td class="text-right">{{ money(line.net) }}</td>
                  <td class="text-right">{{ money(line.vat) }}</td>
                  <td>
                    <v-chip size="small" :variant="statusChip(line.paymentStatus).variant" :color="statusChip(line.paymentStatus).color">{{ statusChip(line.paymentStatus).label }}</v-chip>
                  </td>
                </tr>
              </template>
              <tr v-if="!groups.length">
                <td colspan="13" class="text-medium-emphasis">Bu aralıkta kalem yok.</td>
              </tr>
            </template>
            <template v-else>
              <tr v-for="line in flatRows" :key="line.id">
                <td><NuxtLink class="report-link" :to="expenseTo(line.expenseId)">{{ line.no }}</NuxtLink></td>
                <td>
                  <v-chip size="small" variant="tonal" :color="decisionChip(line.decision).color">{{ decisionChip(line.decision).label }}</v-chip>
                </td>
                <td>{{ line.person }}</td>
                <td>{{ showDate(line.date) }}</td>
                <td>{{ line.vendor }}</td>
                <td>{{ line.typeName }}</td>
                <td>{{ line.account || '—' }}</td>
                <td>{{ line.center }}</td>
                <td>
                  <v-chip size="small" variant="tonal" :color="paymentChip(line.payment).color">{{ paymentChip(line.payment).label }}</v-chip>
                </td>
                <td class="text-right">{{ money(line.approved) }}</td>
                <td class="text-right">{{ money(line.net) }}</td>
                <td class="text-right">{{ money(line.vat) }}</td>
                <td>
                  <v-chip size="small" :variant="statusChip(line.paymentStatus).variant" :color="statusChip(line.paymentStatus).color">{{ statusChip(line.paymentStatus).label }}</v-chip>
                </td>
              </tr>
              <tr v-if="!flatRows.length">
                <td colspan="13" class="text-medium-emphasis">Bu aralıkta kalem yok.</td>
              </tr>
            </template>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>

<style scoped>
.report-link {
  color: rgb(var(--v-theme-primary));
  text-decoration: none;
}
.report-link:hover {
  text-decoration: underline;
}
.report-group {
  cursor: pointer;
  background: rgb(var(--v-theme-grey100));
}
.report-group td {
  font-weight: 600;
}
</style>
