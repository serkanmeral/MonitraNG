export type AfEmbeddedChrome = {
  locale?: 'tr';
  hideCards?: boolean;
  hideFormInfo?: boolean;
  chipFields?: string[];
  closeInsteadOfDelete?: boolean;
  hideDelete?: boolean;
  hideCreate?: boolean;
};

const STATUS_FORMS = new Set([
  'grc-ic-bulgu-durumlari-form',
  'grc-ic-aksiyon-durumlari-form',
  'grc-id-bulgu-durumlari-form',
  'grc-id-aksiyon-durumlari-form',
  'grc-risk-aksiyon-durumlari-form',
]);

const SINGLETON_FORMS = new Set([
  'grc-ic-bildirim-ayarlari-form',
  'grc-id-bildirim-ayarlari-form',
  'grc-risk-bildirim-ayarlari-form',
]);

export const AF_RENK_LABEL: Record<string, string> = {
  success: 'Yeşil',
  info: 'Mavi',
  warning: 'Turuncu',
  error: 'Kırmızı',
};

export function grcTanimChrome(formCode: string): AfEmbeddedChrome {
  const status = STATUS_FORMS.has(formCode);
  const singleton = SINGLETON_FORMS.has(formCode);
  return {
    locale: 'tr',
    hideCards: true,
    hideFormInfo: true,
    chipFields: status ? ['kod', 'durum'] : ['durum', 'renk'],
    closeInsteadOfDelete: status,
    hideDelete: singleton,
    hideCreate: singleton,
  };
}

export function afChromeLabel(fieldName: string, value: unknown, fallback: string): string {
  const raw = String(value ?? '').trim();
  if (fieldName === 'renk') return AF_RENK_LABEL[raw] || fallback || raw;
  if (raw === 'acik' || raw === 'açık') return 'Açık';
  if (raw === 'kapali' || raw === 'kapalı') return 'Kapalı';
  if (raw === 'kismen' || raw === 'kısmen') return 'Kısmen Kapalı';
  if (raw === 'talep') return 'Kapanış talebi';
  if (raw === 'aktif') return 'Aktif';
  if (raw === 'pasif') return 'Pasif';
  return fallback || raw;
}

export function afChromeTone(fieldName: string, value: unknown, label: string): string {
  const raw = String(value ?? '').trim();
  if (fieldName === 'renk' && raw) return raw;
  const text = `${raw} ${label}`.toLocaleLowerCase('tr');
  if (text.includes('kritik') || text.includes('yüksek') || text.includes('red')) return 'error';
  if (text.includes('kismen') || text.includes('kısmen') || text.includes('talep') || text.includes('orta')) return 'warning';
  if (text.includes('kapali') || text.includes('kapalı') || text.includes('aktif') || text.includes('düşük') || text.includes('dusuk')) return 'success';
  if (text.includes('acik') || text.includes('açık') || text.includes('pasif')) return 'info';
  return 'secondary';
}
