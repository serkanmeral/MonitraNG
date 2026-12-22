<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import { grcDurumLabel, grcId, grcList, grcPersonName, type GrcRow } from '@/composables/useGrcIc';
import {
  flowKindLabel,
  parseFlowGraph,
  withoutLooseProcessNodes,
  type GrcFlowGraph,
} from '@/utils/grcSurecFlow';

const props = defineProps<{
  surecId: string;
}>();

const emit = defineEmits<{
  open: [id: string];
}>();

const loading = ref(true);
const errorText = ref('');
const versions = ref<GrcRow[]>([]);
const selectedId = ref('');

const selected = computed(() => versions.value.find((row) => grcId(row) === selectedId.value) || versions.value[0] || null);

function historyRows(row: GrcRow | null) {
  return Array.isArray(row?.__history) ? (row?.__history as GrcRow[]) : [];
}

function lastHistory(row: GrcRow | null) {
  const rows = historyRows(row);
  return rows[rows.length - 1] || null;
}

function formatTime(value: unknown) {
  const raw = String(value || '').trim();
  if (!raw) return '—';
  const date = new Date(raw);
  if (Number.isNaN(date.getTime())) return raw;
  return date.toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
}

function graphOf(row: GrcRow | null): GrcFlowGraph {
  try {
    return withoutLooseProcessNodes(parseFlowGraph(row?.cizimJson));
  } catch {
    return { nodes: [], edges: [] };
  }
}

function previewBox(graph: GrcFlowGraph) {
  const nodes = graph.nodes;
  const minX = Math.min(0, ...nodes.map((node) => node.x));
  const minY = Math.min(0, ...nodes.map((node) => node.y));
  const maxX = Math.max(220, ...nodes.map((node) => node.x + 180));
  const maxY = Math.max(120, ...nodes.map((node) => node.y + 80));
  return { minX, minY, width: maxX - minX + 24, height: maxY - minY + 24 };
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const rows = await grcList('grc_surec_cizimleri', 'skip=0&limit=200&expand=true&sort=-surum&showHistory=true');
    versions.value = rows
      .filter((row) => grcId(row.surecId) === props.surecId || String(row.surecId) === props.surecId)
      .sort((left, right) => Number(right.surum || 0) - Number(left.surum || 0));
    selectedId.value = grcId(versions.value[0]);
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Sürüm geçmişi yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

watch(() => props.surecId, () => { void load(); });
onMounted(load);
</script>

<template>
  <v-card variant="outlined" class="rounded-lg mb-4">
    <v-card-title>Sürüm geçmişi</v-card-title>
    <v-card-text>
      <v-alert v-if="errorText" type="error" variant="tonal" class="mb-3">{{ errorText }}</v-alert>
      <div v-else-if="loading" class="text-body-2">Sürümler yükleniyor.</div>
      <div v-else-if="versions.length === 0" class="text-body-2 text-medium-emphasis">Henüz kayıtlı çizim sürümü yok.</div>
      <div v-else class="d-flex flex-column flex-lg-row ga-4">
        <div class="d-flex flex-column ga-2" style="min-width: 280px; max-width: 360px">
          <v-card
            v-for="row in versions"
            :key="grcId(row)"
            variant="outlined"
            class="pa-3 cursor-pointer"
            :class="{ 'border-primary': grcId(row) === grcId(selected) }"
            @click="selectedId = grcId(row)"
          >
            <div class="d-flex align-center ga-2 mb-1">
              <div class="text-subtitle-2">Sürüm {{ row.surum }}</div>
              <GrcToneChip :label="grcDurumLabel(row.durum)" />
            </div>
            <div class="text-body-2">{{ grcPersonName(row.guncelleyenId) }}</div>
            <div class="text-caption text-medium-emphasis">{{ formatTime(lastHistory(row)?.timestamp) }}</div>
          </v-card>
        </div>
        <div v-if="selected" class="flex-grow-1">
          <div class="d-flex flex-wrap align-center ga-2 mb-3">
            <div class="text-h6">Sürüm {{ selected.surum }}</div>
            <GrcToneChip :label="grcDurumLabel(selected.durum)" />
            <v-spacer />
            <v-btn size="small" color="primary" variant="tonal" @click="emit('open', grcId(selected))">Akışta aç</v-btn>
          </div>
          <div class="text-body-2 mb-1">Güncelleyen: {{ grcPersonName(selected.guncelleyenId) }}</div>
          <div class="text-body-2 mb-1">Son işlem: {{ formatTime(lastHistory(selected)?.timestamp) }}</div>
          <div v-if="selected.not" class="text-body-2 mb-3">Not: {{ selected.not }}</div>
          <div class="text-caption text-medium-emphasis mb-2">Önizleme</div>
          <div class="grc-flow-preview rounded-lg mb-3">
            <svg
              v-if="graphOf(selected).nodes.length"
              :viewBox="`${previewBox(graphOf(selected)).minX - 12} ${previewBox(graphOf(selected)).minY - 12} ${previewBox(graphOf(selected)).width} ${previewBox(graphOf(selected)).height}`"
              width="100%"
              height="220"
            >
              <line
                v-for="edge in graphOf(selected).edges"
                :key="edge.id"
                :x1="(graphOf(selected).nodes.find((node) => node.id === edge.source)?.x || 0) + 160"
                :y1="(graphOf(selected).nodes.find((node) => node.id === edge.source)?.y || 0) + 28"
                :x2="graphOf(selected).nodes.find((node) => node.id === edge.target)?.x || 0"
                :y2="(graphOf(selected).nodes.find((node) => node.id === edge.target)?.y || 0) + 28"
                stroke="rgba(180,190,205,.8)"
                stroke-width="2"
              />
              <g v-for="node in graphOf(selected).nodes" :key="node.id">
                <rect
                  :x="node.x"
                  :y="node.y"
                  width="160"
                  height="56"
                  rx="8"
                  :fill="node.kind === 'kontrol' ? '#1f4f4a' : '#2a303a'"
                  stroke="rgba(255,255,255,.18)"
                />
                <text :x="node.x + 10" :y="node.y + 20" fill="#c5ced9" font-size="11">{{ flowKindLabel(node.kind) }}</text>
                <text :x="node.x + 10" :y="node.y + 40" fill="#f4f7fb" font-size="12">{{ node.label.slice(0, 20) }}</text>
              </g>
            </svg>
            <div v-else class="text-body-2 text-medium-emphasis pa-4">Bu sürümde çizim yok.</div>
          </div>
          <div class="text-caption text-medium-emphasis mb-1">İşlemler</div>
          <div v-for="(item, index) in historyRows(selected)" :key="index" class="text-body-2 mb-1">
            {{ formatTime(item.timestamp) }} · {{ item.operation === 'create' ? 'Oluşturuldu' : 'Güncellendi' }} · {{ item.userEmail || '—' }}
          </div>
        </div>
      </div>
    </v-card-text>
  </v-card>
</template>

<style scoped>
.grc-flow-preview {
  min-height: 220px;
  background: #1b1f27;
  overflow: hidden;
}
.border-primary {
  border-color: rgb(var(--v-theme-primary)) !important;
}
</style>
