import { fetchFromDataGateway } from '@/services/apiService';
import { afListFiltersToQueryString, type AfListFilter } from '@/utils/afListFilters';

export interface AfListSearchField {
  field: string;
  title?: string;
  source?: 'slip' | 'line' | 'asset' | 'tutanak';
  operators?: string[];
  dataset?: string;
  displayField?: string;
  items?: { value: string; label: string }[];
}

export interface AfListSearchConfig {
  lines?: {
    dataset: string;
    linkField: string;
    assetDataset: string;
    assetField: string;
  };
  fields: AfListSearchField[];
}

export function searchFieldKey(field: AfListSearchField): string {
  if (field.source === 'tutanak' || field.field === '__tutanak') return '__tutanak';
  if (field.source === 'line' || field.source === 'asset') return `${field.source}.${field.field}`;
  return field.field;
}

function rowsOf(payload: unknown): Record<string, unknown>[] {
  if (Array.isArray(payload)) return payload.filter((row) => row && typeof row === 'object') as Record<string, unknown>[];
  const record = payload && typeof payload === 'object' ? payload as Record<string, unknown> : null;
  const nested = record?.data ?? record?.items;
  return Array.isArray(nested) ? nested.filter((row) => row && typeof row === 'object') as Record<string, unknown>[] : [];
}

function idOf(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value).trim();
  if (value && typeof value === 'object') {
    const record = value as Record<string, unknown>;
    return String(record.__dataId || record.dataId || record.id || '').trim();
  }
  return '';
}

async function readIds(dataset: string, filter: string, idField: string): Promise<string[]> {
  const query = new URLSearchParams({ limit: '1000', expand: 'false' });
  if (filter) query.set('filter', filter);
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}?${query.toString()}`,
    'GET',
  );
  return [...new Set(rowsOf(payload).map((row) => idOf(row[idField] ?? row.__dataId)).filter(Boolean))];
}

function idClause(ids: string[], operator: 'in' | 'nin'): string {
  if (!ids.length) return operator === 'in' ? '__dataId:eq:__none__' : '';
  return `__dataId:${operator}:${JSON.stringify(ids)}`;
}

async function matchingSlipIds(
  assetFilters: AfListFilter[],
  lineFilters: AfListFilter[],
  search: AfListSearchConfig,
): Promise<string[]> {
  const lines = search.lines;
  if (!lines?.dataset || !lines.linkField) return [];
  const parts: string[] = [];
  if (assetFilters.length && lines.assetDataset && lines.assetField) {
    const assetIds = await readIds(lines.assetDataset, afListFiltersToQueryString(assetFilters), '__dataId');
    if (!assetIds.length) return [];
    parts.push(`${lines.assetField}:in:${JSON.stringify(assetIds)}`);
  }
  const lineFilter = afListFiltersToQueryString(lineFilters);
  if (lineFilter) parts.push(lineFilter);
  if (!parts.length) return [];
  return readIds(lines.dataset, parts.join(','), lines.linkField);
}

async function linkedSlipIds(dataset: string): Promise<Set<string>> {
  const filter = `relationType:eq:tutanak,datasetName:eq:${dataset}`;
  const ids = await readIds('dm_resource_links', filter, 'targetId');
  return new Set(ids);
}

/** Fiş sorgusuna gidecek filtre. Satır ve tutanak koşulları fiş kimliğine indirgenir. */
export async function slipFilterFromSearch(
  filters: AfListFilter[],
  search: AfListSearchConfig,
  slipDataset: string,
): Promise<string> {
  const specs = new Map(search.fields.map((field) => [searchFieldKey(field), field]));
  const slip: AfListFilter[] = [];
  const asset: AfListFilter[] = [];
  const line: AfListFilter[] = [];
  let tutanak = '';
  for (const filter of filters) {
    const spec = specs.get(filter.field);
    const source = spec?.source || (filter.field === '__tutanak' ? 'tutanak' : 'slip');
    if (source === 'tutanak') tutanak = filter.value;
    else if (source === 'asset') asset.push({ field: spec?.field || filter.field, operator: filter.operator, value: filter.value });
    else if (source === 'line') line.push({ field: spec?.field || filter.field, operator: filter.operator, value: filter.value });
    else slip.push(filter);
  }

  const parts = [afListFiltersToQueryString(slip)].filter(Boolean);
  let scope: string[] | null = null;
  if (asset.length || line.length) scope = await matchingSlipIds(asset, line, search);
  if (tutanak === 'var' || tutanak === 'yok') {
    const linked = await linkedSlipIds(slipDataset);
    if (tutanak === 'var') scope = scope ? scope.filter((id) => linked.has(id)) : [...linked];
    else if (scope) scope = scope.filter((id) => !linked.has(id));
    else parts.push(idClause([...linked], 'nin'));
  }
  if (scope) parts.push(idClause(scope, 'in'));
  return parts.filter(Boolean).join(',');
}
