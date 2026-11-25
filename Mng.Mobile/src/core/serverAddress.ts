export const defaultServerOrigin = 'https://mng.ankarabt.com';

export type ServerAddressError = 'empty' | 'notHttps' | 'incomplete';

export type ServerAddressParse =
  | { ok: true; origin: string }
  | { ok: false; error: ServerAddressError };

/** Accepts only an https URL with a host. Path and query are dropped. */
export function parseServerAddress(raw: string): ServerAddressParse {
  const text = raw.trim();
  if (text.length === 0) {
    return { ok: false, error: 'empty' };
  }

  let url: URL;
  try {
    url = new URL(text);
  } catch {
    if (text.toLowerCase().startsWith('https://')) {
      return { ok: false, error: 'incomplete' };
    }
    return { ok: false, error: 'notHttps' };
  }

  if (url.protocol !== 'https:') {
    return { ok: false, error: 'notHttps' };
  }
  if (url.hostname.length === 0 || url.username.length > 0 || url.password.length > 0) {
    return { ok: false, error: 'incomplete' };
  }

  return { ok: true, origin: url.origin };
}

export function serverAddressMessage(error: ServerAddressError): string {
  switch (error) {
    case 'empty':
      return 'Adres gerekli.';
    case 'notHttps':
      return 'Yalnızca https adresi kabul edilir.';
    case 'incomplete':
      return 'Adres eksik.';
  }
}
