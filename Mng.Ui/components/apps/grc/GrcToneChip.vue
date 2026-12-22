<script setup lang="ts">
import { computed } from 'vue';
import { grcTone } from '@/composables/useGrcIc';

const props = defineProps<{
  label?: unknown;
  empty?: string;
}>();

const text = computed(() => {
  const value = String(props.label ?? '').trim();
  return value || props.empty || '—';
});
</script>

<template>
  <v-chip v-if="text !== '—'" size="small" :color="grcTone(text)" variant="tonal">{{ text }}</v-chip>
  <span v-else class="text-medium-emphasis">—</span>
</template>
