<script setup lang="ts">
definePageMeta({ layout: 'default' });

const route = useRoute();
const map: Record<string, string> = {
  denetim: 'id-denetim',
  risk: 'id-risk',
  aciklama: 'id-aciklama',
  oneri: 'id-oneri',
  grup: 'id-grup',
  bulgu: 'id-bulgu',
  aksiyon: 'id-aksiyon',
  bildirim: 'id-bildirim',
};
const sekme = map[String(route.query.sekme || '')] || 'id-denetim';
await navigateTo({ path: '/apps/grc/tanimlar', query: { sekme } }, { replace: true });
</script>

<template>
  <div />
</template>
