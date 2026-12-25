import { fetchFromDataGateway, fetchFromMngKeeper } from '@/services/apiService';
import { diCreateFileResource, diCreateFolder, diGetChildren, diGetTreeChildren } from '@/services/documentIntelligenceService';
import { useAuthStore } from '@/stores/auth';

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

export async function grcRecomputeFinding(findingId: string): Promise<void> {
  const maps = await grcStatusMaps();
  const closedId = grcId(maps.action.kapali);
  const actions = await grcList('grc_ic_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId}`)}`);
  const closed = actions.filter((row) => grcActionClosed(row, closedId)).length;
  let kod = 'acik';
  if (actions.length && closed === actions.length) kod = 'kapali';
  else if (closed > 0) kod = 'kismen';
  const delayed = actions.some((row) => !grcActionClosed(row, closedId) && grcDelayDays(row.hedefTarih, false) > 0);
  for (const action of actions) {
    const late = !grcActionClosed(action, closedId) && grcDelayDays(action.hedefTarih, false) > 0;
    if (Boolean(action.gecikmeli) !== late) {
      await grcUpdate('grc_ic_aksiyonlar', grcId(action), { gecikmeli: late });
    }
  }
  await grcUpdate('grc_ic_bulgular', findingId, {
    durumId: grcId(maps.finding[kod]),
    gecikmeli: delayed,
  });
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

export function grcCanApproveFallback(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC İç Kontrol' || group === 'admins');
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
