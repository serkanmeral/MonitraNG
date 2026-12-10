<script setup lang="ts">
import { onMounted, ref } from 'vue';
import DiFilePreviewDialog from '@/components/apps/document-intelligence/DiFilePreviewDialog.vue';
import DiMarkdownPreviewDialog from '@/components/apps/document-intelligence/DiMarkdownPreviewDialog.vue';
import DiResourceEditorDialog from '@/components/apps/document-intelligence/DiResourceEditorDialog.vue';
import { fetchFromDataGateway } from '@/services/apiService';
import {
  diDownloadResource,
  diGetById,
  diGetLinkedResourcesForDatasetRow,
} from '@/services/documentIntelligenceService';
import { DI_RESOURCE_TYPE, type DiLinkedResource, type DiResource } from '@/types/apps/documentIntelligence';
import { isDiOfficeEditable } from '@/utils/diFilePreview';
import type { AfListExpand, AfListExpandColumn } from '@/stores/apps/automatedForms';

const props = defineProps<{
  parentId: string;
  config: AfListExpand;
}>();

const emit = defineEmits<{
  preview: [file: unknown];
}>();

const loading = ref(true);
const errorText = ref('');
const lines = ref<Record<string, unknown>[]>([]);
const lookups = ref<Record<string, Record<string, string>>>({});
const lineLinks = ref<Record<string, DiLinkedResource[]>>({});
const previewBusyId = ref<string | null>(null);
const filePreviewOpen = ref(false);
const filePreviewResource = ref<DiResource | null>(null);
const editorOpen = ref(false);
const editorResource = ref<DiResource | null>(null);
const markdownOpen = ref(false);
const markdownResource = ref<DiResource | null>(null);

function asRecord(value: unknown): Record<string, unknown> | null {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
}

function rowsOf(payload: unknown): Record<string, unknown>[] {
  if (Array.isArray(payload)) return payload.filter((row) => asRecord(row)) as Record<string, unknown>[];
  const record = asRecord(payload);
  const nested = record?.data ?? record?.items;
  return Array.isArray(nested) ? (nested.filter((row) => asRecord(row)) as Record<string, unknown>[]) : [];
}

function dig(row: Record<string, unknown>, path: string): unknown {
  let current: unknown = row;
  for (const part of path.split('.')) {
    const record = asRecord(current);
    if (!record) return undefined;
    current = record[part];
  }
  return current;
}

function fileList(value: unknown): unknown[] {
  if (value == null || value === '') return [];
  return (Array.isArray(value) ? value : [value]).filter((item) => item != null && item !== '');
}

function fileLabel(file: unknown): string {
  const record = asRecord(file);
  if (record && typeof record.file_name === 'string' && record.file_name.trim()) {
    const base = record.file_name.trim();
    const ext = typeof record.file_ext === 'string' ? record.file_ext.trim() : '';
    if (!ext) return base;
    const suffix = ext.startsWith('.') ? ext : `.${ext}`;
    return base.toLowerCase().endsWith(suffix.toLowerCase()) ? base : `${base}${suffix}`;
  }
  const path = typeof file === 'string'
    ? file
    : (record && typeof record.path === 'string' ? record.path : '');
  return path.split('/').pop() || 'Dosya';
}

function lineId(row: Record<string, unknown>): string {
  return String(row.__dataId || row.dataId || '').trim();
}

function linksFor(row: Record<string, unknown>): DiLinkedResource[] {
  const id = lineId(row);
  return id ? lineLinks.value[id] || [] : [];
}

function linkLabel(item: DiLinkedResource): string {
  return item.title?.trim() || item.name?.trim() || item.resourceId;
}

function choiceChip(row: Record<string, unknown>, column: AfListExpandColumn) {
  const value = dig(row, column.field);
  if (typeof value !== 'string' || !value.trim()) return null;
  const code = value.trim();
  return {
    label: column.labels?.[code] || code,
    color: column.colors?.[code] || 'primary',
  };
}

async function viewLink(item: DiLinkedResource) {
  const resourceId = item.resourceId?.trim();
  if (!resourceId) return;
  previewBusyId.value = item.linkId;
  errorText.value = '';
  try {
    const resource = await diGetById(resourceId);
    if (resource.type === DI_RESOURCE_TYPE.markdown) {
      markdownResource.value = resource;
      markdownOpen.value = true;
      return;
    }
    if (resource.type === DI_RESOURCE_TYPE.file && isDiOfficeEditable(resource)) {
      editorResource.value = resource;
      editorOpen.value = true;
      return;
    }
    filePreviewResource.value = resource;
    filePreviewOpen.value = true;
  } catch (error: unknown) {
    const source = error as { message?: string };
    errorText.value = source?.message || 'Belge açılamadı.';
  } finally {
    previewBusyId.value = null;
  }
}

async function downloadResource(resource: DiResource) {
  const { blob, fileName } = await diDownloadResource(resource.id, resource.fileName || resource.name);
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName || resource.fileName || resource.name || 'dosya';
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}

function cellText(row: Record<string, unknown>, column: AfListExpandColumn): string {
  const value = dig(row, column.field);
  if (column.kind === 'count') {
    const count = Array.isArray(value) ? value.length : value ? 1 : 0;
    return count > 0 ? String(count) : '—';
  }
  if (column.labels && typeof value === 'string') return column.labels[value] || value || '—';
  if (value == null || value === '') return '—';
  if (Array.isArray(value)) return value.length ? String(value.length) : '—';
  const record = asRecord(value);
  if (record) {
    const named = column.displayField ? record[column.displayField] : undefined;
    const text = named ?? record.ad ?? record.name ?? record.demirbasNo ?? record.unvan;
    return text != null && String(text).trim() ? String(text).trim() : '—';
  }
  const raw = String(value).trim();
  if (!raw) return '—';
  if (column.lookupDataset) return lookups.value[column.lookupDataset]?.[raw] || '—';
  return raw;
}

async function loadLookup(dataset: string) {
  if (lookups.value[dataset]) return;
  const rows = rowsOf(
    await fetchFromDataGateway(
      `/api/v1/data/${encodeURIComponent(dataset)}?limit=500&expand=false`,
      'GET',
    ),
  );
  const map: Record<string, string> = {};
  for (const row of rows) {
    const id = String(row.__dataId || row.dataId || '').trim();
    const label = String(row.ad || row.name || row.unvan || row.kod || '').trim();
    if (id && label) map[id] = label;
  }
  lookups.value = { ...lookups.value, [dataset]: map };
}

onMounted(async () => {
  if (!props.parentId) {
    loading.value = false;
    return;
  }
  try {
    const filter = `${props.config.linkField}:eq:${props.parentId}`;
    lines.value = rowsOf(
      await fetchFromDataGateway(
        `/api/v1/data/${encodeURIComponent(props.config.dataset)}?limit=200&expand=true&filter=${encodeURIComponent(filter)}`,
        'GET',
      ),
    );
    const datasets = [...new Set(props.config.columns.map((column) => column.lookupDataset).filter(Boolean))] as string[];
    await Promise.all(datasets.map((dataset) => loadLookup(dataset)));
    if (props.config.columns.some((column) => column.kind === 'documents')) {
      const entries = await Promise.all(
        lines.value.map(async (row) => {
          const id = lineId(row);
          if (!id) return ['', []] as const;
          try {
            const result = await diGetLinkedResourcesForDatasetRow(props.config.dataset, id);
            return [id, result.items] as const;
          } catch {
            return [id, []] as const;
          }
        }),
      );
      const next: Record<string, DiLinkedResource[]> = {};
      for (const [id, items] of entries) {
        if (id) next[id] = [...items];
      }
      lineLinks.value = next;
    }
  } catch (error: unknown) {
    const source = error as { message?: string };
    errorText.value = source?.message || 'Satırlar yüklenemedi.';
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div class="af-list-expand">
    <div v-if="loading" class="text-body-2 text-medium-emphasis">Satırlar yükleniyor.</div>
    <div v-else-if="errorText" class="text-body-2 text-error">{{ errorText }}</div>
    <div v-else-if="lines.length === 0" class="text-body-2 text-medium-emphasis">
      {{ config.emptyText || 'Satır yok.' }}
    </div>
    <v-table v-else density="compact" class="af-list-expand-table">
      <thead>
        <tr>
          <th v-for="column in config.columns" :key="column.field">{{ column.title }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(line, index) in lines" :key="String(line.__dataId || index)">
          <td v-for="column in config.columns" :key="column.field">
            <template v-if="column.kind === 'files'">
              <span v-if="fileList(dig(line, column.field)).length === 0" class="text-medium-emphasis">—</span>
              <div v-else class="d-flex flex-wrap ga-1 py-1">
                <v-chip
                  v-for="(file, fileIndex) in fileList(dig(line, column.field))"
                  :key="fileIndex"
                  size="small"
                  variant="tonal"
                  color="primary"
                  class="cursor-pointer"
                  @click.stop="emit('preview', file)"
                >
                  <v-icon icon="mdi-file" size="14" class="mr-1" />
                  <span class="text-truncate" style="max-width: 180px">{{ fileLabel(file) }}</span>
                </v-chip>
              </div>
            </template>
            <template v-else-if="column.kind === 'documents'">
              <span v-if="!linksFor(line).length" class="text-medium-emphasis">—</span>
              <div v-else class="d-flex flex-wrap ga-1 py-1">
                <v-chip
                  v-for="item in linksFor(line)"
                  :key="item.linkId"
                  size="small"
                  variant="tonal"
                  color="primary"
                  @click.stop="viewLink(item)"
                >
                  <template #prepend>
                    <v-progress-circular
                      v-if="previewBusyId === item.linkId"
                      indeterminate
                      size="14"
                      width="2"
                      class="mr-1"
                    />
                    <v-icon v-else icon="mdi-eye-outline" size="16" class="mr-1" />
                  </template>
                  <span class="text-truncate" style="max-width: 160px">{{ linkLabel(item) }}</span>
                </v-chip>
              </div>
            </template>
            <template v-else-if="column.format === 'choiceChip'">
              <span v-if="!choiceChip(line, column)" class="text-medium-emphasis">—</span>
              <v-chip v-else size="small" variant="tonal" :color="choiceChip(line, column)?.color || 'primary'">
                {{ choiceChip(line, column)?.label }}
              </v-chip>
            </template>
            <template v-else>{{ cellText(line, column) }}</template>
          </td>
        </tr>
      </tbody>
    </v-table>
    <DiFilePreviewDialog v-model="filePreviewOpen" :resource="filePreviewResource" @download="downloadResource" />
    <DiMarkdownPreviewDialog v-model="markdownOpen" :resource="markdownResource" />
    <DiResourceEditorDialog v-model="editorOpen" :resource="editorResource" />
  </div>
</template>

<style scoped>
.af-list-expand {
  padding: 12px 16px 16px 16px;
  background: rgba(var(--v-theme-on-surface), 0.03);
}

.af-list-expand-table {
  background: transparent;
}
</style>
