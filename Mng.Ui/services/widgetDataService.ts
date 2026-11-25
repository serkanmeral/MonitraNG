import { fetchFromDataGateway } from './apiService';
import type { DataSourceConfigData, Widget } from '@/stores/apps/widget';
import type { SurfaceContext } from '@/types/apps/widgetManifest';
import {
  fetchManifestWidgetData,
  getManifestBindingFromWidget,
} from '@/services/widgetManifestDataService';
import {
  isManifestServiceDataSource,
  isManifestStaticDataSource,
  resolveManifestBindingForFetch,
  adaptWidgetForRuntime,
  type WidgetLike,
} from '@/utils/widgets/widgetManifestAdapter';

/**
 * Widget Data Service
 * Widget'ların dataSource yapılandırmasına göre veri çekme işlemlerini yönetir.
 */

export interface WidgetDataResponse {
  data: any;
  total?: number; // For pagination (default GET only)
  [key: string]: any;
}

/**
 * Widget'ın dataSource yapılandırmasına göre veri çeker
 * @param widget Widget entity
 * @returns Widget verisi
 */
export async function fetchWidgetData(
  widget: Widget,
  context: SurfaceContext = {},
): Promise<WidgetDataResponse> {
  const manifestBinding = resolveManifestBindingForFetch(widget as WidgetLike, context);
  if (manifestBinding && (manifestBinding.kind === 'serviceRef' || manifestBinding.kind === 'queryRef')) {
    return fetchManifestWidgetData(manifestBinding);
  }
  const legacyBinding = getManifestBindingFromWidget(widget);
  if (legacyBinding?.kind === 'serviceRef' || legacyBinding?.kind === 'queryRef') {
    return fetchManifestWidgetData(legacyBinding);
  }
  if (isManifestStaticDataSource(widget.dataSource)) {
    return { data: [], total: 0 };
  }

  const serviceBinding =
    manifestBinding ??
    legacyBinding ??
    (isManifestServiceDataSource(widget.dataSource)
      ? resolveManifestBindingForFetch(adaptWidgetForRuntime(widget as WidgetLike, context), context)
      : null);
  if (isManifestServiceDataSource(widget.dataSource)) {
    const binding =
      serviceBinding ??
      getManifestBindingFromWidget(widget) ??
      resolveManifestBindingForFetch(adaptWidgetForRuntime(widget as WidgetLike, context), context);
    if (binding && (binding.kind === 'serviceRef' || binding.kind === 'queryRef')) {
      return fetchManifestWidgetData(binding);
    }
    throw new Error('Manifest servis bağlantısı çözülemedi');
  }

  const dataSource = widget.dataSource;

  // Validate dataSource
  if (!dataSource || dataSource.type !== 'data') {
    throw new Error('Widget dataSource yapılandırması geçersiz veya eksik');
  }

  if (!dataSource.dataset) {
    throw new Error('Widget dataSource dataset belirtilmemiş');
  }

  const dataset = dataSource.dataset;
  const getMethod = dataSource.getMethod || 'default';

  try {
    switch (getMethod) {
      case 'default':
        return await fetchWidgetDataDefault(
          dataset,
          dataSource.default || {},
          (widget.config || {}) as Record<string, any>,
          context,
        );

      case 'query':
        return await fetchWidgetDataQuery(dataset, dataSource.query || { match: {} });

      case 'aggregate':
        return await fetchWidgetDataAggregate(dataset, dataSource.aggregate || { pipeline: [] });

      case 'predefined':
        if (!dataSource.predefined?.queryName) {
          throw new Error('Predefined query için queryName belirtilmemiş');
        }
        return await fetchWidgetDataPredefined(
          dataset,
          dataSource.predefined.queryName,
          dataSource.predefined.parameters || {},
          dataSource.mapping,
        );

      default:
        throw new Error(`Geçersiz getMethod: ${getMethod}`);
    }
  } catch (error: any) {
    throw new Error(`Widget verisi çekilirken hata: ${error.message || error}`);
  }
}

/**
 * Default GET işlemi - Liste çekme
 */
async function fetchWidgetDataDefault(
  dataset: string,
  config: DataSourceConfigData['default'],
  widgetConfig?: Record<string, any>,
  context: SurfaceContext = {},
): Promise<WidgetDataResponse> {
  const q = new URLSearchParams();

  let filter = config?.filter;
  let runtimeConfig = widgetConfig;

  if (dataset === 'mon_metrics' && widgetConfig?.monitoring) {
    const resolved = await resolveMonitoringQuery(widgetConfig, context, filter);
    filter = resolved.filter;
    runtimeConfig = resolved.config;
    const minutes = resolved.minutes;
    if (minutes != null && minutes > 0) {
      const since = new Date(Date.now() - minutes * 60 * 1000);
      const tsFilter = `timestamp:gte:${since.toISOString()}`;
      filter = filter ? `${filter},${tsFilter}` : tsFilter;
    }
  }

  // Limit: widgetConfig override (monitoring) veya dataSource default
  const effectiveLimit = runtimeConfig?.limit ?? config?.limit;
  if (config?.skip !== undefined) q.set('skip', String(config.skip));
  if (effectiveLimit !== undefined) q.set('limit', String(effectiveLimit));
  if (config?.sort) q.set('sort', config.sort);
  if (filter) q.set('filter', filter);
  if (config?.fields) q.set('fields', config.fields);
  if (config?.search) q.set('search', config.search);
  if (config?.format) q.set('format', config.format);
  if (config?.expand !== undefined) q.set('expand', String(config.expand));
  if (config?.deep !== undefined) q.set('deep', String(config.deep));
  if (config?.showHistory !== undefined) q.set('showHistory', String(config.showHistory));

  const url = `/api/v1/data/${dataset}?${q.toString()}`;
  const data = await fetchFromDataGateway(url, 'GET');

  // X-Total-Count header'ı fetchFromDataGateway tarafından response._totalCount'a ekleniyor
  let items = Array.isArray(data) ? data : [];
  const total = (data as any)?._totalCount ?? items.length;

  const presentation = runtimeConfig?.presentation;
  const divisor = Number(runtimeConfig?.valueDivisor);
  if (
    dataset === 'mon_metrics' &&
    runtimeConfig?.monitoring &&
    presentation !== 'latestColumns' &&
    divisor > 0 &&
    items.length > 0
  ) {
    items = items.map((item) => {
      const raw = item?.value ?? item?.Value;
      const num = typeof raw === 'number' ? raw : parseFloat(raw);
      if (!Number.isFinite(num)) return item;
      return { ...item, value: Math.round((num / divisor) * 100) / 100 };
    });
  }

  let summary: Array<{ label: string; text: string }> = [];
  if (dataset === 'mon_metrics' && runtimeConfig?.monitoring && items.length > 0) {
    if (presentation === 'usedFree') {
      const built = usedFreeSlices(items, runtimeConfig);
      items = built.slices;
      summary = built.summary;
    } else if (runtimeConfig?.showHeadline || runtimeConfig?.compareCode) {
      summary = capacitySummary(items, runtimeConfig);
      if (runtimeConfig?.compareCode && runtimeConfig?.collectibleCode) {
        items = items.filter((item) => metricCodeOf(item) === runtimeConfig.collectibleCode);
      }
    }
    if (presentation === 'latestColumns') {
      items = latestColumns(items, runtimeConfig);
    } else if (runtimeConfig.seriesBy === 'subject') {
      items = pivotMonMetricsBySubject(items);
    } else if (runtimeConfig.multiSeries && runtimeConfig.series?.length > 1) {
      items = pivotMonMetricsForMultiSeries(items, runtimeConfig.series);
    }
  }

  return {
    data: items,
    total,
    ...(summary.length ? { summary } : {}),
  };
}

function assetTypeIdsOf(source: { assetTypeId?: string; assetTypeIds?: string[] } | null | undefined): string[] {
  const many = Array.isArray(source?.assetTypeIds)
    ? source.assetTypeIds.filter((id) => typeof id === 'string' && id.length > 0)
    : [];
  if (many.length > 0) return many;
  return typeof source?.assetTypeId === 'string' && source.assetTypeId ? [source.assetTypeId] : [];
}

function assetTypeFilter(ids: string[]): string {
  if (ids.length === 1) return `type:eq:${ids[0]}`;
  if (ids.length > 1) return inClause('type', ids);
  return '';
}

function inClause(field: string, values: string[]): string {
  const list = values.map((value) => `"${value.replace(/"/g, '')}"`).join(',');
  return `${field}:in:[${list}]`;
}

function splitFilterClauses(filter?: string): string[] {
  const clauses: string[] = [];
  let current = '';
  let depth = 0;
  for (const ch of filter ?? '') {
    if (ch === '[') depth += 1;
    else if (ch === ']' && depth > 0) depth -= 1;
    if (ch === ',' && depth === 0) {
      const part = current.trim();
      if (part.split(':').length >= 3) clauses.push(part);
      current = '';
      continue;
    }
    current += ch;
  }
  const last = current.trim();
  if (last.split(':').length >= 3) clauses.push(last);
  return clauses;
}

function monitoringMinutes(widgetConfig: Record<string, any>, context: SurfaceContext): number | null {
  if (widgetConfig.followSurfaceTime && context.timeRange?.hours && context.timeRange.hours > 0) {
    return context.timeRange.hours * 60;
  }
  const minutes = widgetConfig.timeRangeMinutes;
  return minutes == null ? null : Number(minutes);
}

async function resolveMonitoringAssets(
  widgetConfig: Record<string, any>,
  context: SurfaceContext,
): Promise<Array<{ id: string; name: string }> | null> {
  const scope = widgetConfig.assetScope;
  if (scope === 'surface') {
    const id = String(context.variables?.assetId ?? '').trim();
    return id ? [{ id, name: id }] : [];
  }
  if (scope !== 'byType') return null;
  const typeIds = assetTypeIdsOf(widgetConfig);
  if (typeIds.length === 0) return null;
  try {
    const raw = await fetchFromDataGateway(
      `/api/v1/data/mon_assets?filter=${encodeURIComponent(assetTypeFilter(typeIds))}&limit=200`,
    );
    const rows = Array.isArray(raw) ? raw : raw?.items ?? raw?.data ?? [];
    return rows
      .filter((row: any) => row?.status !== 'decommissioned' && row?.__dataId)
      .map((row: any) => ({ id: String(row.__dataId), name: String(row.name || row.__dataId) }));
  } catch {
    return [];
  }
}

/** Tipe göre ve dashboard sunucusu kapsamlarında asset filtresini sorgu anında kurar. */
async function resolveMonitoringQuery(
  widgetConfig: Record<string, any>,
  context: SurfaceContext,
  savedFilter?: string,
): Promise<{ filter: string; config: Record<string, any>; minutes: number | null }> {
  const config = { ...widgetConfig };
  const savedParts = splitFilterClauses(savedFilter);
  const parts = savedParts.filter(
    (part) => !part.startsWith('meta.assetId:') && !part.startsWith('meta.collectibleCode:') && !part.startsWith('timestamp:'),
  );

  const assets = await resolveMonitoringAssets(widgetConfig, context);
  if (assets) {
    if (assets.length === 1) parts.push(`meta.assetId:eq:${assets[0].id}`);
    else if (assets.length > 1) parts.push(inClause('meta.assetId', assets.map((asset) => asset.id)));
    else parts.push('meta.assetId:eq:__none__');
    if (config.expandByAsset && assets.length > 1 && config.seriesBy !== 'subject' && config.presentation !== 'usedFree') {
      config.multiSeries = true;
      config.series = assets.map((asset) => ({
        name: asset.name,
        field: asset.id,
        type: config.type === 'bar' ? 'bar' : config.type === 'area' ? 'area' : 'line',
      }));
    }
  } else {
    parts.push(...savedParts.filter((part) => part.startsWith('meta.assetId:')));
  }

  const codes = metricCodes(config);
  if (codes.length === 1) parts.push(`meta.collectibleCode:eq:${codes[0]}`);
  else if (codes.length > 1) parts.push(inClause('meta.collectibleCode', codes));
  else parts.push(...savedParts.filter((part) => part.startsWith('meta.collectibleCode:')));

  return {
    filter: parts.join(','),
    config,
    minutes: monitoringMinutes(config, context),
  };
}

function metricCodes(widgetConfig: Record<string, any>): string[] {
  if (widgetConfig.presentation === 'usedFree' || (widgetConfig.compareCode && widgetConfig.collectibleCode)) {
    return [widgetConfig.collectibleCode, widgetConfig.compareCode].filter((code) => typeof code === 'string' && code);
  }
  if (widgetConfig.presentation === 'latestColumns' && Array.isArray(widgetConfig.metricColumns)) {
    return widgetConfig.metricColumns
      .map((column: any) => column?.code)
      .filter((code: unknown) => typeof code === 'string' && code);
  }
  return typeof widgetConfig.collectibleCode === 'string' && widgetConfig.collectibleCode
    ? [widgetConfig.collectibleCode]
    : [];
}

function metricCodeOf(item: any): string {
  return String(item?.meta?.collectibleCode ?? item?.Meta?.collectibleCode ?? '');
}

function unitText(widgetConfig: Record<string, any>): string {
  if (widgetConfig.valueUnit === 'gib') return 'GiB';
  if (widgetConfig.valueUnit === 'mib') return 'MiB';
  if (widgetConfig.valueUnit === 'percent') return '%';
  return String(widgetConfig.yAxis?.label || '');
}

function formatMeasure(value: number): string {
  return new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 }).format(value);
}

function capacitySummary(items: any[], widgetConfig: Record<string, any>): Array<{ label: string; text: string }> {
  const usedCode = widgetConfig.collectibleCode;
  const totalCode = widgetConfig.compareCode;
  const unit = unitText(widgetConfig);
  const names = new Map<string, string>();
  if (Array.isArray(widgetConfig.series)) {
    for (const series of widgetConfig.series) {
      if (series?.field) names.set(String(series.field), String(series.name || series.field));
    }
  }
  const latest = new Map<string, { label: string; used?: number; total?: number; usedTs: number; totalTs: number }>();
  for (const item of items) {
    const code = metricCodeOf(item);
    if (usedCode && code && code !== usedCode && code !== totalCode) continue;
    const assetId = String(item.meta?.assetId ?? item.meta?.asset_id ?? '');
    const subject = String(item.meta?.subject ?? item.Meta?.subject ?? '').trim();
    const key = `${assetId}|${subject}`;
    const ts = new Date(item.timestamp ?? item.Timestamp).getTime();
    const raw = item.value ?? item.Value;
    const num = typeof raw === 'number' ? raw : parseFloat(raw);
    if (!Number.isFinite(num) || !Number.isFinite(ts)) continue;
    const subjectName = subject === '/' ? (widgetConfig.rootLabel || 'kök') : subject;
    const assetName = names.get(assetId) || '';
    const label = [names.size > 1 ? assetName : '', subjectName].filter(Boolean).join(' · ');
    const row = latest.get(key) ?? { label, usedTs: 0, totalTs: 0 };
    row.label = label;
    const isTotal = totalCode && code === totalCode;
    if (isTotal && ts >= row.totalTs) {
      row.total = num;
      row.totalTs = ts;
    } else if (!isTotal && ts >= row.usedTs) {
      row.used = num;
      row.usedTs = ts;
    }
    latest.set(key, row);
  }
  return [...latest.values()]
    .filter((row) => row.used != null)
    .sort((a, b) => a.label.localeCompare(b.label, 'tr'))
    .map((row) => ({
      label: row.label,
      text: row.total != null
        ? `${formatMeasure(row.used!)} / ${formatMeasure(row.total)} ${unit}`.trim()
        : `${formatMeasure(row.used!)} ${unit}`.trim(),
    }));
}

function usedFreeSlices(items: any[], widgetConfig: Record<string, any>): { slices: any[]; summary: Array<{ label: string; text: string }> } {
  const usedCode = widgetConfig.collectibleCode;
  const totalCode = widgetConfig.compareCode;
  const rootLabel = widgetConfig.rootLabel || 'kök';
  const usedLabel = widgetConfig.usedLabel || 'dolu';
  const freeLabel = widgetConfig.freeLabel || 'boş';
  const latest = new Map<string, { used?: number; total?: number; usedTs: number; totalTs: number }>();

  for (const item of items) {
    const subject = String(item.meta?.subject ?? item.Meta?.subject ?? '').trim() || '—';
    const code = item.meta?.collectibleCode ?? item.Meta?.collectibleCode;
    const ts = new Date(item.timestamp ?? item.Timestamp).getTime();
    const raw = item.value ?? item.Value;
    const num = typeof raw === 'number' ? raw : parseFloat(raw);
    if (!Number.isFinite(num) || !Number.isFinite(ts)) continue;
    const row = latest.get(subject) ?? { usedTs: 0, totalTs: 0 };
    if (code === usedCode && ts >= row.usedTs) {
      row.used = num;
      row.usedTs = ts;
    }
    if (code === totalCode && ts >= row.totalTs) {
      row.total = num;
      row.totalTs = ts;
    }
    latest.set(subject, row);
  }

  const subjects = [...latest.keys()].sort((a, b) => (a === '/' ? -1 : b === '/' ? 1 : a.localeCompare(b)));
  const slices: Array<{ label: string; value: number }> = [];
  const summary: Array<{ label: string; text: string }> = [];
  const unit = unitText(widgetConfig);
  for (const subject of subjects) {
    const row = latest.get(subject);
    if (!row || row.used == null) continue;
    const name = subject === '/' ? rootLabel : subject;
    const used = Math.round(row.used * 10) / 10;
    if (row.total != null && row.total >= row.used) {
      const free = Math.round((row.total - row.used) * 10) / 10;
      slices.push({ label: `${name} ${usedLabel}`, value: used });
      slices.push({ label: `${name} ${freeLabel}`, value: free });
      summary.push({ label: name, text: `${formatMeasure(used)} / ${formatMeasure(Math.round(row.total * 10) / 10)} ${unit}`.trim() });
    } else {
      slices.push({ label: name, value: used });
      summary.push({ label: name, text: `${formatMeasure(used)} ${unit}`.trim() });
    }
  }
  return { slices, summary };
}

function latestColumns(items: any[], widgetConfig: Record<string, any>): any[] {
  const columns = Array.isArray(widgetConfig.metricColumns) ? widgetConfig.metricColumns : [];
  const bySubject = new Map<string, Record<string, unknown>>();
  for (const item of items) {
    const subject = String(item.meta?.subject ?? item.Meta?.subject ?? '').trim();
    const code = item.meta?.collectibleCode ?? item.Meta?.collectibleCode;
    if (!subject || !code) continue;
    const column = columns.find((entry: any) => entry?.code === code);
    if (!column?.field) continue;
    const ts = new Date(item.timestamp ?? item.Timestamp).getTime();
    const row = bySubject.get(subject) ?? { name: subject };
    const stampKey = `__ts_${column.field}`;
    if (typeof row[stampKey] === 'number' && (row[stampKey] as number) > ts) continue;
    row[stampKey] = ts;
    const raw = item.value ?? item.Value;
    const num = typeof raw === 'number' ? raw : parseFloat(raw);
    if (column.bytes && Number.isFinite(num)) row[column.field] = num;
    else if (typeof column.decimals === 'number' && Number.isFinite(num)) row[column.field] = Number(num.toFixed(column.decimals));
    else row[column.field] = raw ?? '';
    if (column.field === 'cpu' && Number.isFinite(num)) row.__cpu = num;
    bySubject.set(subject, row);
  }
  return [...bySubject.values()]
    .sort((a, b) => Number(b.__cpu ?? 0) - Number(a.__cpu ?? 0))
    .map((row) => {
      const next = { ...row };
      for (const key of Object.keys(next)) {
        if (key.startsWith('__')) delete next[key];
      }
      return next;
    });
}

/**
 * mon_metrics verisini multi-series chart için pivotlar.
 * Girdi: [{ timestamp, value, meta: { assetId } }, ...]
 * Çıktı: [{ timestamp, [assetId1]: v1, [assetId2]: v2, ... }, ...] - timestamp'e göre sıralı
 */
function pivotMonMetricsForMultiSeries(
  items: any[],
  series: Array<{ name: string; field: string }>
): any[] {
  const assetIds = series.map((s) => s.field);
  const byTimestamp = new Map<string, Record<string, number>>();

  for (const item of items) {
    const ts = item.timestamp ?? item.Timestamp;
    const val = item.value ?? item.Value ?? 0;
    const assetId = item.meta?.assetId ?? item.meta?.asset_id ?? item.Meta?.assetId ?? item.Meta?.asset_id;

    if (ts == null || !assetId || !assetIds.includes(assetId)) continue;

    const tsKey = typeof ts === 'string' ? ts : new Date(ts).toISOString();
    if (!byTimestamp.has(tsKey)) {
      byTimestamp.set(tsKey, { timestamp: ts, ...Object.fromEntries(assetIds.map((id) => [id, null as any])) });
    }
    const row = byTimestamp.get(tsKey)!;
    row[assetId] = typeof val === 'number' ? val : parseFloat(val) || 0;
  }

  const sorted = Array.from(byTimestamp.values()).sort((a, b) => {
    const tA = new Date(a.timestamp).getTime();
    const tB = new Date(b.timestamp).getTime();
    return tA - tB;
  });

  return sorted;
}

/** mon_metrics satırlarını meta.subject kolonlarına açar. Her zaman damgası bir satırdır. */
function pivotMonMetricsBySubject(items: any[]): any[] {
  const byTimestamp = new Map<string, Record<string, number | string | null>>();

  for (const item of items) {
    const ts = item.timestamp ?? item.Timestamp;
    if (ts == null) continue;
    const subject = String(item.meta?.subject ?? item.Meta?.subject ?? '').trim() || '—';
    const raw = item.value ?? item.Value ?? 0;
    const tsKey = typeof ts === 'string' ? ts : new Date(ts).toISOString();
    if (!byTimestamp.has(tsKey)) byTimestamp.set(tsKey, { timestamp: ts });
    byTimestamp.get(tsKey)![subject] = typeof raw === 'number' ? raw : parseFloat(raw) || 0;
  }

  return Array.from(byTimestamp.values()).sort((a, b) => {
    return new Date(a.timestamp as string).getTime() - new Date(b.timestamp as string).getTime();
  });
}

/**
 * Query POST işlemi - MongoDB match ile sorgulama
 */
async function fetchWidgetDataQuery(
  dataset: string,
  config: DataSourceConfigData['query']
): Promise<WidgetDataResponse> {
  if (!config || !config.match) {
    throw new Error('Query için match objesi gereklidir');
  }

  const q = new URLSearchParams();
  if (config.skip !== undefined) q.set('skip', String(config.skip));
  if (config.limit !== undefined) q.set('limit', String(config.limit));
  if (config.sort) q.set('sort', config.sort);
  if (config.fields) q.set('fields', config.fields);
  if (config.expand !== undefined) q.set('expand', String(config.expand));
  if (config.deep !== undefined) q.set('deep', String(config.deep));
  if (config.showHistory !== undefined) q.set('showHistory', String(config.showHistory));

  const url = `/api/v1/data/${dataset}/query${q.toString() ? `?${q.toString()}` : ''}`;
  const body = {
    match: config.match,
  };

  const data = await fetchFromDataGateway(url, 'POST', body);

  return {
    data: Array.isArray(data) ? data : [data],
  };
}

/**
 * Aggregate POST işlemi - MongoDB aggregation pipeline
 */
async function fetchWidgetDataAggregate(
  dataset: string,
  config: DataSourceConfigData['aggregate']
): Promise<WidgetDataResponse> {
  if (!config || !config.pipeline || !Array.isArray(config.pipeline)) {
    throw new Error('Aggregate için pipeline array gereklidir');
  }

  const url = `/api/v1/data/${dataset}/aggregate`;
  const body = {
    pipeline: config.pipeline,
  };

  const data = await fetchFromDataGateway(url, 'POST', body);

  return {
    data: Array.isArray(data) ? data : [data],
  };
}

/**
 * Predefined Query POST işlemi - Dataset'teki öntanımlı sorgu
 */
async function fetchWidgetDataPredefined(
  dataset: string,
  queryName: string,
  parameters: Record<string, any>,
  mapping?: DataSourceConfigData['mapping'],
): Promise<WidgetDataResponse> {
  if (!queryName) {
    throw new Error('Predefined query için queryName gereklidir');
  }

  const url = `/api/v1/data/${dataset}/queries/${encodeURIComponent(queryName)}`;
  const data = await fetchFromDataGateway(url, 'POST', parameters);

  if (Array.isArray(data)) {
    return { data, total: data.length };
  }
  if (data && typeof data === 'object') {
    const obj = data as Record<string, unknown>;
    const rowsKey = mapping?.items ?? 'items';
    const totalKey = mapping?.total ?? 'total';
    if (Array.isArray(obj[rowsKey])) {
      return {
        data: obj[rowsKey] as unknown[],
        total: typeof obj[totalKey] === 'number' ? (obj[totalKey] as number) : (obj[rowsKey] as unknown[]).length,
      };
    }
    if (Array.isArray(obj.items)) {
      return {
        data: obj.items as unknown[],
        total: typeof obj.total === 'number' ? (obj.total as number) : (obj.items as unknown[]).length,
      };
    }
    const valueKey = mapping?.value ?? 'total';
    const statValue = obj[valueKey] ?? obj.total ?? obj.count;
    if (statValue != null) {
      return { data: [{ value: statValue, total: statValue }], total: 1 };
    }
  }

  return {
    data: Array.isArray(data) ? data : [data],
  };
}

/**
 * Widget verisini mapping'e göre dönüştürür (opsiyonel)
 * @param response API response
 * @param mapping Mapping yapılandırması
 * @returns Dönüştürülmüş veri
 */
export function mapWidgetData(response: WidgetDataResponse, mapping?: DataSourceConfigData['mapping']): any {
  if (!mapping) {
    return response.data;
  }

  // Mapping varsa, response'dan ilgili alanları çıkar
  const mapped: any = {};

  if (mapping.items) {
    mapped.items = getNestedValue(response, mapping.items);
  }

  if (mapping.total) {
    mapped.total = getNestedValue(response, mapping.total);
  }

  // Diğer mapping alanları
  Object.keys(mapping).forEach((key) => {
    if (key !== 'items' && key !== 'total') {
      mapped[key] = getNestedValue(response, mapping[key]);
    }
  });

  return mapped.items !== undefined ? mapped : response.data;
}

/**
 * Nested object'ten değer çıkarır (örn: "data.items" -> response.data.items)
 */
function getNestedValue(obj: any, path: string): any {
  if (!path) return undefined;

  const keys = path.split('.');
  let value = obj;

  for (const key of keys) {
    if (value === null || value === undefined) {
      return undefined;
    }
    value = value[key];
  }

  return value;
}
