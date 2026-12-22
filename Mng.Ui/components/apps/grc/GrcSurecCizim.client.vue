<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue';
import {
  Handle,
  MarkerType,
  Position,
  VueFlow,
  useVueFlow,
  type Connection,
  type Edge,
  type Node,
} from '@vue-flow/core';
import { Background } from '@vue-flow/background';
import { Controls } from '@vue-flow/controls';
import { MiniMap } from '@vue-flow/minimap';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import OcLookupDatasetPickerField from '@/components/apps/operation-core/OcLookupDatasetPickerField.client.vue';
import { useOcDatasetPicker } from '@/composables/useOcDatasetPicker';
import {
  grcCreate,
  grcCurrentPersonId,
  grcDurumLabel,
  grcId,
  grcList,
  grcPersonName,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';
import type { OcLookupColumn, OcLookupConfig } from '@/utils/ocLookupFieldOptions';
import {
  emptyFlowGraph,
  flowKindLabel,
  parseFlowGraph,
  starterFlowGraph,
  withoutLooseProcessNodes,
  type GrcFlowGraph,
  type GrcFlowKind,
  type GrcFlowNode,
} from '@/utils/grcSurecFlow';

type ControlOption = { id: string; label: string; birinci: boolean };
type RelatedOption = { id: string; label: string };
type FindingOption = { id: string; label: string; kaynak: 'ic' | 'id'; href: string };

const props = defineProps<{
  surecId: string;
  processName: string;
  controls: ControlOption[];
  related: RelatedOption[];
  findings: FindingOption[];
  canWrite: boolean;
  active?: boolean;
  openVersionId?: string;
}>();

const { fitView } = useVueFlow();

const loading = ref(true);
const saving = ref(false);
const errorText = ref('');
const versions = ref<GrcRow[]>([]);
const currentId = ref('');
const graph = ref<GrcFlowGraph>(emptyFlowGraph());
const selectedId = ref('');
const selectedEdgeId = ref('');
const dirty = ref(false);
const importOpen = ref(false);
const importText = ref('');
const resetOpen = ref(false);
const nodes = ref<Node[]>([]);
const edges = ref<Edge[]>([]);
const canReadIcFindings = ref(true);
const canReadIdFindings = ref(true);

const processFilter = computed(() => (props.surecId ? `surecId:eq:${props.surecId}` : 'surecId:eq:__none__'));

const controlColumns: OcLookupColumn[] = [
  { field: 'kod', title: 'Kod', sortable: true },
  { field: 'ad', title: 'Ad', sortable: true },
  { field: 'seviye', title: 'Seviye', format: 'enum', enumMap: { birinci: 'Birinci seviye', ikinci: 'İkinci seviye' } },
  { field: 'durum', title: 'Durum', format: 'enum', enumMap: { taslak: 'Taslak', yayinda: 'Yayında', arsiv: 'Arşiv' } },
];

const findingColumns: OcLookupColumn[] = [
  { field: 'kod', title: 'Kod', sortable: true },
  { field: 'ozet', title: 'Özet', sortable: true },
  { field: 'durumId', title: 'Durum', format: 'relationLabel', filterable: false },
];

function lookupConfig(labelField: string, columns: OcLookupColumn[], displayFields: string[]): OcLookupConfig {
  return {
    source: 'dataset',
    presentation: 'picker',
    valueField: '__dataId',
    labelField,
    staticItems: [],
    searchFields: displayFields,
    pageSize: 20,
    filter: null,
    dependsOn: null,
    columns,
    defaultSort: { field: 'kod', dir: 'asc' },
    selection: { mode: 'single', displayFields, displaySeparator: ' ' },
  };
}

const controlLookup = lookupConfig('ad', controlColumns, ['kod', 'ad']);
const findingLookup = lookupConfig('ozet', findingColumns, ['kod', 'ozet']);

const controlPicker = useOcDatasetPicker(() => ({
  dataset: 'grc_kontroller',
  valueField: '__dataId',
  labelField: 'ad',
  pageSize: 20,
  baseFilter: processFilter.value,
  searchFields: ['kod', 'ad'],
  defaultSort: { field: 'kod', dir: 'asc' },
  columns: controlColumns,
  displayFields: ['kod', 'ad'],
  displaySeparator: ' ',
}));

const icFindingPicker = useOcDatasetPicker(() => ({
  dataset: 'grc_ic_bulgular',
  valueField: '__dataId',
  labelField: 'ozet',
  pageSize: 20,
  baseFilter: processFilter.value,
  searchFields: ['kod', 'ozet'],
  defaultSort: { field: 'kod', dir: 'asc' },
  columns: findingColumns,
  displayFields: ['kod', 'ozet'],
  displaySeparator: ' ',
}));

const idFindingPicker = useOcDatasetPicker(() => ({
  dataset: 'grc_id_bulgular',
  valueField: '__dataId',
  labelField: 'ozet',
  pageSize: 20,
  baseFilter: processFilter.value,
  searchFields: ['kod', 'ozet'],
  defaultSort: { field: 'kod', dir: 'asc' },
  columns: findingColumns,
  displayFields: ['kod', 'ozet'],
  displaySeparator: ' ',
}));

const kindItems = [
  { value: 'baslangic', title: 'Başlangıç' },
  { value: 'adim', title: 'Adım' },
  { value: 'kontrol', title: 'Kontrol' },
  { value: 'surec', title: 'Süreç' },
  { value: 'bitis', title: 'Bitiş' },
];

const current = computed(() => versions.value.find((row) => grcId(row) === currentId.value) || null);
const currentDurum = computed(() => String(current.value?.durum || 'taslak'));
const canEdit = computed(() => props.canWrite && currentDurum.value !== 'arsiv');
const selected = computed(() => graph.value.nodes.find((node) => node.id === selectedId.value) || null);
const selectedEdge = computed(() => graph.value.edges.find((edge) => edge.id === selectedEdgeId.value) || null);

function nodeLabel(id: string) {
  return graph.value.nodes.find((node) => node.id === id)?.label || id;
}

function clearSelection() {
  selectedId.value = '';
  selectedEdgeId.value = '';
}

function syncFlow() {
  nodes.value = graph.value.nodes.map((node) => ({
    id: node.id,
    type: 'grc',
    position: { x: node.x, y: node.y },
    data: { ...node },
    draggable: canEdit.value,
  }));
  edges.value = graph.value.edges.map((edge) => ({
    id: edge.id,
    source: edge.source,
    target: edge.target,
    label: edge.label,
    markerEnd: MarkerType.ArrowClosed,
    selected: edge.id === selectedEdgeId.value,
    selectable: true,
  }));
}

function markDirty() {
  dirty.value = true;
  syncFlow();
}

async function loadVersions(preferId = '') {
  loading.value = true;
  errorText.value = '';
  try {
    const rows = await grcList('grc_surec_cizimleri', 'skip=0&limit=200&expand=true&sort=-surum');
    versions.value = rows
      .filter((row) => grcId(row.surecId) === props.surecId || String(row.surecId) === props.surecId)
      .sort((left, right) => Number(right.surum || 0) - Number(left.surum || 0));
    const published = versions.value.find((row) => String(row.durum) === 'yayinda');
    const latest = versions.value[0];
    const chosen = versions.value.find((row) => grcId(row) === preferId)
      || versions.value.find((row) => grcId(row) === props.openVersionId)
      || published
      || latest;
    if (chosen) {
      currentId.value = grcId(chosen);
      const parsed = withoutLooseProcessNodes(parseFlowGraph(chosen.cizimJson));
      graph.value = parsed.nodes.length
        ? parsed
        : starterFlowGraph({
            processName: props.processName,
            controls: props.controls,
            related: props.related,
          });
      dirty.value = parsed.nodes.length === 0;
    } else {
      currentId.value = '';
      graph.value = starterFlowGraph({
        processName: props.processName,
        controls: props.controls,
        related: props.related,
      });
      dirty.value = true;
    }
    clearSelection();
    syncFlow();
    await nextTick();
    fitView({ padding: 0.2 });
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Çizim yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

function askReset() {
  if (!canEdit.value || !dirty.value || saving.value) return;
  resetOpen.value = true;
}

async function confirmReset() {
  resetOpen.value = false;
  await loadVersions(currentId.value);
}

function selectVersion(id: string) {
  const row = versions.value.find((item) => grcId(item) === id);
  if (!row) return;
  currentId.value = id;
  graph.value = withoutLooseProcessNodes(parseFlowGraph(row.cizimJson));
  dirty.value = false;
  clearSelection();
  syncFlow();
  void nextTick(() => fitView({ padding: 0.2 }));
}

function addNode(kind: GrcFlowKind, extra: Partial<GrcFlowNode> = {}) {
  if (!canEdit.value) return;
  const id = `${kind}-${Date.now()}`;
  const maxX = graph.value.nodes.reduce((value, node) => Math.max(value, node.x), 40);
  graph.value.nodes.push({
    id,
    kind,
    label: extra.label || flowKindLabel(kind),
    x: extra.x ?? maxX + 220,
    y: extra.y ?? 150,
    ...extra,
  });
  selectedEdgeId.value = '';
  selectedId.value = id;
  markDirty();
}

function placeFirstControls() {
  if (!canEdit.value) return;
  const existing = new Set(graph.value.nodes.map((node) => node.kontrolId).filter(Boolean));
  props.controls.filter((row) => row.birinci && !existing.has(row.id)).forEach((row, index) => {
    addNode('kontrol', { label: row.label, kontrolId: row.id, x: 220 + index * 220, y: 40 });
  });
}

function onConnect(connection: Connection) {
  if (!canEdit.value || !connection.source || !connection.target) return;
  if (graph.value.edges.some((edge) => edge.source === connection.source && edge.target === connection.target)) return;
  graph.value.edges.push({
    id: `e-${connection.source}-${connection.target}-${Date.now()}`,
    source: connection.source,
    target: connection.target,
  });
  markDirty();
}

function onDragStop(event: { node: Node }) {
  const node = graph.value.nodes.find((item) => item.id === event.node.id);
  if (!node) return;
  node.x = event.node.position.x;
  node.y = event.node.position.y;
  dirty.value = true;
}

function onNodeClick(event: { node: Node }) {
  selectedEdgeId.value = '';
  selectedId.value = event.node.id;
  syncFlow();
}

function onEdgeClick(event: { edge: Edge }) {
  selectedId.value = '';
  selectedEdgeId.value = event.edge.id;
  syncFlow();
}

function onPaneClick() {
  clearSelection();
  syncFlow();
}

function removeSelected() {
  if (!canEdit.value || !selected.value) return;
  const id = selected.value.id;
  graph.value.nodes = graph.value.nodes.filter((node) => node.id !== id);
  graph.value.edges = graph.value.edges.filter((edge) => edge.source !== id && edge.target !== id);
  clearSelection();
  markDirty();
}

function removeSelectedEdge() {
  if (!canEdit.value || !selectedEdge.value) return;
  graph.value.edges = graph.value.edges.filter((edge) => edge.id !== selectedEdge.value?.id);
  selectedEdgeId.value = '';
  markDirty();
}

function reverseSelectedEdge() {
  if (!canEdit.value || !selectedEdge.value) return;
  const edge = selectedEdge.value;
  const source = edge.source;
  edge.source = edge.target;
  edge.target = source;
  markDirty();
}

function insertOnSelectedEdge() {
  if (!canEdit.value || !selectedEdge.value) return;
  const edge = selectedEdge.value;
  const from = graph.value.nodes.find((node) => node.id === edge.source);
  const to = graph.value.nodes.find((node) => node.id === edge.target);
  const x = from && to ? Math.round((from.x + to.x) / 2) : 240;
  let y = from && to ? Math.round((from.y + to.y) / 2) : 150;
  if (from && to && Math.abs(from.x - to.x) < 180 && Math.abs(from.y - to.y) < 80) y += 110;
  const id = `adim-${Date.now()}`;
  graph.value.nodes.push({ id, kind: 'adim', label: 'Yeni adım', x, y });
  graph.value.edges = graph.value.edges.filter((item) => item.id !== edge.id);
  graph.value.edges.push({ id: `e-${edge.source}-${id}-${Date.now()}`, source: edge.source, target: id });
  graph.value.edges.push({ id: `e-${id}-${edge.target}-${Date.now() + 1}`, source: id, target: edge.target });
  selectedEdgeId.value = '';
  selectedId.value = id;
  markDirty();
}

function updateSelected(patch: Partial<GrcFlowNode>) {
  if (!selected.value || !canEdit.value) return;
  Object.assign(selected.value, patch);
  markDirty();
}

function changeKind(kind: string) {
  if (!selected.value || !canEdit.value) return;
  const next = kind as GrcFlowKind;
  const patch: Partial<GrcFlowNode> = { kind: next };
  if (next !== 'kontrol') patch.kontrolId = '';
  if (next !== 'surec') patch.surecId = '';
  if (selected.value.label === 'Yeni adım' || selected.value.label === 'Yeni kontrol' || selected.value.label === flowKindLabel(selected.value.kind)) {
    patch.label = flowKindLabel(next);
  }
  updateSelected(patch);
}

function pickerId(value: unknown): string {
  return String(value || '').trim();
}

function bindControl(value: unknown) {
  const kontrolId = pickerId(value);
  if (!kontrolId) {
    updateSelected({ kontrolId: '' });
    return;
  }
  const cached = controlPicker.labelFor(kontrolId);
  const known = props.controls.find((row) => row.id === kontrolId);
  updateSelected({
    kind: 'kontrol',
    kontrolId,
    label: (cached && cached !== kontrolId ? cached : known?.label) || selected.value?.label || 'Kontrol',
  });
}

function findingKaynak(id: string): 'ic' | 'id' {
  if (selected.value?.bulguKaynak === 'id' || selected.value?.bulguKaynak === 'ic') return selected.value.bulguKaynak;
  return props.findings.find((row) => row.id === id)?.kaynak || 'ic';
}

function findingHref(id: string) {
  const known = props.findings.find((row) => row.id === id);
  if (known) return known.href;
  return findingKaynak(id) === 'id' ? `/apps/grc/id/${id}` : `/apps/grc/ic/${id}`;
}

function bindFinding(kaynak: 'ic' | 'id', value: unknown) {
  const bulguId = pickerId(value);
  if (!bulguId) {
    if (!selected.value?.bulguId || findingKaynak(selected.value.bulguId) === kaynak) {
      updateSelected({ bulguId: '', bulguKaynak: undefined });
    }
    return;
  }
  updateSelected({ bulguId, bulguKaynak: kaynak });
}

async function probeFindingAccess() {
  try {
    await grcList('grc_ic_bulgular', 'skip=0&limit=1&expand=false');
    canReadIcFindings.value = true;
  } catch {
    canReadIcFindings.value = false;
  }
  try {
    await grcList('grc_id_bulgular', 'skip=0&limit=1&expand=false');
    canReadIdFindings.value = true;
  } catch {
    canReadIdFindings.value = false;
  }
}

function bindProcess(surecId: string) {
  const process = props.related.find((row) => row.id === surecId);
  updateSelected({
    kind: 'surec',
    surecId,
    label: process?.label || selected.value?.label || 'Süreç',
  });
}

async function saveDraft(): Promise<boolean> {
  if (!props.canWrite || currentDurum.value === 'arsiv') return false;
  saving.value = true;
  errorText.value = '';
  try {
    if (!graph.value.nodes.length) throw new Error('Boş çizim kaydedilemez.');
    const payload = JSON.stringify(graph.value);
    if (payload.length > 32000) throw new Error('Çizim çok büyük. Düğüm sayısını azaltın.');
    const body = {
      surecId: props.surecId,
      cizimJson: payload,
      guncelleyenId: grcCurrentPersonId() || null,
      not: current.value?.not || '',
    };
    if (current.value && String(current.value.durum) === 'taslak') {
      await grcUpdate('grc_surec_cizimleri', currentId.value, body);
      await loadVersions(currentId.value);
    } else {
      const next = Math.max(0, ...versions.value.map((row) => Number(row.surum || 0))) + 1;
      const created = await grcCreate('grc_surec_cizimleri', { ...body, surum: next, durum: 'taslak' });
      const createdId = grcId(created) || grcId((created as GrcRow).data);
      await loadVersions(createdId);
    }
    dirty.value = false;
    return true;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Çizim kaydedilemedi.';
    return false;
  } finally {
    saving.value = false;
  }
}

async function publish() {
  if (!props.canWrite || currentDurum.value === 'arsiv') return;
  if (dirty.value || !currentId.value) {
    const saved = await saveDraft();
    if (!saved) return;
  }
  if (!currentId.value) return;
  saving.value = true;
  errorText.value = '';
  try {
    for (const row of versions.value) {
      if (String(row.durum) === 'yayinda' && grcId(row) !== currentId.value) {
        await grcUpdate('grc_surec_cizimleri', grcId(row), { durum: 'arsiv' });
      }
    }
    await grcUpdate('grc_surec_cizimleri', currentId.value, { durum: 'yayinda' });
    await loadVersions(currentId.value);
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Çizim yayınlanamadı.';
  } finally {
    saving.value = false;
  }
}

function download(name: string, blob: Blob) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  URL.revokeObjectURL(url);
}

function exportJson() {
  download(`${props.processName || 'surec'}-akis.json`, new Blob([JSON.stringify(graph.value, null, 2)], { type: 'application/json' }));
}

function exportPng() {
  const canvas = document.createElement('canvas');
  const width = Math.max(960, ...graph.value.nodes.map((node) => node.x + 220));
  const height = Math.max(420, ...graph.value.nodes.map((node) => node.y + 140));
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  ctx.fillStyle = '#1b1f27';
  ctx.fillRect(0, 0, width, height);
  ctx.strokeStyle = '#9aa4b2';
  ctx.fillStyle = '#e8edf4';
  ctx.font = '13px sans-serif';
  for (const edge of graph.value.edges) {
    const from = graph.value.nodes.find((node) => node.id === edge.source);
    const to = graph.value.nodes.find((node) => node.id === edge.target);
    if (!from || !to) continue;
    ctx.beginPath();
    ctx.moveTo(from.x + 160, from.y + 36);
    ctx.lineTo(to.x, to.y + 36);
    ctx.stroke();
  }
  for (const node of graph.value.nodes) {
    ctx.fillStyle = node.kind === 'kontrol' ? '#1f4f4a' : node.kind === 'surec' ? '#2a3b55' : '#2a303a';
    ctx.fillRect(node.x, node.y, 170, 72);
    ctx.fillStyle = '#f4f7fb';
    ctx.fillText(flowKindLabel(node.kind), node.x + 10, node.y + 20);
    ctx.fillText(node.label.slice(0, 22), node.x + 10, node.y + 42);
  }
  canvas.toBlob((blob) => {
    if (blob) download(`${props.processName || 'surec'}-akis.png`, blob);
  });
}

function applyImport() {
  try {
    graph.value = withoutLooseProcessNodes(parseFlowGraph(importText.value));
    dirty.value = true;
    importOpen.value = false;
    clearSelection();
    syncFlow();
    void nextTick(() => fitView({ padding: 0.2 }));
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'JSON okunamadı.';
  }
}

function onImportFile(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0];
  if (!file) return;
  void file.text().then((text) => {
    importText.value = text;
    applyImport();
  });
}

watch(() => props.surecId, () => { void loadVersions(); });
watch(() => props.openVersionId, (id) => {
  if (id) selectVersion(id);
});
watch(() => props.active, (active) => {
  if (active) void nextTick(() => fitView({ padding: 0.2 }));
});
onMounted(() => {
  void probeFindingAccess();
  void loadVersions();
});
</script>

<template>
  <v-card variant="outlined" class="rounded-lg mb-4">
    <v-card-title class="d-flex flex-wrap align-center ga-2">
      <span>Akış çizimi</span>
      <v-chip size="small" variant="tonal">{{ current ? `Sürüm ${current.surum}` : 'Kayıtsız taslak' }}</v-chip>
      <v-chip v-if="current" size="small" variant="outlined">{{ grcDurumLabel(current.durum) }}</v-chip>
      <v-chip v-if="dirty" size="small" color="warning" variant="tonal">Kaydedilmedi</v-chip>
    </v-card-title>
    <v-card-text>
      <v-alert v-if="errorText" type="error" variant="tonal" class="mb-3">{{ errorText }}</v-alert>
      <div class="d-flex flex-wrap ga-2 mb-3">
        <v-spacer />
        <v-menu location="bottom end">
          <template #activator="{ props: menuProps }">
            <v-btn
              v-bind="menuProps"
              size="small"
              color="primary"
              variant="flat"
              prepend-icon="mdi-menu"
              append-icon="mdi-menu-down"
              :loading="saving"
            >
              İşlemler
            </v-btn>
          </template>
          <v-list density="compact" min-width="280">
            <v-list-subheader v-if="canEdit">Çizim</v-list-subheader>
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-plus-box-outline"
              title="Adım ekle"
              subtitle="Tuvale yeni bir adım kutusu koyar"
              @click="addNode('adim', { label: 'Yeni adım' })"
            />
            <v-list-subheader v-if="canEdit">Doldur</v-list-subheader>
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-shield-check-outline"
              title="Birinci seviye kontroller"
              subtitle="Eksik birinci seviye kontrolleri tuvale alır"
              @click="placeFirstControls"
            />
            <v-list-subheader>Aktar</v-list-subheader>
            <v-list-item
              prepend-icon="mdi-code-json"
              title="JSON indir"
              subtitle="Çizimi dosya olarak kaydeder"
              @click="exportJson"
            />
            <v-list-item
              prepend-icon="mdi-file-image-outline"
              title="PNG indir"
              subtitle="Çizimin görüntüsünü indirir"
              @click="exportPng"
            />
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-file-upload-outline"
              title="JSON al"
              subtitle="İndirilen çizim dosyasını tuvale yükler"
              @click="importOpen = true"
            />
            <v-list-subheader v-if="canEdit">Kayıt</v-list-subheader>
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-content-save-outline"
              title="Kaydet"
              subtitle="Çizimi taslak sürüm olarak saklar"
              :disabled="saving"
              @click="saveDraft"
            />
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-restore"
              title="Reset"
              subtitle="Kaydedilmemiş değişiklikleri geri alır"
              :disabled="saving || !dirty"
              @click="askReset"
            />
            <v-list-item
              v-if="canEdit"
              prepend-icon="mdi-publish"
              title="Yayınla"
              subtitle="Bu sürümü süreç kartında geçerli çizer"
              :disabled="saving"
              @click="publish"
            />
          </v-list>
        </v-menu>
      </div>
      <div v-if="loading" class="text-body-2">Çizim yükleniyor.</div>
      <div v-else class="d-flex flex-column flex-lg-row ga-3">
        <div class="grc-flow-canvas flex-grow-1 rounded-lg overflow-hidden">
          <VueFlow
            v-model:nodes="nodes"
            v-model:edges="edges"
            :nodes-draggable="canEdit"
            :nodes-connectable="canEdit"
            :edges-updatable="false"
            fit-view-on-init
            @connect="onConnect"
            @node-click="onNodeClick"
            @edge-click="onEdgeClick"
            @pane-click="onPaneClick"
            @node-drag-stop="onDragStop"
          >
            <Background pattern-color="rgba(120,130,150,.22)" :gap="20" />
            <Controls position="bottom-left" />
            <MiniMap position="bottom-right" pannable zoomable />
            <template #node-grc="{ data }">
              <div class="grc-flow-node" :class="[`is-${data.kind}`, { selected: data.id === selectedId }]">
                <Handle type="target" :position="Position.Left" />
                <div class="text-caption text-medium-emphasis">{{ flowKindLabel(data.kind) }}</div>
                <div class="text-body-2 font-weight-medium">{{ data.label }}</div>
                <div v-if="data.birim || data.unvan" class="text-caption">{{ [data.birim, data.unvan].filter(Boolean).join(' · ') }}</div>
                <Handle type="source" :position="Position.Right" />
              </div>
            </template>
          </VueFlow>
        </div>
        <v-card v-if="selected" variant="tonal" class="pa-3" style="min-width: 280px; max-width: 340px">
          <div class="text-subtitle-2 mb-2">Kutu</div>
          <v-select
            :model-value="selected.kind"
            :items="kindItems"
            item-title="title"
            item-value="value"
            label="Tür"
            density="compact"
            variant="outlined"
            :readonly="!canEdit"
            @update:model-value="changeKind(String($event || 'adim'))"
          />
          <v-text-field
            :model-value="selected.label"
            label="Ad"
            density="compact"
            variant="outlined"
            class="mt-2"
            :readonly="!canEdit"
            @update:model-value="updateSelected({ label: String($event || '') })"
          />
          <div v-if="selected.kind === 'kontrol'" class="mt-2">
            <OcLookupDatasetPickerField
              :model-value="selected.kontrolId || null"
              :external-picker="controlPicker"
              :lookup-config="controlLookup"
              label="Kontrol"
              placeholder="Kontrol seçin"
              density="compact"
              variant="outlined"
              hide-details
              :disabled="!canEdit"
              @update:model-value="bindControl"
            />
          </div>
          <v-select
            v-if="selected.kind === 'surec'"
            :model-value="selected.surecId || null"
            :items="related"
            item-title="label"
            item-value="id"
            label="Süreç"
            density="compact"
            variant="outlined"
            class="mt-2"
            :readonly="!canEdit"
            clearable
            @update:model-value="bindProcess(String($event || ''))"
          />
          <v-text-field
            :model-value="selected.birim || ''"
            label="Birim"
            density="compact"
            variant="outlined"
            class="mt-2"
            :readonly="!canEdit"
            @update:model-value="updateSelected({ birim: String($event || '') })"
          />
          <v-text-field
            :model-value="selected.unvan || ''"
            label="Unvan"
            density="compact"
            variant="outlined"
            class="mt-2"
            :readonly="!canEdit"
            @update:model-value="updateSelected({ unvan: String($event || '') })"
          />
          <div class="mt-2">
            <MngDirectoryPickerField
              :model-value="selected.sahipId || null"
              entity="user"
              label="Kişi"
              placeholder="Kişi seçin"
              density="compact"
              variant="outlined"
              :disabled="!canEdit"
              @update:model-value="updateSelected({ sahipId: String($event || '') })"
            />
          </div>
          <div v-if="selected.sahipId" class="text-caption mt-1">{{ grcPersonName(selected.sahipId) }}</div>
          <div v-if="canReadIcFindings" class="mt-2">
            <OcLookupDatasetPickerField
              :model-value="selected.bulguId && findingKaynak(selected.bulguId) === 'ic' ? selected.bulguId : null"
              :external-picker="icFindingPicker"
              :lookup-config="findingLookup"
              label="İç kontrol bulgusu"
              placeholder="Bulgu seçin"
              density="compact"
              variant="outlined"
              hide-details
              :disabled="!canEdit"
              @update:model-value="bindFinding('ic', $event)"
            />
          </div>
          <div v-if="canReadIdFindings" class="mt-2">
            <OcLookupDatasetPickerField
              :model-value="selected.bulguId && findingKaynak(selected.bulguId) === 'id' ? selected.bulguId : null"
              :external-picker="idFindingPicker"
              :lookup-config="findingLookup"
              label="İç denetim bulgusu"
              placeholder="Bulgu seçin"
              density="compact"
              variant="outlined"
              hide-details
              :disabled="!canEdit"
              @update:model-value="bindFinding('id', $event)"
            />
          </div>
          <div class="d-flex ga-2 mt-3">
            <v-btn
              v-if="selected.kontrolId"
              size="small"
              variant="text"
              :to="`/apps/grc/ic/kontroller/${selected.kontrolId}`"
              target="_blank"
              rel="noopener noreferrer"
            >
              Kontrol kartı
            </v-btn>
            <v-btn
              v-if="selected.surecId"
              size="small"
              variant="text"
              :to="`/apps/grc/ic/surecler/${selected.surecId}`"
            >
              Süreç kartı
            </v-btn>
            <v-btn
              v-if="selected.bulguId"
              size="small"
              variant="text"
              :to="findingHref(selected.bulguId)"
              target="_blank"
              rel="noopener noreferrer"
            >
              Bulgu kartı
            </v-btn>
            <v-spacer />
            <v-btn v-if="canEdit" size="small" color="error" variant="text" @click="removeSelected">Sil</v-btn>
          </div>
        </v-card>
        <v-card v-else-if="selectedEdge" variant="tonal" class="pa-3" style="min-width: 280px; max-width: 340px">
          <div class="text-subtitle-2 mb-2">Ok</div>
          <div class="text-body-2 mb-3">{{ nodeLabel(selectedEdge.source) }} → {{ nodeLabel(selectedEdge.target) }}</div>
          <div class="d-flex flex-column ga-2">
            <v-btn v-if="canEdit" size="small" variant="tonal" @click="insertOnSelectedEdge">Araya adım ekle</v-btn>
            <v-btn v-if="canEdit" size="small" variant="tonal" @click="reverseSelectedEdge">Yönü değiştir</v-btn>
            <v-btn v-if="canEdit" size="small" color="error" variant="text" @click="removeSelectedEdge">Oku sil</v-btn>
          </div>
        </v-card>
        <v-card v-else variant="tonal" class="pa-3" style="min-width: 280px; max-width: 340px">
          <div class="text-subtitle-2 mb-2">Seçim</div>
          <div class="text-body-2 text-medium-emphasis">Bir kutu veya ok seçin. Ok seçilince araya adım ekleyebilir, yönü değiştirebilir veya oku silebilirsiniz.</div>
        </v-card>
      </div>
      <div class="mt-4">
        <div class="text-caption text-medium-emphasis mb-1">Etkilenen süreçler</div>
        <div class="text-body-2 text-medium-emphasis mb-2">Bu bağlar iş akışının adımı değildir. Süreç kartındaki etkilenen süreç kaydından gelir.</div>
        <div class="d-flex flex-wrap ga-2">
          <v-chip
            v-for="row in related"
            :key="row.id"
            variant="tonal"
            class="cursor-pointer"
            @click="navigateTo(`/apps/grc/ic/surecler/${row.id}`)"
          >
            {{ row.label }}
          </v-chip>
          <span v-if="related.length === 0" class="text-body-2 text-medium-emphasis">Etkilenen süreç yok.</span>
        </div>
      </div>
    </v-card-text>
  </v-card>

  <v-dialog v-model="resetOpen" max-width="480">
    <v-card>
      <v-card-title>Çizimi resetle</v-card-title>
      <v-card-text>
        Kaydedilmemiş değişiklikler silinir. Tuval, açık olan kayıtlı sürüme döner.
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="resetOpen = false">Vazgeç</v-btn>
        <v-btn color="primary" @click="confirmReset">Reset</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="importOpen" max-width="640">
    <v-card>
      <v-card-title>Çizim JSON al</v-card-title>
      <v-card-text>
        <p class="text-body-2 mb-3">Dosya bizim dışa aktardığımız JSON olmalıdır. BPMN ve Visio bu teslimde alınmaz.</p>
        <input type="file" accept="application/json,.json" @change="onImportFile" />
        <v-textarea v-model="importText" label="JSON" variant="outlined" rows="8" class="mt-3" />
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="importOpen = false">Vazgeç</v-btn>
        <v-btn color="primary" @click="applyImport">Uygula</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.grc-flow-node {
  min-width: 160px;
  max-width: 200px;
  padding: 10px 12px;
  border-radius: 10px;
  border: 1px solid rgba(var(--v-theme-on-surface), 0.16);
  background: rgb(var(--v-theme-surface));
}
.grc-flow-node.is-kontrol { border-color: rgba(var(--v-theme-primary), 0.7); }
.grc-flow-node.is-surec { border-style: dashed; }
.grc-flow-node.selected { box-shadow: 0 0 0 2px rgba(var(--v-theme-primary), 0.45); }
</style>

<style>
@import '@vue-flow/core/dist/style.css';
@import '@vue-flow/core/dist/theme-default.css';
@import '@vue-flow/controls/dist/style.css';
@import '@vue-flow/minimap/dist/style.css';

.vue-flow__edge.selected .vue-flow__edge-path {
  stroke: rgb(var(--v-theme-primary));
  stroke-width: 3;
}
</style>
