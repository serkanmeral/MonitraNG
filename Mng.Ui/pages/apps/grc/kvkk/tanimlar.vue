<script setup lang="ts">
definePageMeta({ layout: 'default' });

const route = useRoute();
const map: Record<string, string> = {
  kisi: 'kvkk-kisi',
  kategori: 'kvkk-kategori',
  amac: 'kvkk-amac',
  sebep: 'kvkk-sebep',
  alici: 'kvkk-alici',
  tedbir: 'kvkk-tedbir',
  dayanak: 'kvkk-dayanak',
  taraf: 'kvkk-taraf',
};
const sekme = map[String(route.query.sekme || '')] || 'kvkk-kisi';
await navigateTo({ path: '/apps/grc/tanimlar', query: { sekme } }, { replace: true });
</script>

<template>
  <div />
</template>
