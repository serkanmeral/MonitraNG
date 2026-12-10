import { ref } from 'vue';
import { ocListDatasetPage } from '@/services/operationCoreService';

export type AfRelationPickerConfig = {
  dataset: string;
  valueField: string;
  labelField: string;
  pageSize?: number;
  filter?: string | null;
  excludeId?: string | null;
  /** Başlık bu alanlardan birleşir. İlişki nesnesinde ad okunur. */
  labelFields?: string[];
  /** Açılır satırın alt metni. Boşsa "Seri no yok". */
  subtitleField?: string;
  /** Her satırda gösterilen kısa kod. */
  codeField?: string;
};

export type AfRelationPickerItem = {
  title: string;
  value: string;
  /** İnsan okur kod (ör. DEP-ANA). Kimlik burada durmaz. */
  code?: string;
  subtitle?: string;
  /** Aynı addan birden fazla satır varken kod etiketi gösterilir. */
  showCode?: boolean;
};

const CODE_FIELDS = ['kod', 'code'] as const;

function readRecordCode(
  row: Record<string, unknown>,
  labelField: string,
  valueField: string,
): string | undefined {
  for (const key of CODE_FIELDS) {
    if (key === labelField || key === valueField) continue;
    const raw = row[key];
    if (typeof raw !== 'string') continue;
    const text = raw.trim();
    if (!text || /^[a-f0-9]{24}$/i.test(text)) continue;
    return text;
  }
  return undefined;
}

function markDuplicateCodes(items: AfRelationPickerItem[]): AfRelationPickerItem[] {
  const counts = new Map<string, number>();
  for (const item of items) {
    const key = item.title.trim().toLocaleLowerCase('tr-TR');
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }
  return items.map((item) => {
    const key = item.title.trim().toLocaleLowerCase('tr-TR');
    const duplicate = (counts.get(key) ?? 0) > 1;
    const showCode = item.showCode || (duplicate && !!item.code && item.code !== item.title);
    return { ...item, showCode };
  });
}

function readPart(row: Record<string, unknown>, field: string): string {
  const raw = row[field];
  if (typeof raw === 'string') return raw.trim();
  if (raw && typeof raw === 'object' && !Array.isArray(raw)) {
    const record = raw as Record<string, unknown>;
    for (const key of ['ad', 'name', 'unvan', 'title', 'label']) {
      if (typeof record[key] === 'string' && record[key].trim()) return record[key].trim();
    }
  }
  return '';
}

/**
 * Automated Forms relation autocomplete — debounced search, server paging, seçili etiket önbelleği.
 */
export function useAfRelationPicker(getConfig: () => AfRelationPickerConfig) {
  const items = ref<AfRelationPickerItem[]>([]);
  const loading = ref(false);
  const labelCache = ref<Record<string, string>>({});

  let searchDebounceTimer: ReturnType<typeof setTimeout> | null = null;
  let fetchGeneration = 0;

  function mapRows(rows: unknown[]): AfRelationPickerItem[] {
    const cfg = getConfig();
    const excludeId = cfg.excludeId?.trim();
    const mapped: AfRelationPickerItem[] = [];

    for (const row of rows) {
      if (!row || typeof row !== 'object') continue;
      const o = row as Record<string, unknown>;
      const value = String(o[cfg.valueField] ?? o.__dataId ?? o.dataId ?? '').trim();
      if (!value || (excludeId && value === excludeId)) continue;

      const labelFields = (cfg.labelFields ?? []).map((field) => field.trim()).filter(Boolean);
      const parts = labelFields.map((field) => readPart(o, field)).filter(Boolean);
      const coded = cfg.codeField ? readPart(o, cfg.codeField) : '';
      const title = parts.join(' ') || String(o[cfg.labelField] ?? '').trim() || coded || value;
      const code = coded || readRecordCode(o, cfg.labelField, cfg.valueField);
      const subtitle = cfg.subtitleField
        ? (readPart(o, cfg.subtitleField) || 'Seri no yok')
        : undefined;

      mapped.push({
        title,
        value,
        code,
        subtitle,
        showCode: !!cfg.codeField && !!code && code !== title,
      });
      labelCache.value = { ...labelCache.value, [value]: title };
    }

    return mapped;
  }

  async function fetchPage(search = '') {
    if (import.meta.server) return;

    const cfg = getConfig();
    const dataset = cfg.dataset?.trim();
    if (!dataset) {
      items.value = [];
      return;
    }

    const generation = ++fetchGeneration;
    loading.value = true;
    try {
      const result = await ocListDatasetPage(dataset, {
        skip: 0,
        limit: cfg.pageSize ?? 25,
        filter: cfg.filter ?? undefined,
        search: search.trim() || undefined,
      });

      if (generation !== fetchGeneration) return;
      const mapped = mapRows(result.items);
      const term = search.trim();
      const codeField = cfg.codeField?.trim();
      if (term && codeField && !term.includes(',') && !term.includes(':')) {
        const extraFilter = [cfg.filter?.trim(), `${codeField}:contains:${term}`].filter(Boolean).join(',');
        try {
          const extra = await ocListDatasetPage(dataset, {
            skip: 0,
            limit: cfg.pageSize ?? 25,
            filter: extraFilter,
            expand: true,
          });
          if (generation !== fetchGeneration) return;
          const seen = new Set(mapped.map((item) => item.value));
          for (const item of mapRows(extra.items)) {
            if (!seen.has(item.value)) mapped.push(item);
          }
        } catch {
          // The text search result still stands.
        }
      }
      items.value = markDuplicateCodes(mapped);
    } catch {
      if (generation !== fetchGeneration) return;
      items.value = [];
    } finally {
      if (generation === fetchGeneration) {
        loading.value = false;
      }
    }
  }

  async function ensureSelectedLabel(id: string | null | undefined) {
    const value = id?.trim();
    if (!value || import.meta.server || labelCache.value[value]) return;

    const cfg = getConfig();
    const dataset = cfg.dataset?.trim();
    if (!dataset) return;

    try {
      const result = await ocListDatasetPage(dataset, {
        limit: 1,
        filter: `${cfg.valueField}:eq:${value}`,
      });
      const mapped = mapRows(result.items);
      if (mapped.length) {
        labelCache.value = { ...labelCache.value, [value]: mapped[0].title };
        const exists = items.value.some((item) => item.value === value);
        const next = exists ? items.value : [mapped[0], ...items.value];
        items.value = markDuplicateCodes(next);
      }
    } catch {
      // ignore — seçili değer etiketi yüklenemezse ham id gösterilir
    }
  }

  function onSearchUpdate(query: string) {
    if (searchDebounceTimer) clearTimeout(searchDebounceTimer);
    searchDebounceTimer = setTimeout(() => {
      void fetchPage(query);
    }, 300);
  }

  return {
    items,
    loading,
    labelCache,
    fetchPage,
    onSearchUpdate,
    ensureSelectedLabel,
  };
}
