<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import GrcIcAiPanel from '@/components/apps/grc/GrcIcAiPanel.vue';
import { grcIcAiCanSee } from '@/composables/useGrcIcAi';

const props = defineProps<{
  surecId: string;
}>();

const emit = defineEmits<{ accepted: [] }>();

const canAskAi = computed(() => grcIcAiCanSee());
const jobs = computed(() => {
  const rows = [{ value: 'eksiklikRaporu', title: 'Eksiklik raporu' }];
  if (canAskAi.value) rows.unshift({ value: 'kontrolNoktasi', title: 'Kontrol noktası' });
  return rows;
});
const job = ref(canAskAi.value ? 'kontrolNoktasi' : 'eksiklikRaporu');
const selectedJobs = computed(() => jobs.value.filter((item) => item.value === job.value));

watch(canAskAi, (value) => {
  if (!value && job.value === 'kontrolNoktasi') job.value = 'eksiklikRaporu';
});
</script>

<template>
  <v-card variant="outlined" class="rounded-lg">
    <v-card-title>Süreç önerisi</v-card-title>
    <v-card-text>
      <v-alert type="info" variant="tonal" class="mb-4">
        Kontrol noktası önerisi seçilen maddelerden taslak kontrol açabilir. Eksiklik raporu açık bulgulardan özet üretir; kabul edilince süreç klasörüne yazılır ve indirilebilir. Model kayıt açmaz. Öneri denetim kanıtı değildir.
      </v-alert>
      <div class="d-flex flex-wrap ga-3 align-center mb-4">
        <v-select v-model="job" :items="jobs" item-title="title" item-value="value" label="İş" variant="outlined" density="compact" hide-details style="max-width: 280px" />
      </div>

      <div v-if="!canAskAi" class="text-medium-emphasis">
        Öneri panelini GRC İç Kontrol AI grubu görür.
      </div>
      <GrcIcAiPanel
        v-else
        :key="`${surecId}-${job}`"
        kaynak-turu="surec"
        :kaynak-id="surecId"
        :jobs="selectedJobs"
        hide-job-select
        @accepted="emit('accepted')"
      />
    </v-card-text>
  </v-card>
</template>
