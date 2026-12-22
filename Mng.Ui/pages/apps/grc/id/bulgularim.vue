<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  gidStatusMaps,
} from '@/composables/useGrcId';
import {
  grcActionClosed,
  grcCurrentPersonId,
  grcDay,
  grcDelayDays,
  grcId,
  grcList,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const actions = ref<GrcRow[]>([]);
const closedId = ref('');

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/id' },
  { text: 'Denetim bulgularım', disabled: true, href: '#' },
];

const mine = computed(() => {
  const me = grcCurrentPersonId();
  return actions.value.filter((row) => grcId(row.sorumluId) === me);
});

function findingHref(row: GrcRow): string {
  const id = grcId(row.bulguId);
  return id ? `/apps/grc/id/${id}` : '/apps/grc/id';
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const maps = await gidStatusMaps();
    closedId.value = grcId(maps.action.kapali);
    actions.value = await grcList('grc_id_aksiyonlar', 'skip=0&limit=500&expand=true&sort=aksiyonTarihi');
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
    <BaseBreadcrumb title="Denetim bulgularım" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Bu sayfa size atanmış iç denetim aksiyonlarını gösterir.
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
            <th>Tarih</th>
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
            <td>{{ grcDay(row.aksiyonTarihi) || '—' }}</td>
            <td><GrcToneChip :label="grcText(row.durumId)" /></td>
            <td>
              <GrcToneChip v-if="grcDelayDays(row.aksiyonTarihi, grcActionClosed(row, closedId) || Boolean(row.gecikmeGerekce))" :label="`${grcDelayDays(row.aksiyonTarihi, grcActionClosed(row, closedId) || Boolean(row.gecikmeGerekce))} gün`" />
              <span v-else>—</span>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>
