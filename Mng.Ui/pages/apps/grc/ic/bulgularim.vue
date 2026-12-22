<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcActionClosed,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcId,
  grcList,
  grcStatusMaps,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const actions = ref<GrcRow[]>([]);
const closedId = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Bulgularım', disabled: true, href: '#' },
];

const mine = computed(() => {
  const me = grcCurrentPersonId();
  return actions.value.filter((row) => grcId(row.sorumluId) === me);
});

function findingHref(row: GrcRow): string {
  const id = grcId(row.bulguId);
  return id ? `/apps/grc/ic/${id}` : '/apps/grc/ic';
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await grcStatusMaps();
    closedId.value = grcId(maps.action.kapali);
    actions.value = await grcList('grc_ic_aksiyonlar', 'skip=0&limit=500&expand=true&sort=hedefTarih');
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aksiyonlar yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Bulgularım" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Bu sayfa size atanmış aksiyonları gösterir. Kapanış için karttan kanıt yükleyip talep edin.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Aksiyonlar yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Bulgu</th>
            <th>Açıklama</th>
            <th>Hedef</th>
            <th>Durum</th>
            <th>Gecikme</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="mine.length === 0">
            <td colspan="6" class="text-medium-emphasis">Size atanmış aksiyon yok.</td>
          </tr>
          <tr v-for="row in mine" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(findingHref(row))">
            <td>{{ row.kod }}</td>
            <td>{{ grcText(row.bulguId) || '—' }}</td>
            <td>{{ row.aciklama }}</td>
            <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
            <td><GrcToneChip :label="grcText(row.durumId)" /></td>
            <td>
              <GrcToneChip v-if="grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))" :label="`${grcDelayDays(row.hedefTarih, grcActionClosed(row, closedId))} gün`" />
              <span v-else>—</span>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>
