import { fetchFromDataGateway } from '@/services/apiService';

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

function createdId(payload: unknown): string {
  const direct = idOf(payload);
  if (direct) return direct;
  return idOf(rowsOf(payload)[0]);
}

async function readOne(dataset: string, id: string): Promise<Record<string, unknown>> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}/${encodeURIComponent(id)}?expand=true`,
    'GET',
  );
  return asRecord(payload) || rowsOf(payload)[0] || {};
}

function addMonths(value: unknown, months: number): string | undefined {
  if (!months || months <= 0) return undefined;
  const date = new Date(String(value ?? ''));
  if (Number.isNaN(date.getTime())) return undefined;
  date.setMonth(date.getMonth() + months);
  return date.toISOString();
}

function errorText(error: unknown): string {
  const source = error as { data?: { error?: { message?: string }; message?: string }; message?: string };
  return (
    source?.data?.error?.message ||
    source?.data?.message ||
    source?.message ||
    'Demirbaş açılamadı.'
  );
}

/**
 * Turns each unstocked line of an intake slip into one asset in the warehouse.
 * Lines that already point at an asset are left as they are.
 */
export async function stockEnvanterGiris(fisId: string): Promise<string> {
  const fis = await readOne('zimmet_giris_fisleri', fisId);
  if (String(fis.durum || '') === 'stoklandi') {
    return 'Bu fiş daha önce stoğa alınmış.';
  }

  let depoId = idOf(fis.depoId);
  if (!depoId) {
    const depots = rowsOf(
      await fetchFromDataGateway(
        '/api/v1/data/zimmet_depolar?limit=1&filter=varsayilan:eq:true',
        'GET',
      ),
    );
    depoId = idOf(depots[0]?.__dataId || depots[0]);
  }
  if (!depoId) throw new Error('Varsayılan depo yok. Depolar tanımından bir depoyu varsayılan yapın.');

  const lines = rowsOf(
    await fetchFromDataGateway(
      `/api/v1/data/zimmet_giris_satirlari?limit=200&expand=true&filter=${encodeURIComponent(`fisId:eq:${fisId}`)}`,
      'GET',
    ),
  );
  if (!lines.length) throw new Error('Fişte satır yok. Önce fişi kaydedip satır ekleyin.');

  let written = 0;
  let skipped = 0;
  for (const line of lines) {
    const lineId = idOf(line.__dataId || line);
    if (!lineId) continue;
    if (idOf(line.demirbasId)) {
      skipped += 1;
      continue;
    }

    const productId = idOf(line.katalogUrunId);
    if (!productId) throw new Error('Satırda katalog ürünü yok.');
    const product = await readOne('zimmet_urunler', productId);
    const groupId = idOf(product.urunGrubuId);
    const group = asRecord(product.urunGrubuId) || (groupId ? await readOne('zimmet_urun_gruplari', groupId) : null);
    const serial = String(line.seriNo || '').trim();
    if (group?.trackBySerial && !serial) {
      throw new Error(`${String(product.ad || product.kod || 'Ürün')} seri numarası ister. Satıra seri no yazın.`);
    }

    const asset: Record<string, unknown> = {
      katalogUrunId: productId,
      urunGrubuId: groupId || undefined,
      markaId: idOf(product.markaId) || undefined,
      model: product.model || undefined,
      durum: 'depoda',
      depoId,
      lokasyonId: idOf(line.lokasyonId) || undefined,
      girisTarihi: fis.tarih,
      tedarikciId: idOf(fis.tedarikciId) || undefined,
      girisRef: String(fis.no || fisId),
    };
    if (serial) asset.seriNo = serial;
    const warranty = addMonths(fis.tarih, Number(product.varsayilanGarantiAy || 0));
    if (warranty) asset.garantiBitis = warranty;

    let assetId = '';
    try {
      assetId = createdId(await fetchFromDataGateway('/api/v1/data/zimmet_demirbaslar', 'POST', asset));
    } catch (error: unknown) {
      throw new Error(errorText(error));
    }
    if (!assetId) throw new Error('Demirbaş kimliği okunamadı.');

    await fetchFromDataGateway(`/api/v1/data/zimmet_giris_satirlari/${encodeURIComponent(lineId)}`, 'PUT', {
      demirbasId: assetId,
    });
    await fetchFromDataGateway('/api/v1/data/zimmet_demirbas_hareketleri', 'POST', {
      demirbasId: assetId,
      olay: 'depoya_girdi',
      tarih: fis.tarih,
      depoId,
      lokasyonId: idOf(line.lokasyonId) || undefined,
      isRef: String(fis.no || fisId),
    });
    written += 1;
  }

  await fetchFromDataGateway(`/api/v1/data/zimmet_giris_fisleri/${encodeURIComponent(fisId)}`, 'PUT', {
    durum: 'stoklandi',
    depoId,
  });
  return `${written} demirbaş açıldı. ${skipped} satır zaten bağlıydı.`;
}
