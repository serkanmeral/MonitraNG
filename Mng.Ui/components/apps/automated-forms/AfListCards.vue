<script setup lang="ts">
export interface AfListCardLine {
  key: string;
  label: string;
  value: string;
}

export interface AfListCardChild {
  id: string;
  label: string;
  chip: string;
  color: string;
  amount: string;
}

export interface AfListCardModel {
  id: string;
  title: string;
  initials: string;
  imageUrl: string | null;
  lines: AfListCardLine[];
  corner: string | null;
  childrenTitle: string;
  children: AfListCardChild[];
  childrenEmpty: string;
  childViewPath: string;
  raw: Record<string, unknown>;
}

defineProps<{
  items: AfListCardModel[];
  canUpdate: boolean;
  canDelete: boolean;
  editLabel: string;
  deleteLabel: string;
}>();

const emit = defineEmits<{
  edit: [item: Record<string, unknown>];
  delete: [item: Record<string, unknown>];
  'open-child': [payload: { path: string; id: string }];
}>();

const CHIP_COLORS = new Set(['primary', 'secondary', 'info', 'success', 'warning', 'error']);

function chipColor(value: string): string {
  return CHIP_COLORS.has(value) ? value : 'primary';
}
</script>

<template>
  <v-row class="af-list-cards">
    <v-col
      v-for="card in items"
      :key="card.id"
      cols="12"
      sm="6"
      lg="4"
    >
      <v-card
        border
        rounded="lg"
        class="af-list-card h-100 d-flex flex-column"
        :class="{ 'af-list-card--clickable': canUpdate }"
        @click="canUpdate && emit('edit', card.raw)"
      >
        <v-card-item>
          <template #prepend>
            <v-avatar v-if="card.imageUrl" size="48" color="white">
              <v-img :src="card.imageUrl" class="af-list-card-logo" />
            </v-avatar>
            <v-avatar v-else color="primary" variant="tonal" size="48">
              <span class="text-subtitle-2 font-weight-medium">{{ card.initials }}</span>
            </v-avatar>
          </template>
          <v-card-title class="af-list-card-title text-wrap">{{ card.title }}</v-card-title>
          <template v-if="card.corner" #append>
            <v-chip size="small" variant="tonal" color="primary">{{ card.corner }}</v-chip>
          </template>
        </v-card-item>
        <v-card-text v-if="card.lines.length" class="pt-0 flex-grow-1">
          <div
            v-for="line in card.lines"
            :key="line.key"
            class="d-flex justify-space-between align-start ga-3 mb-1"
          >
            <span class="text-caption text-medium-emphasis">{{ line.label }}</span>
            <span class="text-body-2 text-end">{{ line.value }}</span>
          </div>
        </v-card-text>
        <v-card-text v-if="card.childrenTitle" class="pt-0">
          <div class="text-caption text-medium-emphasis mb-2">{{ card.childrenTitle }}</div>
          <div v-if="!card.children.length" class="text-body-2 text-medium-emphasis">{{ card.childrenEmpty }}</div>
          <div
            v-for="child in card.children"
            :key="child.id || child.label"
            class="d-flex align-center justify-space-between ga-2 mb-2"
          >
            <button
              v-if="card.childViewPath && child.id"
              type="button"
              class="text-body-2 text-primary text-start"
              style="background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline;"
              @click.stop="emit('open-child', { path: card.childViewPath, id: child.id })"
            >
              {{ child.label }}
            </button>
            <span v-else class="text-body-2">{{ child.label }}</span>
            <div class="d-flex align-center ga-2 flex-shrink-0">
              <span v-if="child.amount" class="text-caption text-medium-emphasis">{{ child.amount }}</span>
              <v-chip v-if="child.chip" size="x-small" variant="tonal" :color="chipColor(child.color)">
                {{ child.chip }}
              </v-chip>
            </div>
          </div>
        </v-card-text>
        <v-card-actions v-if="canUpdate || canDelete" class="pt-0">
          <v-spacer />
          <v-btn
            v-if="canUpdate"
            icon
            size="small"
            variant="text"
            :title="editLabel"
            @click.stop="emit('edit', card.raw)"
          >
            <v-icon icon="mdi-pencil" size="18" />
          </v-btn>
          <v-btn
            v-if="canDelete"
            icon
            size="small"
            variant="text"
            color="error"
            :title="deleteLabel"
            @click.stop="emit('delete', card.raw)"
          >
            <v-icon icon="mdi-trash-can-outline" size="18" />
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-col>
  </v-row>
</template>

<style scoped>
.af-list-card--clickable {
  cursor: pointer;
}

.af-list-card-title {
  white-space: normal;
  line-height: 1.3;
}

.af-list-card-logo :deep(.v-img__img) {
  object-fit: contain;
  padding: 4px;
}
</style>
