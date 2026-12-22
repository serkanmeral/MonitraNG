import { fetchFromMngKeeper, fetchFromOperations } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';
import {
  grcActionClosed,
  grcCreate,
  grcDelayDays,
  grcGet,
  grcId,
  grcList,
  grcManagerOf,
  grcText,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

export function grcRiskCanManage(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC Risk' || group === 'admins');
}

export function grcRiskCanApproveFallback(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC Risk' || group === 'admins');
}

export function grcRiskIsYonetim(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'admins');
}

export async function grcRiskStatusMap(): Promise<Record<string, GrcRow>> {
  const rows = await grcList('grc_risk_aksiyon_durumlari', 'skip=0&limit=20&expand=false');
  const map: Record<string, GrcRow> = {};
  for (const row of rows) map[String(row.kod || '')] = row;
  return map;
}

export function grcRiskNumber(value: unknown): number {
  if (value && typeof value === 'object') {
    const row = value as GrcRow;
    const nested = Number(row.deger ?? row.puan ?? row.sira ?? row.esikSira ?? 0);
    return Number.isFinite(nested) ? nested : 0;
  }
  const parsed = Number(value || 0);
  return Number.isFinite(parsed) ? parsed : 0;
}

export function grcRiskLevel(score: number, matrix: GrcRow[]): GrcRow | null {
  return matrix.find((row) => score >= grcRiskNumber(row.minPuan) && score <= grcRiskNumber(row.maxPuan)) || null;
}

export function grcRiskNeedsAcceptance(risk: GrcRow, matrix: GrcRow[], cevapKod: string, esikSira: number): boolean {
  if (cevapKod !== 'kabul') return false;
  const level = grcRiskLevel(grcRiskNumber(risk.kalanSkor), matrix);
  return grcRiskNumber(level?.sira) > esikSira;
}

export async function grcRiskNotify(userId: string, title: string, message: string, deepLink: string): Promise<void> {
  if (!userId) return;
  try {
    await grcCreate('op_notifications', {
      userId,
      notificationType: 'GrcRisk',
      title,
      message,
      sourceDataset: 'grc_riskler',
      deepLink,
      isRead: false,
      createdAt: new Date().toISOString(),
    });
  } catch {
    // Bildirim yazılamazsa kayıt yine durur.
  }
}

export async function grcRiskPersonTitle(personId: string): Promise<string> {
  if (!personId) return '';
  try {
    const response = (await fetchFromMngKeeper(`/user/${encodeURIComponent(personId)}`, 'GET')) as Record<string, unknown>;
    const row = (response.user || response.User || response) as Record<string, unknown>;
    return String(row.title || row.Title || row.unvan || row.jobTitle || '').trim();
  } catch {
    return '';
  }
}

export async function grcRiskSyncControls(riskId: string, controlIds: string[]): Promise<void> {
  const controls = await grcList('grc_kontroller', 'skip=0&limit=500&expand=false');
  for (const control of controls) {
    const id = grcId(control);
    const current = Array.isArray(control.riskIds) ? control.riskIds.map((item) => grcId(item) || String(item)) : [];
    const has = current.includes(riskId);
    const should = controlIds.includes(id);
    if (has === should) continue;
    const next = should ? [...current.filter(Boolean), riskId] : current.filter((item) => item && item !== riskId);
    await grcUpdate('grc_kontroller', id, { riskIds: next });
  }
}

export async function grcRiskRecompute(riskId: string): Promise<GrcRow> {
  const [risk, scores, matrix, classes] = await Promise.all([
    grcGet('grc_riskler', riskId, false),
    grcList('grc_risk_puanlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`riskId:eq:${riskId}`)}`),
    grcList('grc_risk_matris', 'skip=0&limit=20&expand=false'),
    grcList('grc_risk_etki_siniflari', 'skip=0&limit=20&expand=false'),
  ]);
  const faaliyet = risk.faaliyetId && typeof risk.faaliyetId === 'object' ? (risk.faaliyetId as GrcRow) : null;
  const extraOn = Boolean(faaliyet?.ekDegerlendirme);
  const natural = scores.filter((row) => String(row.asama) === 'dogal' && !row.ekDegerlendirme);
  const residual = scores.filter((row) => String(row.asama) === 'kalan');
  const dogalMax = Math.max(0, ...natural.map((row) => grcRiskNumber(row.puan)));
  void extraOn;
  const kalanMax = Math.max(0, ...residual.map((row) => grcRiskNumber(row.puan)));
  const dogalScore = dogalMax * grcRiskNumber(risk.olasilikId);
  const kalanScore = kalanMax * grcRiskNumber(risk.kalanOlasilikId);
  const dogalLevel = grcRiskLevel(dogalScore, matrix);
  const kalanLevel = grcRiskLevel(kalanScore, matrix);
  const cevapKod = String((risk.cevapId as GrcRow)?.kod || '');
  const esik = grcRiskNumber((risk.kabulSeviyeId as GrcRow)?.esikSira);
  const needs = cevapKod === 'kabul' && grcRiskNumber(kalanLevel?.sira) > esik;
  let kabulDurum = String(risk.kabulDurum || 'yok');
  if (!needs && kabulDurum === 'talep') kabulDurum = 'yok';
  if (needs && (kabulDurum === 'yok' || kabulDurum === 'red')) kabulDurum = 'talep';
  const body = {
    dogalSkor: dogalScore,
    dogalSeviye: String(dogalLevel?.ad || ''),
    kalanSkor: kalanScore,
    kalanSeviye: String(kalanLevel?.ad || ''),
    kabulDurum,
  };
  await grcUpdate('grc_riskler', riskId, body);
  const maps = await grcRiskStatusMap();
  const closedId = grcId(maps.kapali);
  const actions = await grcList('grc_risk_aksiyonlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`riskId:eq:${riskId}`)}`);
  for (const action of actions) {
    const late = !grcActionClosed(action, closedId) && grcDelayDays(action.hedefTarih, false) > 0;
    if (Boolean(action.gecikmeli) !== late) {
      await grcUpdate('grc_risk_aksiyonlar', grcId(action), { gecikmeli: late });
    }
  }
  void classes;
  return { ...risk, ...body };
}

export async function grcRiskEnsureScores(riskId: string): Promise<void> {
  const [scores, classes] = await Promise.all([
    grcList('grc_risk_puanlar', `skip=0&limit=200&expand=false&filter=${encodeURIComponent(`riskId:eq:${riskId}`)}`),
    grcList('grc_risk_etki_siniflari', 'skip=0&limit=20&expand=false'),
  ]);
  for (const sinif of classes) {
    for (const asama of ['dogal', 'kalan']) {
      const exists = scores.some((row) => grcId(row.sinifId) === grcId(sinif) && String(row.asama) === asama && !row.ekDegerlendirme);
      if (exists) continue;
      await grcCreate('grc_risk_puanlar', {
        riskId,
        sinifId: grcId(sinif),
        asama,
        puan: 1,
        ekDegerlendirme: false,
      });
    }
  }
}

export async function grcRiskSaveScore(row: GrcRow, puan: number, dogalCap: number | null): Promise<void> {
  let next = Math.min(5, Math.max(1, Math.round(puan)));
  if (String(row.asama) === 'kalan' && dogalCap != null && next > dogalCap) next = dogalCap;
  await grcUpdate('grc_risk_puanlar', grcId(row), { puan: next });
}

export async function grcRiskRequestAcceptance(riskId: string): Promise<void> {
  await grcUpdate('grc_riskler', riskId, { kabulDurum: 'talep', kabulRedGerekce: '' });
  try {
    await fetchFromOperations('/api/v1/grc/risk-acceptance/notify', 'POST', { riskId });
  } catch {
    const risk = await grcGet('grc_riskler', riskId, false);
    const manager = await grcManagerOf(grcId(risk.sorumluId));
    if (manager) {
      await grcRiskNotify(manager, 'Risk kabul talebi', String(risk.tanim || ''), '/apps/grc/risk/onay');
    }
  }
}

export function grcRiskCsv(rows: GrcRow[]): string {
  const header = ['Kod', 'Tanım', 'Tip', 'Süreç', 'Doğal skor', 'Doğal seviye', 'Kalan skor', 'Kalan seviye', 'Cevap', 'Kabul', 'Durum', 'Sorumlu'];
  const lines = [header.join(';')];
  for (const row of rows) {
    const cells = [
      row.kod,
      row.tanim,
      grcText(row.tipId),
      grcText(row.surecId),
      row.dogalSkor,
      row.dogalSeviye,
      row.kalanSkor,
      row.kalanSeviye,
      grcText(row.cevapId),
      row.kabulDurum,
      row.durum,
      typeof row.sorumluId === 'object' ? `${(row.sorumluId as GrcRow).firstName || ''} ${(row.sorumluId as GrcRow).lastName || ''}`.trim() : row.sorumluId,
    ].map((value) => `"${String(value ?? '').replace(/"/g, '""')}"`);
    lines.push(cells.join(';'));
  }
  return `\uFEFF${lines.join('\n')}`;
}
