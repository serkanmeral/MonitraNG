/** Automated Form — liste yüzeyi (tablo | kart) ve isteğe bağlı rapor runner. */

export type AfListViewMode = 'default' | 'report';
export type AfListPresentation = 'table' | 'cards' | 'board';

export interface AfBoardConfig {
  groupField: string;
  titleField: string;
  amountField?: string | null;
  subtitleField?: string | null;
}

export interface AfCardVirtualField {
  name: string;
  title: string;
  emptyText?: string;
  suffix?: string;
}

export interface AfCardChildList {
  field: string;
  title: string;
  labelField: string;
  chipField?: string | null;
  colorField?: string | null;
  amountField?: string | null;
  idField: string;
  viewPath?: string | null;
  emptyText?: string | null;
}

export interface AfCardTemplate {
  imageField?: string | null;
  titleFields: string[];
  lineFields: string[];
  cornerField?: string | null;
  virtualFields?: AfCardVirtualField[];
  childList?: AfCardChildList | null;
}

export interface AfListViewConfig {
  mode: AfListViewMode;
  /** mode=report iken rapor logical id (örn. rpt_zimmet_urun_gruplari). */
  reportId?: string | null;
  /** mode=default iken satırların basıldığı yüzey. */
  presentation?: AfListPresentation;
  /** Kart yüzeyinin alan yerleşimi. Boş alanlar görünür sütunlardan tamamlanır. */
  card?: AfCardTemplate | null;
  /** presentation=board iken seçim alanına göre kolonlar. */
  board?: AfBoardConfig | null;
}

function normalizeVirtualFields(raw: unknown): AfCardVirtualField[] {
  if (!Array.isArray(raw)) return [];
  const fields: AfCardVirtualField[] = [];
  const seen = new Set<string>();
  for (const item of raw) {
    if (!item || typeof item !== 'object') continue;
    const row = item as Record<string, unknown>;
    const name = typeof row.name === 'string' ? row.name.trim() : '';
    const title = typeof row.title === 'string' ? row.title.trim() : '';
    if (!name || !title || seen.has(name)) continue;
    seen.add(name);
    const emptyText = typeof row.emptyText === 'string' ? row.emptyText : undefined;
    const suffix = typeof row.suffix === 'string' ? row.suffix : undefined;
    fields.push({ name, title, emptyText, suffix });
  }
  return fields;
}

export function emptyAfCardTemplate(): AfCardTemplate {
  return {
    imageField: null,
    titleFields: [],
    lineFields: [],
    cornerField: null,
    virtualFields: [],
  };
}

function normalizeChildList(raw: unknown): AfCardChildList | null {
  if (!raw || typeof raw !== 'object') return null;
  const row = raw as Record<string, unknown>;
  const field = typeof row.field === 'string' ? row.field.trim() : '';
  const title = typeof row.title === 'string' ? row.title.trim() : '';
  const labelField = typeof row.labelField === 'string' ? row.labelField.trim() : '';
  const idField = typeof row.idField === 'string' ? row.idField.trim() : '';
  if (!field || !title || !labelField || !idField) return null;
  const text = (value: unknown) => (typeof value === 'string' && value.trim() ? value.trim() : null);
  return {
    field,
    title,
    labelField,
    chipField: text(row.chipField),
    colorField: text(row.colorField),
    amountField: text(row.amountField),
    idField,
    viewPath: text(row.viewPath),
    emptyText: text(row.emptyText),
  };
}

function uniqueFieldNames(raw: unknown): string[] {
  if (!Array.isArray(raw)) return [];
  const seen = new Set<string>();
  const names: string[] = [];
  for (const item of raw) {
    const name = typeof item === 'string' ? item.trim() : '';
    if (!name || seen.has(name)) continue;
    seen.add(name);
    names.push(name);
  }
  return names;
}

export function normalizeAfCardTemplate(raw: unknown): AfCardTemplate {
  if (!raw || typeof raw !== 'object') return emptyAfCardTemplate();
  const card = raw as Record<string, unknown>;
  const imageField = typeof card.imageField === 'string' ? card.imageField.trim() : '';
  const cornerField = typeof card.cornerField === 'string' ? card.cornerField.trim() : '';
  return {
    imageField: imageField || null,
    titleFields: uniqueFieldNames(card.titleFields),
    lineFields: uniqueFieldNames(card.lineFields),
    cornerField: cornerField || null,
    virtualFields: normalizeVirtualFields(card.virtualFields),
    childList: normalizeChildList(card.childList),
  };
}

export function normalizeAfBoard(raw: unknown): AfBoardConfig | null {
  if (!raw || typeof raw !== 'object') return null;
  const row = raw as Record<string, unknown>;
  const groupField = typeof row.groupField === 'string' ? row.groupField.trim() : '';
  const titleField = typeof row.titleField === 'string' ? row.titleField.trim() : '';
  if (!groupField || !titleField) return null;
  const amountField = typeof row.amountField === 'string' ? row.amountField.trim() : '';
  const subtitleField = typeof row.subtitleField === 'string' ? row.subtitleField.trim() : '';
  return {
    groupField,
    titleField,
    amountField: amountField || null,
    subtitleField: subtitleField || null,
  };
}

export function normalizeAfListView(
  raw?: Partial<AfListViewConfig> | null
): AfListViewConfig {
  const mode: AfListViewMode = raw?.mode === 'report' ? 'report' : 'default';
  const reportId =
    typeof raw?.reportId === 'string' && raw.reportId.trim() ? raw.reportId.trim() : null;
  const board = normalizeAfBoard(raw?.board);
  let presentation: AfListPresentation = 'table';
  if (raw?.presentation === 'cards') presentation = 'cards';
  if (raw?.presentation === 'board' && board) presentation = 'board';
  return {
    mode,
    reportId,
    presentation: mode === 'default' ? presentation : 'table',
    card: mode === 'default' ? normalizeAfCardTemplate(raw?.card) : emptyAfCardTemplate(),
    board: mode === 'default' ? board : null,
  };
}

/** Rapor listesi kullanılacak mı? (mode=report ve reportId dolu). */
export function isAfReportListView(listConfig?: {
  listView?: Partial<AfListViewConfig> | null;
} | null): boolean {
  const view = normalizeAfListView(listConfig?.listView);
  return view.mode === 'report' && Boolean(view.reportId);
}

export function afListViewReportId(listConfig?: {
  listView?: Partial<AfListViewConfig> | null;
} | null): string | null {
  const view = normalizeAfListView(listConfig?.listView);
  if (view.mode !== 'report') return null;
  return view.reportId ?? null;
}

export function afListPresentation(listConfig?: {
  listView?: Partial<AfListViewConfig> | null;
} | null): AfListPresentation {
  return normalizeAfListView(listConfig?.listView).presentation ?? 'table';
}

/**
 * Kart yuvalarını görünür sütunlara indirger.
 * Başlık boşsa ilk uygun sütun başlık olur.
 * Satırlar boşsa başlık, köşe ve görsel dışında kalan sütunlar satır olur.
 */
export function resolveAfCardSlots(
  template: AfCardTemplate | null | undefined,
  visibleFields: string[]
): AfCardTemplate {
  const card = normalizeAfCardTemplate(template);
  const allowed = new Set(visibleFields);
  for (const field of card.virtualFields || []) allowed.add(field.name);
  const keep = (names: string[]) => names.filter((name) => allowed.has(name));

  let imageField = card.imageField || null;
  let cornerField = card.cornerField && allowed.has(card.cornerField) ? card.cornerField : null;
  let titleFields = keep(card.titleFields);
  let lineFields = keep(card.lineFields);

  if (imageField) {
    titleFields = titleFields.filter((name) => name !== imageField);
    lineFields = lineFields.filter((name) => name !== imageField);
    if (cornerField === imageField) cornerField = null;
  }
  if (cornerField) {
    titleFields = titleFields.filter((name) => name !== cornerField);
    lineFields = lineFields.filter((name) => name !== cornerField);
  }
  lineFields = lineFields.filter((name) => !titleFields.includes(name));

  if (titleFields.length === 0) {
    const first = visibleFields.find((name) => name !== imageField && name !== cornerField);
    if (first) titleFields = [first];
  }

  const savedLines = keep(card.lineFields).length > 0;
  if (!savedLines) {
    const used = new Set<string>([
      ...titleFields,
      ...(cornerField ? [cornerField] : []),
      ...(imageField ? [imageField] : []),
    ]);
    lineFields = visibleFields.filter((name) => !used.has(name));
  }

  return {
    imageField,
    titleFields,
    lineFields,
    cornerField,
    virtualFields: card.virtualFields || [],
    childList: card.childList || null,
  };
}
