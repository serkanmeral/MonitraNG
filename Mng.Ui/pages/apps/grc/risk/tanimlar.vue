<script setup lang="ts">
definePageMeta({ layout: 'default' });

const route = useRoute();
const map: Record<string, string> = {
  tip: 'risk-tip',
  faaliyet: 'risk-faaliyet',
  sinif: 'risk-sinif',
  olasilik: 'risk-olasilik',
  cevap: 'risk-cevap',
  kabul: 'risk-kabul',
  matris: 'risk-matris',
  aksiyon: 'risk-aksiyon',
  bildirim: 'risk-bildirim',
};
const sekme = map[String(route.query.sekme || '')] || 'risk-tip';
await navigateTo({ path: '/apps/grc/tanimlar', query: { sekme } }, { replace: true });
</script>

<template>
  <div />
</template>
