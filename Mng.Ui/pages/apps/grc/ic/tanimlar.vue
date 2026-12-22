<script setup lang="ts">
definePageMeta({ layout: 'default' });

const route = useRoute();
const map: Record<string, string> = {
  risk: 'ic-risk',
  konu: 'ic-konu',
  bulgu: 'ic-bulgu',
  aksiyon: 'ic-aksiyon',
  bildirim: 'ic-bildirim',
};
const sekme = map[String(route.query.sekme || '')] || 'ic-risk';
await navigateTo({ path: '/apps/grc/tanimlar', query: { sekme } }, { replace: true });
</script>

<template>
  <div />
</template>
