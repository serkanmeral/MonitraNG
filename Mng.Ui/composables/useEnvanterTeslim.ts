import { fetchFromDataGateway } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';

function asRecord(value: unknown): Record<string, unknown> | null {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
}

function rowsOf(payload: unknown): Record<string, unknown>[] {
  if (Array.isArray(payload)) return payload.filter((row) => asRecord(row)) as Record<string, unknown>[];
  const record = asRecord(payload);
  const nested = record?.data ?? record?.items;
  return Array.isArray(nested) ? (nested.filter((row) => asRecord(row)) as Record<string, unknown>[]) : [];
}

function idOf(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value).trim();
  const record = asRecord(value);
  if (!record) return '';
  return String(record.__dataId || record.dataId || record.id || '').trim();
}

async function readOne(dataset: string, id: string): Promise<Record<string, unknown>> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}/${encodeURIComponent(id)}?expand=false`,
    'GET',
  );
  return asRecord(payload) || rowsOf(payload)[0] || {};
}

function errorText(error: unknown): string {
  const source = error as { data?: { error?: { message?: string }; message?: string }; message?: string };
  return source?.data?.error?.message || source?.data?.message || source?.message || 'Teslim yazılamadı.';
}

/**
 * Hands each warehouse asset on a delivery slip to the named person.
 * The asset waits for acceptance. Assets already handed over on this slip are skipped.
 */
export async function deliverEnvanterTeslim(fisId: string): Promise<string> {
  const fis = await readOne('zimmet_teslim_fisleri', fisId);
  if (String(fis.durum || '') === 'teslim_edildi') {
    return 'Bu fiş daha önce teslim edilmiş.';
  }
  const personId = idOf(fis.personelId);
  if (!personId) throw new Error('Personel seçilmemiş.');
  const slipNo = String(fis.no || fisId);

  const lines = rowsOf(
    await fetchFromDataGateway(
      `/api/v1/data/zimmet_teslim_satirlari?limit=200&expand=false&filter=${encodeURIComponent(`fisId:eq:${fisId}`)}`,
      'GET',
    ),
  );
  if (!lines.length) throw new Error('Fişte satır yok. Önce fişi kaydedip demirbaş ekleyin.');

  let written = 0;
  let skipped = 0;
  for (const line of lines) {
    const assetId = idOf(line.demirbasId);
    if (!assetId) throw new Error('Satırda demirbaş yok.');
    const asset = await readOne('zimmet_demirbaslar', assetId);
    const state = String(asset.durum || '');
    const label = String(asset.demirbasNo || assetId);
    if (state === 'kabul_bekliyor' && String(asset.zimmetRef || '') === slipNo) {
      skipped += 1;
      continue;
    }
    if (state !== 'depoda') {
      throw new Error(`${label} depoda değil. Yalnızca depodaki demirbaş teslim edilir.`);
    }

    try {
      await fetchFromDataGateway(`/api/v1/data/zimmet_demirbaslar/${encodeURIComponent(assetId)}`, 'PUT', {
        durum: 'kabul_bekliyor',
        zimmetliPersonelId: personId,
        zimmetRef: slipNo,
      });
      await fetchFromDataGateway('/api/v1/data/zimmet_demirbas_hareketleri', 'POST', {
        demirbasId: assetId,
        olay: 'teslim_edildi',
        tarih: fis.tarih,
        personelId: personId,
        depoId: idOf(asset.depoId) || undefined,
        lokasyonId: idOf(asset.lokasyonId) || undefined,
        isRef: slipNo,
      });
    } catch (error: unknown) {
      throw new Error(errorText(error));
    }
    written += 1;
  }

  const giverId = String(useAuthStore().userInfo?.mng_person_id || '').trim();
  if (!giverId) throw new Error('Teslim eden belli değil.');
  await fetchFromDataGateway(`/api/v1/data/zimmet_teslim_fisleri/${encodeURIComponent(fisId)}`, 'PUT', {
    durum: 'teslim_edildi',
    teslimEdenId: giverId,
  });
  return `${written} demirbaş teslim edildi. ${skipped} satır zaten bu fişteydi. Kabul kişiden beklenir.`;
}
