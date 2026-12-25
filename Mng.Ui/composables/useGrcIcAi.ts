import { fetchFromOperations } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';
import type { GrcRow } from '@/composables/useGrcIc';

export function grcIcAiCanSee(): boolean {
  const auth = useAuthStore();
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'GRC İç Kontrol AI' || group === 'admins');
}

export function grcIcAiJobLabel(value: unknown): string {
  const kod = String(value || '');
  const map: Record<string, string> = {
    kontrolNoktasi: 'Kontrol noktası',
    kontrolUygulamasi: 'Kontrol uygulaması',
    sonucDegerlendirme: 'Sonuç değerlendirme',
    riskKontrolAnalizi: 'Risk / kontrol analizi',
    duzelticiAksiyon: 'Düzeltici aksiyon',
    eksiklikRaporu: 'Eksiklik raporu',
  };
  return map[kod] || kod || '—';
}

export function grcIcAiParse(value: unknown): GrcRow {
  if (value && typeof value === 'object') return value as GrcRow;
  const text = String(value || '').trim();
  if (!text) return {};
  try {
    const parsed = JSON.parse(text) as unknown;
    return parsed && typeof parsed === 'object' ? (parsed as GrcRow) : { ozet: text };
  } catch {
    return { ozet: text };
  }
}

function firstText(...values: unknown[]): string {
  for (const value of values) {
    const text = String(value ?? '').trim();
    if (text) return text;
  }
  return '';
}

export function grcIcAiItemFields(item: unknown): {
  kontrolAd: string;
  kontrolAciklama: string;
  aksiyonAciklama: string;
  rapor: string;
} {
  if (item && typeof item === 'object') {
    const row = item as GrcRow;
    const looseText = firstText(row.icerik, row.metin, row.text);
    return {
      kontrolAd: firstText(row.kontrolAd, row.baslik, row.ad, row.madde, looseText),
      kontrolAciklama: firstText(row.kontrolAciklama, row.aciklama, row.ozet, looseText),
      aksiyonAciklama: firstText(row.aksiyonAciklama, row.aksiyon, row.onerilenIs),
      rapor: firstText(row.rapor, row.belgeleme),
    };
  }
  return {
    kontrolAd: '',
    kontrolAciklama: String(item || ''),
    aksiyonAciklama: '',
    rapor: '',
  };
}

export async function grcIcAiSuggest(kaynakTuru: string, kaynakId: string, isTuru: string): Promise<GrcRow> {
  return (await fetchFromOperations('/api/v1/grc/ic-ai/suggest', 'POST', { kaynakTuru, kaynakId, isTuru })) as GrcRow;
}

export type GrcIcAiLogLine = {
  at: string;
  message: string;
};

export async function grcIcAiSuggestStream(
  kaynakTuru: string,
  kaynakId: string,
  isTuru: string,
  onLog: (line: GrcIcAiLogLine) => void,
): Promise<GrcRow> {
  const authStore = useAuthStore();
  try {
    await authStore.ensureValidToken();
  } catch {
    // Sunucu 401 dönebilir
  }

  let response: Response;
  try {
    response = await fetch('/api/operations/v1/grc/ic-ai/suggest/stream', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Accept: 'text/event-stream',
      },
      body: JSON.stringify({ kaynakTuru, kaynakId, isTuru }),
      signal: AbortSignal.timeout(600_000),
    });
  } catch (error: unknown) {
    const name = (error as { name?: string })?.name || '';
    if (name === 'TimeoutError' || name === 'AbortError') {
      throw new Error('Öneri süresi doldu. Model yanıtı zamanında gelmedi.');
    }
    throw new Error('Öneri akışı başlatılamadı.');
  }

  if (!response.ok || !response.body) {
    throw new Error('Öneri akışı başlatılamadı.');
  }

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = '';
  let result: GrcRow | null = null;
  let streamError = '';

  const consume = (chunk: string) => {
    buffer += chunk.replace(/\r\n/g, '\n');
    const parts = buffer.split('\n\n');
    buffer = parts.pop() || '';
    for (const part of parts) {
      const lines = part.split('\n');
      const eventName = lines.find((line) => line.startsWith('event:'))?.slice(6).trim() || 'message';
      const dataLine = lines.filter((line) => line.startsWith('data:')).map((line) => line.slice(5).trim()).join('');
      if (!dataLine) continue;
      let payload: Record<string, unknown>;
      try {
        payload = JSON.parse(dataLine) as Record<string, unknown>;
      } catch {
        continue;
      }
      if (eventName === 'log') {
        onLog({
          at: new Date().toLocaleTimeString('tr-TR', { hour12: false }),
          message: String(payload.message || ''),
        });
      } else if (eventName === 'done') {
        result = payload as GrcRow;
      } else if (eventName === 'error') {
        streamError = String(payload.messageTr || payload.message || 'Öneri üretilemedi.');
      }
    }
  };

  try {
    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      consume(decoder.decode(value, { stream: true }));
    }
    consume(decoder.decode());
  } catch (error: unknown) {
    const name = (error as { name?: string })?.name || '';
    if (name === 'TimeoutError' || name === 'AbortError') {
      throw new Error('Öneri süresi doldu. Model yanıtı zamanında gelmedi.');
    }
    throw new Error('Öneri akışı kesildi.');
  }

  if (streamError) throw new Error(streamError);
  if (!result) throw new Error('Öneri yanıtı alınamadı.');
  return result;
}

export async function grcIcAiAccept(oneriId: string, kabulJson?: string): Promise<GrcRow> {
  return (await fetchFromOperations('/api/v1/grc/ic-ai/accept', 'POST', { oneriId, kabulJson })) as GrcRow;
}

export async function grcIcAiReject(oneriId: string): Promise<GrcRow> {
  return (await fetchFromOperations('/api/v1/grc/ic-ai/reject', 'POST', { oneriId })) as GrcRow;
}
