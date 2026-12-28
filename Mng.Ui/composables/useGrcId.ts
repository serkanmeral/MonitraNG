import { useAuthStore } from '@/stores/auth';
import {
  grcActionClosed,
  grcActionDelayDays,
  grcCanManagerJob,
  grcCreate,
  grcGet,
  grcId,
  grcList,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

export async function gidStatusMaps() {
  const [finding, action] = await Promise.all([
    grcList('grc_id_bulgu_durumlari', 'skip=0&limit=20&expand=false'),
    grcList('grc_id_aksiyon_durumlari', 'skip=0&limit=20&expand=false'),
  ]);
  const byKod = (rows: GrcRow[]) => {
    const map: Record<string, GrcRow> = {};
    for (const row of rows) map[String(row.kod || '')] = row;
    return map;
  };
  return { finding: byKod(finding), action: byKod(action) };
}

export function gidActionLate(action: GrcRow, closedId: string): boolean {
  return grcActionDelayDays(action, action.aksiyonTarihi, grcActionClosed(action, closedId)) > 0;
}

export async function gidCanManagerJob(): Promise<boolean> {
  return grcCanManagerJob('id');
}

export async function gidRecomputeFinding(findingId: string): Promise<void> {
  const maps = await gidStatusMaps();
  const closedId = grcId(maps.action.kapali);
  const actions = await grcList('grc_id_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`bulguId:eq:${findingId}`)}`);
  const closed = actions.filter((row) => grcActionClosed(row, closedId)).length;
  let kod = 'acik';
  if (actions.length && closed === actions.length) kod = 'kapali';
  else if (closed > 0) kod = 'kismen';
  const delayed = actions.some((row) => gidActionLate(row, closedId));
  for (const action of actions) {
    const late = gidActionLate(action, closedId);
    if (Boolean(action.gecikmeli) !== late) {
      await grcUpdate('grc_id_aksiyonlar', grcId(action), { gecikmeli: late });
    }
  }
  await grcUpdate('grc_id_bulgular', findingId, {
    durumId: grcId(maps.finding[kod]),
    gecikmeli: delayed,
  });
}

export function gidCanManage(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC İç Denetim' || group === 'admins');
}

export function gidCanDeleteBulgu(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'admins' || group === 'Yonetim');
}

export function gidCanDeleteAksiyon(): boolean {
  return gidCanDeleteBulgu();
}

export async function gidNotify(userId: string, title: string, message: string, deepLink: string): Promise<void> {
  if (!userId) return;
  try {
    await grcCreate('op_notifications', {
      userId,
      notificationType: 'GrcId',
      title,
      message,
      sourceDataset: 'grc_id_aksiyonlar',
      deepLink,
      isRead: false,
      createdAt: new Date().toISOString(),
    });
  } catch {
    // Bildirim yazılamazsa kayıt yine durur.
  }
}

export async function gidSaveDelay(actionId: string, findingId: string, days: number, reason: string): Promise<void> {
  const note = reason.trim();
  if (!note) throw new Error('Gecikme günü için gerekçe yazın.');
  if (!Number.isFinite(days) || days < 0) throw new Error('Gecikme günü 0 veya daha büyük olmalı.');
  const value = Math.floor(days);
  await grcUpdate('grc_id_aksiyonlar', actionId, {
    gecikmeGun: value,
    gecikmeli: value > 0,
    gecikmeGerekce: note,
  });
  await gidRecomputeFinding(findingId);
}

export async function gidClearDelay(actionId: string, findingId: string, reason: string): Promise<void> {
  await gidSaveDelay(actionId, findingId, 0, reason);
}

export async function gidGmyIds(): Promise<string[]> {
  const seats = await grcList('org_mevkiler', 'skip=0&limit=500&expand=false');
  return seats
    .filter((row) => String(row.ad || '').toLocaleUpperCase('tr').includes('GMY'))
    .map((row) => grcId(row.oturan))
    .filter(Boolean);
}

export function gidMonthKey(value = new Date()): string {
  return `${value.getFullYear()}-${String(value.getMonth() + 1).padStart(2, '0')}`;
}

export function gidClosedThisMonth(finding: GrcRow, closedId: string): boolean {
  return grcClosedInPeriod(finding, closedId, 'month', gidMonthKey());
}

export type GrcPeriodKind = 'month' | 'quarter' | 'year';

export function grcPeriodKey(kind: GrcPeriodKind, value = new Date()): string {
  const year = value.getFullYear();
  if (kind === 'year') return String(year);
  if (kind === 'quarter') return `${year}-Q${Math.floor(value.getMonth() / 3) + 1}`;
  return `${year}-${String(value.getMonth() + 1).padStart(2, '0')}`;
}

export function grcPeriodLabel(kind: GrcPeriodKind, key: string): string {
  if (kind === 'year') return `${key} yılı`;
  if (kind === 'quarter') {
    const [year, quarter] = key.split('-Q');
    return `${year} ${quarter}. çeyrek`;
  }
  return key;
}

function stampInPeriod(stamp: string, kind: GrcPeriodKind, key: string): boolean {
  const text = String(stamp || '');
  if (!text) return false;
  if (kind === 'year') return text.slice(0, 4) === key;
  if (kind === 'quarter') {
    const year = text.slice(0, 4);
    const month = Number(text.slice(5, 7));
    if (!year || !month) return false;
    return `${year}-Q${Math.floor((month - 1) / 3) + 1}` === key;
  }
  return text.slice(0, 7) === key;
}

export function grcClosedInPeriod(finding: GrcRow, closedId: string, kind: GrcPeriodKind, key: string): boolean {
  if (grcId(finding.durumId) !== closedId && String((finding.durumId as GrcRow)?.kod || '') !== 'kapali') return false;
  const history = Array.isArray(finding.__history) ? (finding.__history as GrcRow[]) : [];
  return history.some((item) => stampInPeriod(String(item.timestamp || item.changedAt || ''), kind, key));
}

export function grcFindingInPeriod(finding: GrcRow, closedId: string, kind: GrcPeriodKind, key: string): boolean {
  const closed = grcId(finding.durumId) === closedId || String((finding.durumId as GrcRow)?.kod || '') === 'kapali';
  if (!closed) return true;
  return grcClosedInPeriod(finding, closedId, kind, key);
}
