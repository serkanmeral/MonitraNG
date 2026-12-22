import { diCreateFileResource, diGetTreeChildren } from '@/services/documentIntelligenceService';
import { useAuthStore } from '@/stores/auth';
import { grcId, type GrcRow } from '@/composables/useGrcIc';

export function kvkkCanManage(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC KVKK' || group === 'admins');
}

export function kvkkCanCoordinate(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC KVKK' || group === 'GRC Uyum' || group === 'admins');
}

export function kvkkCanPublish(): boolean {
  return kvkkCanManage();
}

export function kvkkCanEdit(row?: GrcRow): boolean {
  if (kvkkCanManage() || kvkkCanCoordinate()) return true;
  const auth = useAuthStore();
  const me = String(auth.userInfo?.mng_person_id || auth.userInfo?.sub || '').trim();
  return Boolean(row && me && grcId(row.sahipId) === me);
}

export function kvkkDurumLabel(value: unknown): string {
  const kod = String(value || '');
  if (kod === 'yayinda') return 'Yayında';
  if (kod === 'taslak') return 'Taslak';
  return kod || '—';
}

export function kvkkYonLabel(value: unknown): string {
  const kod = String(value || '');
  if (kod === 'yurtDisi') return 'Yurt dışı';
  if (kod === 'yurtIci') return 'Yurt içi';
  return kod || '—';
}

export function kvkkIds(value: unknown): string[] {
  if (!Array.isArray(value)) return value ? [grcId(value) || String(value)] : [];
  return value.map((item) => grcId(item) || String(item)).filter(Boolean);
}

export function kvkkLabels(value: unknown): string {
  if (!Array.isArray(value) || value.length === 0) return '—';
  return value
    .map((item) => {
      if (item && typeof item === 'object') return String((item as GrcRow).ad || (item as GrcRow).kod || '');
      const text = String(item || '');
      return /^[0-9a-f-]{24,}$/i.test(text) ? '' : text;
    })
    .filter(Boolean)
    .join(', ') || '—';
}

export async function kvkkNoticeFolderId(): Promise<string> {
  const roots = await diGetTreeChildren(null);
  const docs = roots.find((row) => row.name === 'Dökümanlar' || row.name === 'Dokumanlar');
  if (!docs) throw new Error('Dökümanlar klasörü yok.');
  const grc = (await diGetTreeChildren(docs.id)).find((row) => row.name === 'GRC');
  if (!grc) throw new Error('GRC klasörü yok.');
  const notice = (await diGetTreeChildren(grc.id)).find((row) => row.name === 'Aydınlatma');
  if (!notice) throw new Error('Aydınlatma klasörü yok.');
  return notice.id;
}

export async function kvkkUploadNotice(file: File): Promise<string> {
  const buffer = await file.arrayBuffer();
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (const value of bytes) binary += String.fromCharCode(value);
  const parentId = await kvkkNoticeFolderId();
  const created = await diCreateFileResource({
    parentId,
    name: file.name,
    originalFileName: file.name,
    mimeType: file.type || 'application/octet-stream',
    size: file.size,
    content: btoa(binary),
    kind: 'document',
  });
  return created.id;
}

export function kvkkCsv(rows: GrcRow[]): string {
  const header = ['Kod', 'Faaliyet', 'Birim', 'Durum', 'Yurt dışı', 'Saklama', 'Kişi grubu', 'Veri kategorisi'];
  const lines = [header.join(';')];
  for (const row of rows) {
    const cells = [
      row.kod,
      typeof row.faaliyetId === 'object' ? (row.faaliyetId as GrcRow).ad : row.faaliyetId,
      typeof row.faaliyetId === 'object' ? (row.faaliyetId as GrcRow).birim : '',
      row.durum,
      row.yurtDisiAktarim ? 'Evet' : 'Hayır',
      row.saklamaSuresi,
      kvkkLabels(row.kisiGrubuIds),
      kvkkLabels(row.veriKategoriIds),
    ].map((value) => `"${String(value ?? '').replace(/"/g, '""')}"`);
    lines.push(cells.join(';'));
  }
  return `\uFEFF${lines.join('\n')}`;
}
