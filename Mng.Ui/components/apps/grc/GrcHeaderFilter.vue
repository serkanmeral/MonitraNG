<script setup lang="ts">
import { computed, ref, watch } from 'vue';

const props = defineProps<{
  modelValue: string;
  label: string;
  kind: 'text' | 'select' | 'relation' | 'person';
  items?: { value: string; title: string }[];
}>();

const emit = defineEmits<{
  'update:modelValue': [value: string];
}>();

const draft = ref(props.modelValue || '');
const open = ref(false);

watch(
  () => props.modelValue,
  (value) => {
    draft.value = value || '';
  },
);

const active = computed(() => Boolean(props.modelValue));

function apply(value: string) {
  emit('update:modelValue', value);
  if (props.kind !== 'text') open.value = false;
}

function clear() {
  draft.value = '';
  emit('update:modelValue', '');
}
</script>

<template>
  <v-menu v-model="open" :close-on-content-click="false" location="bottom start">
    <template #activator="{ props: menuProps }">
      <v-btn
        v-bind="menuProps"
        icon
        size="x-small"
        variant="text"
        :color="active ? 'primary' : undefined"
        :title="`${label} süz`"
        @click.stop
      >
        <v-icon size="16">mdi-filter-variant</v-icon>
      </v-btn>
    </template>
    <v-card min-width="240" class="pa-3" @click.stop>
      <v-autocomplete
        v-if="kind === 'relation' || kind === 'person'"
        :model-value="modelValue || null"
        :items="items || []"
        item-title="title"
        item-value="value"
        :label="label"
        density="compact"
        variant="outlined"
        hide-details
        clearable
        auto-select-first
        @update:model-value="apply(String($event || ''))"
      />
      <v-select
        v-else-if="kind === 'select'"
        :model-value="modelValue || null"
        :items="items || []"
        item-title="title"
        item-value="value"
        :label="label"
        density="compact"
        variant="outlined"
        hide-details
        clearable
        @update:model-value="apply(String($event || ''))"
      />
      <div v-else class="d-flex flex-column ga-2">
        <v-text-field
          v-model="draft"
          :label="label"
          density="compact"
          variant="outlined"
          hide-details
          clearable
          placeholder="İçerir..."
          @keydown.enter="apply(draft.trim())"
          @click:clear="clear"
        />
        <div class="d-flex justify-end ga-2">
          <v-btn size="small" variant="text" @click="clear">Temizle</v-btn>
          <v-btn size="small" color="primary" variant="flat" @click="apply(draft.trim())">Uygula</v-btn>
        </div>
      </div>
    </v-card>
  </v-menu>
</template>
