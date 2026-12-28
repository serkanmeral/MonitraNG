import { fetchFromOperations } from '@/services/apiService';
import { diCreateMarkdown } from '@/services/documentIntelligenceService';
import { useAuthStore } from '@/stores/auth';
import { grcGet, grcId, grcProcessFolder, type GrcRow } from '@/composables/useGrcIc';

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
    const looseText = firstText(row.icerik, row.metin, row.text, row.maddetext, row.maddeText, row.madde_text);
    const maddeNo = firstText(row.maddeno, row.maddeNo, row.madde_no);
    const numbered = maddeNo ? `Madde ${maddeNo}` : '';
    return {
      kontrolAd: firstText(row.kontrolAd, row.baslik, row.ad, row.madde, numbered, looseText),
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

export type GrcIcAiReportItem = {
  kontrolAd: string;
  kontrolAciklama: string;
  aksiyonAciklama: string;
  rapor: string;
};

export type GrcIcAiReportDraft = {
  baslik: string;
  ozet: string;
  maddeler: GrcIcAiReportItem[];
};

export function grcIcAiReportMarkdown(draft: GrcIcAiReportDraft, meta?: { kaynak?: string; zaman?: string }): string {
  const lines = [
    `# ${draft.baslik.trim() || 'Eksiklik raporu'}`,
    '',
    'Bu metin iç kontrol eksiklik raporudur. Denetim kanıtı değildir.',
  ];
  if (meta?.kaynak) lines.push('', `Kaynak: ${meta.kaynak}`);
  if (meta?.zaman) lines.push(`Zaman: ${meta.zaman}`);
  lines.push('', '## Özet', '', draft.ozet.trim() || 'Özet yok.', '', '## Maddeler', '');
  if (!draft.maddeler.length) {
    lines.push('Madde yok.');
  } else {
    draft.maddeler.forEach((item, index) => {
      const title = item.kontrolAd.trim() || item.kontrolAciklama.trim() || `Madde ${index + 1}`;
      lines.push(`### ${index + 1}. ${title}`, '');
      if (item.kontrolAciklama.trim()) lines.push(item.kontrolAciklama.trim(), '');
      if (item.aksiyonAciklama.trim()) lines.push(`Önerilen iş: ${item.aksiyonAciklama.trim()}`, '');
      if (item.rapor.trim()) lines.push(`Belgeleme: ${item.rapor.trim()}`, '');
    });
  }
  return lines.join('\n').trim() + '\n';
}

export function grcIcAiDownloadReport(filename: string, content: string) {
  const blob = new Blob([content], { type: 'text/markdown;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

async function resolveReportProcess(kaynakTuru: string, kaynakId: string): Promise<{ id: string; kod: string; ad: string }> {
  let processId = '';
  if (kaynakTuru === 'surec') processId = kaynakId;
  if (kaynakTuru === 'kontrol') {
    const control = await grcGet('grc_kontroller', kaynakId);
    processId = grcId(control.surecId);
  }
  if (kaynakTuru === 'bulgu') {
    const finding = await grcGet('grc_ic_bulgular', kaynakId);
    processId = grcId(finding.surecId);
  }
  if (kaynakTuru === 'risk') {
    const risk = await grcGet('grc_riskler', kaynakId);
    processId = grcId(risk.surecId);
  }
  if (!processId) return { id: '', kod: '', ad: '' };
  const process = await grcGet('grc_surecler', processId);
  return {
    id: processId,
    kod: String(process.kod || '').trim(),
    ad: String(process.ad || '').trim(),
  };
}

export async function grcIcAiPublishReport(
  kaynakTuru: string,
  kaynakId: string,
  draft: GrcIcAiReportDraft,
): Promise<{ markdown: string; filename: string; pageId: string; processKod: string }> {
  const process = await resolveReportProcess(kaynakTuru, kaynakId);
  const stamp = new Date().toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
  const kaynak = [process.kod, process.ad].filter(Boolean).join(' ') || `${kaynakTuru} ${kaynakId}`;
  const markdown = grcIcAiReportMarkdown(draft, { kaynak, zaman: stamp });
  const safeKod = (process.kod || 'GRC').replace(/[^\w.-]+/g, '_');
  const filename = `eksiklik-raporu-${safeKod}.md`;
  let pageId = '';
  if (process.kod) {
    const folder = await grcProcessFolder(process.kod, true);
    if (folder.id) {
      const created = await diCreateMarkdown({
        parentId: folder.id,
        title: `${draft.baslik.trim() || 'Eksiklik raporu'} — ${process.kod}`,
        content: markdown,
        description: 'İç kontrol eksiklik raporu. Denetim kanıtı değildir.',
        isDraft: false,
      });
      pageId = created.id;
    }
  }
  return { markdown, filename, pageId, processKod: process.kod };
}
