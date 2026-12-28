<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  gidActionLate,
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcActionDelayDays,
  grcDay,
  grcId,
  grcList,
  grcPersonName,
  grcText,
  grcToday,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const actions = ref<GrcRow[]>([]);
const closedId = ref('');
const monthCursor = ref(new Date());
const selectedDay = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim takvimi', disabled: true, href: '#' },
];

const weekdays = ['Pt', 'Sa', 'Ça', 'Pe', 'Cu', 'Ct', 'Pz'];
const monthTitle = computed(() => monthCursor.value.toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' }));

const monthCells = computed(() => {
  const year = monthCursor.value.getFullYear();
  const month = monthCursor.value.getMonth();
  const first = new Date(year, month, 1);
  const startOffset = (first.getDay() + 6) % 7;
  const start = new Date(year, month, 1 - startOffset);
  return Array.from({ length: 42 }, (_, index) => {
    const day = new Date(start);
    day.setDate(start.getDate() + index);
    return day;
  });
});

function iso(day: Date): string {
  const month = String(day.getMonth() + 1).padStart(2, '0');
  const date = String(day.getDate()).padStart(2, '0');
  return `${day.getFullYear()}-${month}-${date}`;
}

function onDay(day: Date): GrcRow[] {
  const key = iso(day);
  return actions.value.filter((row) => grcDay(row.aksiyonTarihi) === key);
}

const dayRows = computed(() => {
  if (!selectedDay.value) return [];
  return actions.value.filter((row) => grcDay(row.aksiyonTarihi) === selectedDay.value);
});

function findingHref(row: GrcRow): string {
  const id = grcId(row.bulguId);
  return id ? `/apps/grc/id/${id}` : '/apps/grc/id';
}

function delayDays(row: GrcRow): number {
  return grcActionDelayDays(row, row.aksiyonTarihi, grcActionClosed(row, closedId.value));
}

function shiftMonth(delta: number) {
  const next = new Date(monthCursor.value);
  next.setMonth(next.getMonth() + delta);
  monthCursor.value = next;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    closedId.value = grcId(maps.action.kapali);
    actions.value = await grcList('grc_id_aksiyonlar', 'skip=0&limit=500&expand=true');
    if (!selectedDay.value) selectedDay.value = grcToday();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Takvim yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="İç denetim takvimi" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Takvim aksiyon tarihlerini gösterir. Güne tıklayınca o günün işleri açılır.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Takvim yükleniyor.</div>
    <template v-else>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title class="d-flex align-center">
          <v-btn icon size="small" variant="text" @click="shiftMonth(-1)"><v-icon icon="mdi-chevron-left" /></v-btn>
          <span class="text-subtitle-1 text-capitalize">{{ monthTitle }}</span>
          <v-btn icon size="small" variant="text" @click="shiftMonth(1)"><v-icon icon="mdi-chevron-right" /></v-btn>
        </v-card-title>
        <v-card-text>
          <div class="grc-month">
            <div v-for="name in weekdays" :key="name" class="text-caption text-medium-emphasis text-center">{{ name }}</div>
            <button
              v-for="day in monthCells"
              :key="iso(day)"
              type="button"
              class="grc-day"
              :class="{ 'grc-day--muted': day.getMonth() !== monthCursor.getMonth(), 'grc-day--on': selectedDay === iso(day) }"
              @click="selectedDay = iso(day)"
            >
              <span class="text-caption">{{ day.getDate() }}</span>
              <span v-if="onDay(day).length" class="text-primary">{{ onDay(day).length }} aksiyon</span>
              <span v-if="onDay(day).some((row) => gidActionLate(row, closedId))" class="text-warning">Gecikmeli</span>
            </button>
          </div>
        </v-card-text>
      </v-card>
      <v-card v-if="selectedDay" variant="outlined" class="rounded-lg">
        <v-card-title>{{ selectedDay }}</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Bulgu</th>
              <th>Açıklama</th>
              <th>Sorumlu</th>
              <th>Durum</th>
              <th>Gecikme</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="dayRows.length === 0">
              <td colspan="6" class="text-medium-emphasis">Bu günde hedef yok.</td>
            </tr>
            <tr v-for="row in dayRows" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(findingHref(row))">
              <td>{{ row.kod }}</td>
              <td>
                <a class="text-primary" href="#" @click.prevent.stop="navigateTo(findingHref(row))">{{ grcText(row.bulguId) || 'Kart' }}</a>
              </td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>
                <GrcToneChip :label="grcText(row.durumId)" />
              </td>
              <td>
                <GrcToneChip v-if="delayDays(row)" :label="`${delayDays(row)} gün`" />
                <span v-else-if="row.gecikmeGerekce">{{ row.gecikmeGerekce }}</span>
                <span v-else>—</span>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>
  </div>
</template>

<style scoped>
.grc-month {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 4px;
}
.grc-day {
  min-height: 72px;
  padding: 4px;
  display: flex;
  flex-direction: column;
  gap: 2px;
  text-align: left;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 8px;
  background: transparent;
  color: inherit;
  cursor: pointer;
}
.grc-day--muted { opacity: 0.45; }
.grc-day--on { outline: 2px solid rgb(var(--v-theme-primary)); }
</style>
