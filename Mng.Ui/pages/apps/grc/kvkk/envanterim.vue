<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { kvkkDurumLabel } from '@/composables/useGrcKvkk';
import {
  grcCurrentPersonId,
  grcId,
  grcList,
  grcText,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const faaliyetler = ref<GrcRow[]>([]);
const envanter = ref<GrcRow[]>([]);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/kvkk' },
  { text: 'Envanterim', disabled: true, href: '#' },
];

const mine = computed(() => {
  const me = grcCurrentPersonId();
  return faaliyetler.value.filter((row) => grcId(row.sahipId) === me);
});

function envOf(faaliyetId: string): GrcRow | undefined {
  return envanter.value.find((row) => grcId(row.faaliyetId) === faaliyetId);
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [faaliyetRows, envRows] = await Promise.all([
      grcList('grc_kvkk_faaliyetler', 'skip=0&limit=500&expand=true&sort=-kod'),
      grcList('grc_kvkk_envanter', 'skip=0&limit=500&expand=true'),
    ]);
    faaliyetler.value = faaliyetRows;
    envanter.value = envRows;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kayıtlar yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Envanterim" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Bu sayfa sizin süreç sahibi olduğunuz faaliyetleri ve bağlı envanteri gösterir.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Kayıtlar yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Ad</th>
            <th>Birim</th>
            <th>Envanter</th>
            <th>Yurt dışı</th>
            <th>Durum</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="mine.length === 0">
            <td colspan="6" class="text-medium-emphasis">Size ait faaliyet yok.</td>
          </tr>
          <tr v-for="row in mine" :key="grcId(row)" class="cursor-pointer" @click="navigateTo(`/apps/grc/kvkk/${grcId(row)}`)">
            <td>{{ row.kod }}</td>
            <td>{{ row.ad }}</td>
            <td>{{ row.birim || '—' }}</td>
            <td>{{ envOf(grcId(row))?.kod || '—' }}</td>
            <td>{{ envOf(grcId(row))?.yurtDisiAktarim ? 'Evet' : 'Hayır' }}</td>
            <td><GrcToneChip :label="kvkkDurumLabel(row.durum)" /></td>
          </tr>
        </tbody>
      </v-table>
    </v-card>
  </div>
</template>
