import { fetchFromDataGateway, fetchFromMngKeeper } from '@/services/apiService';
import { diCreateFileResource, diCreateFolder, diGetById, diGetChildren, diGetTreeChildren } from '@/services/documentIntelligenceService';
import { useAuthStore } from '@/stores/auth';
import { userHasManagerRole } from '@/utils/authRoles';

export type GrcRow = Record<string, unknown>;

export function grcRows(payload: unknown): GrcRow[] {
  if (Array.isArray(payload)) return payload as GrcRow[];
  if (payload && typeof payload === 'object') {
    const row = payload as GrcRow;
    for (const key of ['data', 'items', 'results']) {
      if (Array.isArray(row[key])) return row[key] as GrcRow[];
    }
  }
  return [];
}

export function grcId(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (value && typeof value === 'object') {
    const row = value as GrcRow;
    return String(row.__dataId || row.dataId || row.id || row.userId || '').trim();
  }
  return '';
}

const GRC_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const GRC_MONGO_ID_PATTERN = /^[0-9a-f]{24}$/i;

export function grcLooksLikeId(value: unknown): boolean {
  const text = String(value || '').trim();
  return GRC_ID_PATTERN.test(text) || GRC_MONGO_ID_PATTERN.test(text);
}

export function grcText(value: unknown): string {
  if (value == null) return '';
  if (typeof value === 'number' || typeof value === 'boolean') return String(value);
  if (typeof value === 'string') {
    const text = value.trim();
    return grcLooksLikeId(text) ? '' : text;
  }
  if (typeof value === 'object') {
    const row = value as GrcRow;
    const text = String(row.ad || row.ozet || row.tanim || row.name || row.username || row.kod || '').trim();
    return grcLooksLikeId(text) ? '' : text;
  }
  return '';
}

export function grcPersonName(value: unknown): string {
  if (!value) return '—';
  if (typeof value === 'string') return grcLooksLikeId(value) ? '—' : value;
  const row = value as GrcRow;
  const name = [row.firstName, row.lastName].filter(Boolean).join(' ').trim();
  const fallback = String(row.username || row.name || '').trim();
  if (name) return name;
  if (fallback && !grcLooksLikeId(fallback)) return fallback;
  return '—';
}

export function grcKabulLabel(value: unknown): string {
  const kod = String(value || 'yok').trim();
  if (kod === 'yok') return 'Yok';
  if (kod === 'talep') return 'Talep';
  if (kod === 'kabul') return 'Kabul';
  if (kod === 'red') return 'Red';
  return kod || '—';
}

export function grcDurumLabel(value: unknown): string {
  const kod = String(value || '').trim();
  if (kod === 'taslak') return 'Taslak';
  if (kod === 'yayinda') return 'Yayında';
  if (kod === 'arsiv') return 'Arşiv';
  if (kod === 'aktif') return 'Aktif';
  if (kod === 'kapali' || kod === 'kapalı') return 'Kapalı';
  if (kod === 'acik' || kod === 'açık') return 'Açık';
  return kod || '—';
}

export function grcSeviyeLabel(value: unknown): string {
  const kod = String(value || '').trim();
  if (kod === 'birinci') return 'Birinci seviye';
  if (kod === 'ikinci') return 'İkinci seviye';
  return kod || '—';
}

export function grcNormalizeName(value: unknown): string {
  return String(value || '').trim().replace(/\s+/g, ' ').toLocaleLowerCase('tr');
}

export function grcKontrolLabel(row: GrcRow): string {
  return `${row.kod || ''} ${row.ad || ''}`.trim();
}

export function grcFindSameKontrol(
  controls: GrcRow[],
  processId: string,
  name: string,
  exceptId = '',
): GrcRow | undefined {
  const key = grcNormalizeName(name);
  if (!key || !processId) return undefined;
  return controls.find((row) => {
    if (exceptId && grcId(row) === exceptId) return false;
    if (grcId(row.surecId) !== processId) return false;
    return grcNormalizeName(row.ad) === key
      || grcNormalizeName(row.kod) === key
      || grcNormalizeName(grcKontrolLabel(row)) === key;
  });
}

function relationIds(value: unknown): string[] {
  if (Array.isArray(value)) return value.map((item) => grcId(item)).filter(Boolean);
  const id = grcId(value);
  return id ? [id] : [];
}

export function grcDescendantIds(processes: GrcRow[], processId: string): Set<string> {
  const children = new Map<string, string[]>();
  for (const row of processes) {
    const id = grcId(row);
    const parentId = grcId(row.ustSurecId);
    if (!id || !parentId) continue;
    const list = children.get(parentId) || [];
    list.push(id);
    children.set(parentId, list);
  }
  const found = new Set<string>();
  const stack = [...(children.get(processId) || [])];
  while (stack.length) {
    const current = stack.pop() || '';
    if (!current || found.has(current)) continue;
    found.add(current);
    stack.push(...(children.get(current) || []));
  }
  return found;
}

export function grcWouldCycleParent(processes: GrcRow[], processId: string, parentId: string): boolean {
  if (!processId || !parentId) return false;
  if (processId === parentId) return true;
  return grcDescendantIds(processes, processId).has(parentId);
}

export function grcParentProcessOptions(processes: GrcRow[], processId: string): GrcRow[] {
  const blocked = processId ? grcDescendantIds(processes, processId) : new Set<string>();
  if (processId) blocked.add(processId);
  return processes.filter((row) => {
    const id = grcId(row);
    return Boolean(id) && !blocked.has(id);
  });
}

function drawingNodes(cizimJson: unknown): GrcRow[] {
  try {
    const parsed = typeof cizimJson === 'string' ? JSON.parse(cizimJson || '{}') : cizimJson;
    const nodes = parsed && typeof parsed === 'object' && Array.isArray((parsed as GrcRow).nodes)
      ? ((parsed as GrcRow).nodes as unknown[])
      : [];
    return nodes.filter((node): node is GrcRow => Boolean(node) && typeof node === 'object');
  } catch {
    return [];
  }
}

function drawingUsesControl(cizimJson: unknown, controlId: string): boolean {
  return drawingNodes(cizimJson).some((node) => grcId(node.kontrolId) === controlId);
}

function drawingUsesFinding(cizimJson: unknown, findingId: string): boolean {
  return drawingNodes(cizimJson).some((node) => grcId(node.bulguId) === findingId);
}

async function safeList(dataset: string): Promise<GrcRow[]> {
  try {
    return await grcList(dataset, 'skip=0&limit=500&expand=false');
  } catch {
    return [];
  }
}

export async function grcProcessDeleteBlock(processId: string): Promise<string> {
  if (!processId) return 'Süreç kimliği yok.';
  const [processes, controls, icFindings, idFindings, risks, activities, drawings] = await Promise.all([
    safeList('grc_surecler'),
    safeList('grc_kontroller'),
    safeList('grc_ic_bulgular'),
    safeList('grc_id_bulgular'),
    safeList('grc_riskler'),
    safeList('grc_kvkk_faaliyetler'),
    safeList('grc_surec_cizimleri'),
  ]);
  const children = processes.filter((row) => grcId(row.ustSurecId) === processId);
  if (children.length) return `Bu sürecin ${children.length} alt süreci var. Önce alt süreçleri taşıyın veya silin.`;
  const linkedControls = controls.filter((row) => grcId(row.surecId) === processId);
  if (linkedControls.length) return `Bu sürece bağlı ${linkedControls.length} kontrol var. Önce kontrolleri taşıyın veya silin.`;
  const linkedIc = icFindings.filter((row) => grcId(row.surecId) === processId);
  if (linkedIc.length) return `Bu sürece bağlı ${linkedIc.length} iç kontrol bulgusu var. Önce bağları kaldırın.`;
  const linkedId = idFindings.filter((row) => grcId(row.surecId) === processId);
  if (linkedId.length) return `Bu sürece bağlı ${linkedId.length} iç denetim bulgusu var. Önce bağları kaldırın.`;
  const linkedRisks = risks.filter((row) => grcId(row.surecId) === processId);
  if (linkedRisks.length) return `Bu sürece bağlı ${linkedRisks.length} risk var. Önce bağları kaldırın.`;
  const linkedKvkk = activities.filter((row) => grcId(row.surecId) === processId);
  if (linkedKvkk.length) return `Bu sürece bağlı ${linkedKvkk.length} KVKK faaliyeti var. Önce bağları kaldırın.`;
  const linkedDrawings = drawings.filter((row) => grcId(row.surecId) === processId);
  if (linkedDrawings.length) return `Bu sürecin ${linkedDrawings.length} akış çizimi var. Önce çizimleri silin.`;
  const affected = processes.filter((row) => relationIds(row.etkilenenSurecIds).includes(processId));
  if (affected.length) return `Bu süreç ${affected.length} kayıtta etkilenen süreç olarak duruyor. Önce bağları kaldırın.`;
  return '';
}

export async function grcControlDeleteBlock(controlId: string): Promise<string> {
  if (!controlId) return 'Kontrol kimliği yok.';
  const [icFindings, idFindings, risks, drawings] = await Promise.all([
    safeList('grc_ic_bulgular'),
    safeList('grc_id_bulgular'),
    safeList('grc_riskler'),
    safeList('grc_surec_cizimleri'),
  ]);
  const linkedIc = icFindings.filter((row) => grcId(row.kontrolId) === controlId);
  if (linkedIc.length) return `Bu kontrole bağlı ${linkedIc.length} iç kontrol bulgusu var. Önce bağları kaldırın.`;
  const linkedId = idFindings.filter((row) => grcId(row.kontrolId) === controlId);
  if (linkedId.length) return `Bu kontrole bağlı ${linkedId.length} iç denetim bulgusu var. Önce bağları kaldırın.`;
  const linkedRisks = risks.filter((row) => relationIds(row.kontrolIds).includes(controlId));
  if (linkedRisks.length) return `Bu kontrol ${linkedRisks.length} risk kaydında duruyor. Önce bağları kaldırın.`;
  const linkedDrawings = drawings.filter((row) => drawingUsesControl(row.cizimJson, controlId));
  if (linkedDrawings.length) return `Bu kontrol ${linkedDrawings.length} akış çiziminde duruyor. Önce kutudan çıkarın.`;
  return '';
}

export async function grcDeleteKontrolKaydi(controlId: string): Promise<void> {
  const block = await grcControlDeleteBlock(controlId);
  if (block) throw new Error(block);
  const lists = await safeList('grc_kontrol_listeleri');
  for (const row of lists.filter((item) => grcId(item.kontrolId) === controlId)) {
    const id = grcId(row);
    if (id) await grcDelete('grc_kontrol_listeleri', id);
  }
  await grcDelete('grc_kontroller', controlId);
}

async function findingActions(dataset: string, findingId: string): Promise<GrcRow[]> {
  try {
    return await grcList(dataset, `skip=0&limit=200&expand=false&filter=${encodeURIComponent(`bulguId:eq:${findingId}`)}`);
  } catch {
    return [];
  }
}

export async function grcFindingDeleteBlock(findingId: string, kind: 'ic' | 'id'): Promise<string> {
  if (!findingId) return 'Bulgu kimliği yok.';
  const actionDataset = kind === 'ic' ? 'grc_ic_aksiyonlar' : 'grc_id_aksiyonlar';
  const [actions, drawings] = await Promise.all([
    findingActions(actionDataset, findingId),
    safeList('grc_surec_cizimleri'),
  ]);
  if (actions.length) return `Bu bulguda ${actions.length} aksiyon var. Önce aksiyonları kaldırın.`;
  const linkedDrawings = drawings.filter((row) => drawingUsesFinding(row.cizimJson, findingId));
  if (linkedDrawings.length) return `Bu bulgu ${linkedDrawings.length} akış çiziminde duruyor. Önce kutudan çıkarın.`;
  return '';
}

export async function grcDeleteIcBulgu(findingId: string): Promise<void> {
  const block = await grcFindingDeleteBlock(findingId, 'ic');
  if (block) throw new Error(block);
  await grcDelete('grc_ic_bulgular', findingId);
}

export async function grcDeleteIdBulgu(findingId: string): Promise<void> {
  const block = await grcFindingDeleteBlock(findingId, 'id');
  if (block) throw new Error(block);
  await grcDelete('grc_id_bulgular', findingId);
}

export function grcHistoryWhen(item: GrcRow): string {
  const raw = String(item.timestamp || item.changedAt || item.updatedAt || item.createdAt || '').trim();
  if (!raw) return 'Zaman yok';
  const date = new Date(raw);
  if (Number.isNaN(date.getTime())) return raw;
  return date.toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
}

export function grcHistoryWho(item: GrcRow): string {
  const named = String(item.userName || item.username || item.changedByName || '').trim();
  if (named && !grcLooksLikeId(named)) return named;
  const name = grcPersonName(item.changedBy || item.userId || item.updatedBy || item.createdBy || item.user);
  return name === '—' ? '' : name;
}

export function grcHistoryOp(item: GrcRow): string {
  const op = String(item.operation || item.action || '').trim().toLocaleLowerCase('tr');
  if (op === 'create') return 'Oluşturma';
  if (op === 'update') return 'Güncelleme';
  if (op === 'delete') return 'Silme';
  return op || 'Kayıt';
}

export function grcEvidenceHref(id: string): string {
  return `/apps/document-intelligence/r/${encodeURIComponent(id)}`;
}

export function grcActionEvidenceIds(row: GrcRow): string[] {
  if (!Array.isArray(row.kanitIds)) return [];
  return row.kanitIds.map((item) => String(item || '').trim()).filter(Boolean);
}

export function grcCanDeleteAksiyon(): boolean {
  return grcCanDeleteBulgu();
}

export function grcActionIsTalep(row: GrcRow, talepId: string): boolean {
  if (talepId && grcId(row.durumId) === talepId) return true;
  const text = grcText(row.durumId).toLocaleLowerCase('tr');
  return text.includes('kapanış') || text.includes('kapanis') || text.includes('talep');
}

export function grcActionIsOpen(row: GrcRow, closedId: string, talepId: string): boolean {
  return !grcActionClosed(row, closedId) && !grcActionIsTalep(row, talepId);
}

export function grcActionDeleteBlock(row: GrcRow, closedId: string, talepId: string): string {
  if (grcActionClosed(row, closedId)) return 'Kapalı aksiyon silinmez.';
  if (grcActionIsTalep(row, talepId)) return 'Kapanış talebindeki aksiyon silinmez.';
  if (grcActionEvidenceIds(row).length) return 'Kanıtlı aksiyon silinmez.';
  return '';
}

export function grcCanRequestClose(row: GrcRow, allowUnassigned = grcCanManage()): boolean {
  const sorumlu = grcId(row.sorumluId);
  const me = grcCurrentPersonId();
  if (sorumlu) return Boolean(me) && sorumlu === me;
  return allowUnassigned;
}

export function grcEvidenceLabel(id: string, titles: Record<string, string>): string {
  return titles[id] || 'Kanıt';
}

export async function grcEvidenceTitles(ids: string[]): Promise<Record<string, string>> {
  const unique = [...new Set(ids.map((item) => String(item || '').trim()).filter(Boolean))];
  const out: Record<string, string> = {};
  await Promise.all(unique.map(async (id) => {
    try {
      const resource = await diGetById(id);
      out[id] = String(resource.title || resource.name || '').trim() || 'Kanıt';
    } catch {
      out[id] = 'Kanıt';
    }
  }));
  return out;
}

export async function grcDeleteIcAksiyon(actionId: string, findingId: string, closedId: string, talepId: string): Promise<void> {
  const row = await grcGet('grc_ic_aksiyonlar', actionId, false);
  const block = grcActionDeleteBlock(row, closedId, talepId);
  if (block) throw new Error(block);
  await grcDelete('grc_ic_aksiyonlar', actionId);
  await grcRecomputeFinding(findingId);
}

export async function grcDeleteIdAksiyon(actionId: string, findingId: string, closedId: string, talepId: string, recompute: (id: string) => Promise<void>): Promise<void> {
  const row = await grcGet('grc_id_aksiyonlar', actionId, false);
  const block = grcActionDeleteBlock(row, closedId, talepId);
  if (block) throw new Error(block);
  await grcDelete('grc_id_aksiyonlar', actionId);
  await recompute(findingId);
}

export function grcTone(label: unknown): string {
  const text = String(label || '').toLocaleLowerCase('tr');
  if (!text || text === '—') return 'secondary';
  if (text.includes('kritik') || text.includes('yüksek') || text.includes('red')) return 'error';
  if (text.includes('gecik') || text.includes('orta') || text.includes('talep') || text.includes('taslak') || text.includes('kısmen') || text.includes('kismen')) return 'warning';
  if (text.includes('kapalı') || text.includes('kapali') || text.includes('düşük') || text.includes('dusuk') || text.includes('kabul') || text.includes('yayın') || text.includes('yayin') || text.includes('aktif')) return 'success';
  if (text.includes('açık') || text.includes('acik')) return 'info';
  return 'secondary';
}

export function grcDay(value: unknown): string {
  if (typeof value !== 'string' || !value) return '';
  return value.slice(0, 10);
}

export function grcToday(): string {
  return new Date().toISOString().slice(0, 10);
}

export function grcDelayDays(due: unknown, closed: boolean): number {
  const day = grcDay(due);
  if (!day || closed) return 0;
  const diff = Math.floor((Date.parse(grcToday()) - Date.parse(day)) / 86400000);
  return diff > 0 ? diff : 0;
}

export function grcHasDelayOverride(action: GrcRow): boolean {
  if (action.gecikmeGun === null || action.gecikmeGun === undefined || action.gecikmeGun === '') return false;
  return Number.isFinite(Number(action.gecikmeGun));
}

export function grcActionDelayDays(action: GrcRow, due: unknown, closed: boolean): number {
  if (closed) return 0;
  if (grcHasDelayOverride(action)) {
    const days = Math.floor(Number(action.gecikmeGun));
    return days > 0 ? days : 0;
  }
  if (String(action.gecikmeGerekce || '').trim()) return 0;
  return grcDelayDays(due, false);
}

export async function grcList(dataset: string, query = 'skip=0&limit=500&expand=true'): Promise<GrcRow[]> {
  return grcRows(await fetchFromDataGateway(`/api/v1/data/${dataset}?${query}`, 'GET'));
}

function grcOne(payload: unknown): GrcRow {
  if (Array.isArray(payload)) return (payload[0] && typeof payload[0] === 'object' ? payload[0] : {}) as GrcRow;
  if (payload && typeof payload === 'object') {
    const row = payload as GrcRow;
    for (const key of ['data', 'items', 'results']) {
      if (Array.isArray(row[key])) return ((row[key] as GrcRow[])[0] || {}) as GrcRow;
    }
    return row;
  }
  return {};
}

export async function grcGet(dataset: string, id: string, history = false): Promise<GrcRow> {
  const extra = history ? '&showHistory=true' : '';
  const payload = await fetchFromDataGateway(`/api/v1/data/${dataset}/${encodeURIComponent(id)}?expand=true${extra}`, 'GET');
  return grcOne(payload);
}

export async function grcCreate(dataset: string, body: GrcRow): Promise<GrcRow> {
  const payload = await fetchFromDataGateway(`/api/v1/data/${dataset}`, 'POST', body);
  const row = grcOne(payload);
  const nested = row.data;
  if (!grcId(row) && nested && typeof nested === 'object' && !Array.isArray(nested)) {
    return nested as GrcRow;
  }
  return row;
}

export async function grcUpdate(dataset: string, id: string, body: GrcRow): Promise<void> {
  await fetchFromDataGateway(`/api/v1/data/${dataset}/${encodeURIComponent(id)}`, 'PUT', body);
}

export async function grcDelete(dataset: string, id: string): Promise<void> {
  await fetchFromDataGateway(`/api/v1/data/${dataset}/${encodeURIComponent(id)}`, 'DELETE');
}

export function grcStatusKod(row: GrcRow | undefined, fallback = ''): string {
  if (!row) return fallback;
  return String(row.kod || fallback);
}

export async function grcStatusMaps() {
  const [finding, action] = await Promise.all([
    grcList('grc_ic_bulgu_durumlari', 'skip=0&limit=20&expand=false'),
    grcList('grc_ic_aksiyon_durumlari', 'skip=0&limit=20&expand=false'),
  ]);
  const byKod = (rows: GrcRow[]) => {
    const map: Record<string, GrcRow> = {};
    for (const row of rows) map[String(row.kod || '')] = row;
    return map;
  };
  return { finding: byKod(finding), action: byKod(action) };
}

export function grcActionClosed(action: GrcRow, closedId: string): boolean {
  return grcId(action.durumId) === closedId || grcStatusKod(action.durumId as GrcRow) === 'kapali';
}

export function grcIcActionLate(action: GrcRow, closedId: string): boolean {
  return grcActionDelayDays(action, action.hedefTarih, grcActionClosed(action, closedId)) > 0;
}

export async function grcRecomputeFinding(findingId: string): Promise<void> {
  const maps = await grcStatusMaps();
  const closedId = grcId(maps.action.kapali);
  const actions = await grcList('grc_ic_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId}`)}`);
  const closed = actions.filter((row) => grcActionClosed(row, closedId)).length;
  let kod = 'acik';
  if (actions.length && closed === actions.length) kod = 'kapali';
  else if (closed > 0) kod = 'kismen';
  const delayed = actions.some((row) => grcIcActionLate(row, closedId));
  for (const action of actions) {
    const late = grcIcActionLate(action, closedId);
    if (Boolean(action.gecikmeli) !== late) {
      await grcUpdate('grc_ic_aksiyonlar', grcId(action), { gecikmeli: late });
    }
  }
  await grcUpdate('grc_ic_bulgular', findingId, {
    durumId: grcId(maps.finding[kod]),
    gecikmeli: delayed,
  });
}

export async function grcSaveIcDelay(actionId: string, findingId: string, days: number, reason: string): Promise<void> {
  const note = reason.trim();
  if (!note) throw new Error('Gecikme günü için gerekçe yazın.');
  if (!Number.isFinite(days) || days < 0) throw new Error('Gecikme günü 0 veya daha büyük olmalı.');
  const value = Math.floor(days);
  await grcUpdate('grc_ic_aksiyonlar', actionId, {
    gecikmeGun: value,
    gecikmeli: value > 0,
    gecikmeGerekce: note,
  });
  await grcRecomputeFinding(findingId);
}

export async function grcClearIcDelay(actionId: string, findingId: string, reason: string): Promise<void> {
  await grcSaveIcDelay(actionId, findingId, 0, reason);
}

export function grcCurrentPersonId(): string {
  const auth = useAuthStore();
  return String(auth.userInfo?.mng_person_id || auth.userInfo?.sub || '').trim();
}

export function grcCanManage(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC İç Kontrol' || group === 'admins');
}

export function grcIsManagerUser(): boolean {
  const auth = useAuthStore();
  return userHasManagerRole(auth.userInfo);
}

function grcGroupKeys(value: unknown): string[] {
  if (Array.isArray(value)) return value.flatMap((item) => grcGroupKeys(item));
  if (value && typeof value === 'object') {
    const row = value as GrcRow;
    return [grcId(row), String(row.name || row.ad || row.groupName || '').trim()].filter(Boolean);
  }
  const text = String(value || '').trim();
  return text ? [text] : [];
}

async function grcKeeperGroups(): Promise<{ id: string; name: string }[]> {
  try {
    const response = (await fetchFromMngKeeper('/group?page=1&pageSize=1000', 'GET')) as Record<string, unknown>;
    const list = (response.groups || response.Groups || response.data || response.items || []) as Record<string, unknown>[];
    return (Array.isArray(list) ? list : [])
      .map((group) => ({
        id: String(group.id || group.Id || group.groupId || ''),
        name: String(group.name || group.Name || group.groupName || ''),
      }))
      .filter((group) => group.id || group.name);
  } catch {
    return [];
  }
}

const managerJobCache: Partial<Record<'ic' | 'id', boolean>> = {};

export async function grcCanManagerJob(kind: 'ic' | 'id'): Promise<boolean> {
  if (managerJobCache[kind] !== undefined) return Boolean(managerJobCache[kind]);
  if (grcIsManagerUser()) {
    managerJobCache[kind] = true;
    return true;
  }
  const dataset = kind === 'ic' ? 'grc_ic_bildirim_ayarlari' : 'grc_id_bildirim_ayarlari';
  let selected: string[] = [];
  try {
    const rows = await grcList(dataset, 'skip=0&limit=5&expand=true');
    selected = grcGroupKeys(rows[0]?.yoneticiGruplari);
  } catch {
    selected = [];
  }
  if (!selected.length) {
    managerJobCache[kind] = false;
    return false;
  }
  const auth = useAuthStore();
  const mine = new Set(auth.userGroups.map((group) => group.trim()).filter(Boolean));
  const keeper = await grcKeeperGroups();
  const selectedNames = new Set(selected);
  for (const group of keeper) {
    if (selected.includes(group.id) || selected.includes(group.name)) {
      if (group.id) selectedNames.add(group.id);
      if (group.name) selectedNames.add(group.name);
    }
  }
  const allowed = [...selectedNames].some((key) => mine.has(key));
  managerJobCache[kind] = allowed;
  return allowed;
}

export function grcResetManagerJobCache(): void {
  delete managerJobCache.ic;
  delete managerJobCache.id;
}

export function grcCanApproveFallback(): boolean {
  return grcIsManagerUser();
}

export function grcIsYonetim(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'admins');
}

export function grcCanWriteKontrol(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'admins' || group === 'Yonetim' || group === 'GRC Uyum');
}

export function grcCanWriteSurec(): boolean {
  return grcCanWriteKontrol();
}

export function grcCanDeleteSurec(): boolean {
  return grcCanDeleteKontrol();
}

export function grcCanWriteKontrolListe(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) =>
    group === 'admins' || group === 'Yonetim' || group === 'GRC Uyum' || group === 'GRC İç Kontrol' || group === 'GRC İç Kontrol AI',
  );
}

export function grcCanWriteSurecListe(): boolean {
  return grcCanWriteKontrolListe();
}

export function grcCanDeleteKontrol(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'admins' || group === 'Yonetim');
}

export function grcCanDeleteBulgu(): boolean {
  return grcCanDeleteKontrol();
}

export async function grcPeople(): Promise<{ id: string; title: string }[]> {
  const response = (await fetchFromMngKeeper(
    '/user?page=1&pageSize=500&isActive=true&includeInApplication=true',
    'GET',
  )) as Record<string, unknown>;
  const list = (response.users || response.Users || []) as Record<string, unknown>[];
  return list
    .map((user) => {
      const id = String(user.id || user.userId || user.Id || '');
      const name = [user.firstName || user.FirstName, user.lastName || user.LastName].filter(Boolean).join(' ');
      const username = String(user.username || user.Username || '');
      return { id, title: name || username || id };
    })
    .filter((user) => user.id);
}

export async function grcManagerOf(personId: string): Promise<string> {
  if (!personId) return '';
  const seats = await grcList('org_mevkiler', 'skip=0&limit=500&expand=false');
  const seat = seats.find((row) => grcId(row.oturan) === personId || (Array.isArray(row.calisanlar) && row.calisanlar.some((item) => grcId(item) === personId)));
  if (!seat) return '';
  const occupant = grcId(seat.oturan);
  if (occupant && occupant !== personId) return occupant;
  const parentId = grcId(seat.ust);
  if (!parentId) return '';
  const parent = seats.find((row) => grcId(row) === parentId);
  return parent ? grcId(parent.oturan) : '';
}

export async function grcNotify(userId: string, title: string, message: string, deepLink: string): Promise<void> {
  if (!userId) return;
  try {
    await grcCreate('op_notifications', {
      userId,
      notificationType: 'GrcIc',
      title,
      message,
      sourceDataset: 'grc_ic_aksiyonlar',
      deepLink,
      isRead: false,
      createdAt: new Date().toISOString(),
    });
  } catch {
    // Bildirim yazılamazsa kayıt yine durur.
  }
}

export async function grcEvidenceFolderId(): Promise<string> {
  const roots = await diGetTreeChildren(null);
  const docs = roots.find((row) => row.name === 'Dökümanlar' || row.name === 'Dokumanlar');
  if (!docs) throw new Error('Dökümanlar klasörü yok.');
  const grc = (await diGetTreeChildren(docs.id)).find((row) => row.name === 'GRC');
  if (!grc) throw new Error('GRC klasörü yok.');
  const evidence = (await diGetTreeChildren(grc.id)).find((row) => row.name === 'Kanıtlar');
  if (!evidence) throw new Error('Kanıtlar klasörü yok.');
  return evidence.id;
}

async function ensureDiFolder(parentId: string, name: string, description: string) {
  const found = (await diGetTreeChildren(parentId)).find((row) => row.name === name);
  if (found) return found;
  const created = await diCreateFolder({ parentId, name, description });
  return { id: created.id, name: created.name, parentId, hasChildren: false, children: [] };
}

export async function grcProcessFolder(kod: string, createIfMissing = false): Promise<{ id: string; files: { id: string; name: string }[] }> {
  const code = kod.trim();
  if (!code) return { id: '', files: [] };
  const roots = await diGetTreeChildren(null);
  const docs = roots.find((row) => row.name === 'Dökümanlar' || row.name === 'Dokumanlar');
  if (!docs) throw new Error('Dökümanlar klasörü yok.');
  const grc = createIfMissing
    ? await ensureDiFolder(docs.id, 'GRC', 'GRC süreç ve kanıt klasörü')
    : (await diGetTreeChildren(docs.id)).find((row) => row.name === 'GRC');
  if (!grc) throw new Error('GRC klasörü yok.');
  const surecler = createIfMissing
    ? await ensureDiFolder(grc.id, 'Süreçler', 'Süreç dokümanları')
    : (await diGetTreeChildren(grc.id)).find((row) => row.name === 'Süreçler');
  if (!surecler) throw new Error('Süreçler klasörü yok.');
  const folder = createIfMissing
    ? await ensureDiFolder(surecler.id, code, `${code} süreç dokümanları`)
    : (await diGetTreeChildren(surecler.id)).find((row) => row.name === code);
  if (!folder) return { id: '', files: [] };
  const listed = await diGetChildren(folder.id, { limit: 200 });
  const files = (listed.items || [])
    .filter((row) => String(row.type) !== 'folder')
    .map((row) => ({ id: row.id, name: row.title || row.name }));
  return { id: folder.id, files };
}

export async function grcUploadEvidence(file: File): Promise<string> {
  const buffer = await file.arrayBuffer();
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (const value of bytes) binary += String.fromCharCode(value);
  const parentId = await grcEvidenceFolderId();
  const created = await diCreateFileResource({
    parentId,
    name: file.name,
    originalFileName: file.name,
    mimeType: file.type || 'application/octet-stream',
    size: file.size,
    content: btoa(binary),
    kind: 'evidence',
  });
  return created.id;
}
