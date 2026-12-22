import { useAuthStore } from '@/stores/auth';
import {
  grcActionClosed,
  grcCreate,
  grcDelayDays,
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
  if (grcActionClosed(action, closedId)) return false;
  if (String(action.gecikmeGerekce || '').trim()) return false;
  return grcDelayDays(action.aksiyonTarihi, false) > 0;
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

export async function gidClearDelay(actionId: string, findingId: string, reason: string): Promise<void> {
  await grcUpdate('grc_id_aksiyonlar', actionId, {
    gecikmeli: false,
    gecikmeGerekce: reason.trim(),
  });
  await gidRecomputeFinding(findingId);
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
  if (grcId(finding.durumId) !== closedId && String((finding.durumId as GrcRow)?.kod || '') !== 'kapali') return false;
  const history = Array.isArray(finding.__history) ? (finding.__history as GrcRow[]) : [];
  const month = gidMonthKey();
  return history.some((item) => String(item.timestamp || '').slice(0, 7) === month);
}
