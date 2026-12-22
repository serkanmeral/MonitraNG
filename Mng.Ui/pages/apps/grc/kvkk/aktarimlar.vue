<script setup lang="ts">
import { computed, provide } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import AutomatedFormView from '@/pages/apps/automated-forms/view/[formCode].vue';

definePageMeta({ layout: 'default' });

const embeddedFormCode = computed(() => 'grc-kvkk-aktarimlar-form');
provide('afEmbeddedFormCode', embeddedFormCode);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/kvkk' },
  { text: 'Aktarımlar', disabled: true, href: '#' },
];
</script>

<template>
  <div class="grc-af">
    <BaseBreadcrumb title="Aktarımlar" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Yurt içi ve yurt dışı aktarımlar envantere bağlıdır. Dayanak sözlükten seçilir.
    </v-alert>
    <AutomatedFormView />
  </div>
</template>
