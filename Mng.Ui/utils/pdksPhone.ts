const DB_NAME = 'monitrang-passage';
const STORE = 'vault';
const RECORD = 'phone';
const LOCAL_KEY = 'monitrang-passage.phone';

export type PhoneVault = {
  publicKey: string;
  /** PKCS#8, base64. Safari restores this string. The CryptoKey stays in memory. */
  privateKeyPkcs8: string;
  /** Older vaults stored a non-extractable CryptoKey. Kept only when no PKCS#8 exists. */
  privateKey?: CryptoKey;
  accessToken: string;
  refreshToken: string;
  domain: string;
};

type VaultRecord = {
  id: string;
  publicKey: string;
  privateKeyPkcs8?: string;
  privateKey?: CryptoKey;
  accessToken?: string;
  refreshToken?: string;
  domain?: string;
};

export type DeviceView = {
  status: string;
  personName?: string | null;
  photoRequired?: boolean;
};

export type PassagePreview = {
  status: string;
  message?: string | null;
  locationTitle?: string | null;
  doorTitle?: string | null;
  personName?: string | null;
  direction?: string | null;
  breakAction?: string | null;
  photoRequired?: boolean;
  confirmEarlyExit?: boolean;
  expectedExit?: string | null;
};

export type PassageResult = {
  result: string;
  rejectReason?: string | null;
  direction?: string | null;
  occurredAt?: string | null;
  displayName?: string | null;
  doorTitle?: string | null;
  greeting?: string | null;
  message?: string | null;
};

type TokenPayload = {
  accessToken?: string;
  refreshToken?: string;
  error?: string;
  errorDescription?: string;
};

function database(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, 1);
    request.onupgradeneeded = () => {
      const db = request.result;
      if (!db.objectStoreNames.contains(STORE)) {
        db.createObjectStore(STORE, { keyPath: 'id' });
      }
    };
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

function vaultFromRow(row: VaultRecord | undefined): PhoneVault | null {
  const pkcs8 = typeof row?.privateKeyPkcs8 === 'string' ? row.privateKeyPkcs8.trim() : '';
  const legacy = !pkcs8 && row?.privateKey ? row.privateKey : undefined;
  if (!row?.publicKey || (!pkcs8 && !legacy)) return null;
  return {
    publicKey: row.publicKey,
    privateKeyPkcs8: pkcs8,
    privateKey: legacy,
    accessToken: row.accessToken || '',
    refreshToken: row.refreshToken || '',
    domain: row.domain || '',
  };
}

function readLocalPhone(): PhoneVault | null {
  try {
    const raw = localStorage.getItem(LOCAL_KEY);
    if (!raw) return null;
    const row = JSON.parse(raw) as VaultRecord;
    const phone = vaultFromRow(row);
    return phone?.privateKeyPkcs8 ? phone : null;
  } catch {
    return null;
  }
}

function writeLocalPhone(phone: PhoneVault): boolean {
  const pkcs8 = phone.privateKeyPkcs8.trim();
  if (!phone.publicKey || !pkcs8) return false;
  try {
    const row: VaultRecord = {
      id: RECORD,
      publicKey: phone.publicKey,
      privateKeyPkcs8: pkcs8,
      accessToken: phone.accessToken,
      refreshToken: phone.refreshToken,
      domain: phone.domain,
    };
    localStorage.setItem(LOCAL_KEY, JSON.stringify(row));
    return true;
  } catch {
    return false;
  }
}

function clearLocalPhone(): void {
  try {
    localStorage.removeItem(LOCAL_KEY);
  } catch {
    /* private mode can reject storage */
  }
}

async function readIndexedPhone(): Promise<PhoneVault | null> {
  const db = await database();
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE, 'readonly');
    const request = tx.objectStore(STORE).get(RECORD);
    request.onsuccess = () => resolve(vaultFromRow(request.result as VaultRecord | undefined));
    request.onerror = () => reject(request.error);
  });
}

async function writeIndexedPhone(phone: PhoneVault): Promise<void> {
  const db = await database();
  const pkcs8 = phone.privateKeyPkcs8.trim();
  const row: VaultRecord = {
    id: RECORD,
    publicKey: phone.publicKey,
    privateKeyPkcs8: pkcs8,
    accessToken: phone.accessToken,
    refreshToken: phone.refreshToken,
    domain: phone.domain,
  };
  if (!pkcs8 && phone.privateKey) row.privateKey = phone.privateKey;
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE, 'readwrite');
    tx.objectStore(STORE).put(row);
    tx.oncomplete = () => resolve();
    tx.onerror = () => reject(tx.error);
  });
}

async function clearIndexedPhone(): Promise<void> {
  const db = await database();
  return new Promise((resolve, reject) => {
    const tx = db.transaction(STORE, 'readwrite');
    tx.objectStore(STORE).delete(RECORD);
    tx.oncomplete = () => resolve();
    tx.onerror = () => reject(tx.error);
  });
}

function requestPersistentStorage(): void {
  try {
    void navigator.storage?.persist?.();
  } catch {
    /* Safari may refuse before a user gesture */
  }
}

export async function readPhone(): Promise<PhoneVault | null> {
  let indexed: PhoneVault | null = null;
  try {
    indexed = await readIndexedPhone();
  } catch {
    indexed = null;
  }
  if (indexed?.privateKeyPkcs8) {
    writeLocalPhone(indexed);
    return indexed;
  }
  const local = readLocalPhone();
  if (local) {
    try {
      await writeIndexedPhone(local);
    } catch {
      /* the local copy is enough for the next open */
    }
    return local;
  }
  return indexed;
}

export async function writePhone(phone: PhoneVault): Promise<void> {
  const localOk = writeLocalPhone(phone);
  let indexedOk = false;
  try {
    await writeIndexedPhone(phone);
    indexedOk = true;
  } catch {
    indexedOk = false;
  }
  if (!localOk && !indexedOk) throw new Error('Telefon kaydı yazılamadı.');
  requestPersistentStorage();
}

export async function clearPhone(): Promise<void> {
  clearLocalPhone();
  try {
    await clearIndexedPhone();
  } catch {
    /* local copy is already gone */
  }
}

export async function createPhoneKey(): Promise<{ publicKey: string; privateKeyPkcs8: string }> {
  const pair = await crypto.subtle.generateKey(
    { name: 'ECDSA', namedCurve: 'P-256' },
    true,
    ['sign'],
  );
  const spki = new Uint8Array(await crypto.subtle.exportKey('spki', pair.publicKey));
  const pkcs8 = new Uint8Array(await crypto.subtle.exportKey('pkcs8', pair.privateKey));
  const privateKeyPkcs8 = bytesToBase64(pkcs8);
  pkcs8.fill(0);
  return { publicKey: bytesToBase64(spki), privateKeyPkcs8 };
}

async function importPkcs8(pkcs8: string): Promise<CryptoKey> {
  return crypto.subtle.importKey(
    'pkcs8',
    base64ToBytes(pkcs8),
    { name: 'ECDSA', namedCurve: 'P-256' },
    false,
    ['sign'],
  );
}

export async function signNonce(phone: PhoneVault, nonce: string): Promise<string> {
  const privateKey = phone.privateKeyPkcs8.trim()
    ? await importPkcs8(phone.privateKeyPkcs8)
    : phone.privateKey;
  if (!privateKey) throw new Error('Anahtar yok.');
  const signed = new Uint8Array(await crypto.subtle.sign(
    { name: 'ECDSA', hash: 'SHA-256' },
    privateKey,
    new TextEncoder().encode(nonce),
  ));
  return bytesToBase64(signed);
}

export function readPassageNonce(text: string, origin: string): string | null {
  const trimmed = text.trim();
  if (!trimmed) return null;
  let url: URL;
  try {
    url = new URL(trimmed);
  } catch {
    return null;
  }
  if (url.origin !== origin || !url.pathname.endsWith('/gecis')) return null;
  const nonce = url.searchParams.get('n')?.trim() ?? '';
  return nonce || null;
}

export function tokenLeftSeconds(token: string): number {
  try {
    const part = token.split('.')[1] || '';
    const json = JSON.parse(atob(part.replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: number };
    return (json.exp || 0) - Math.floor(Date.now() / 1000);
  } catch {
    return 0;
  }
}

export function domainFromToken(token: string): string {
  try {
    const part = token.split('.')[1] || '';
    const json = JSON.parse(atob(part.replace(/-/g, '+').replace(/_/g, '/'))) as {
      domain_name?: string;
      domainName?: string;
    };
    return json.domain_name || json.domainName || '';
  } catch {
    return '';
  }
}

export async function loginPassage(username: string, password: string, domain: string): Promise<{
  accessToken: string;
  refreshToken: string;
}> {
  const body: { username: string; password: string; domain?: string } = { username, password };
  if (domain) body.domain = domain;
  const response = await fetch('/api/auth/token', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  const payload = await readJson<TokenPayload>(response);
  if (!response.ok || !payload.accessToken || !payload.refreshToken) {
    throw new Error(payload.errorDescription || payload.error || 'Giriş başarısız.');
  }
  return { accessToken: payload.accessToken, refreshToken: payload.refreshToken };
}

export async function refreshPassage(refreshToken: string, domain: string): Promise<{
  accessToken: string;
  refreshToken: string;
}> {
  const response = await fetch('/api/keeper/auth/refresh', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken, domain }),
  });
  const payload = await readJson<TokenPayload>(response);
  if (!response.ok || !payload.accessToken || !payload.refreshToken) {
    throw new Error('Oturum kapandı. Yeniden giriş yapın.');
  }
  return { accessToken: payload.accessToken, refreshToken: payload.refreshToken };
}

export async function enrollPhone(accessToken: string, publicKey: string): Promise<DeviceView> {
  const response = await fetch('/api/keeper/auth/device', {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${accessToken}`,
    },
    body: JSON.stringify({ publicKey }),
  });
  return readDevice(response);
}

export async function readPhoneStatus(accessToken: string, publicKey: string): Promise<DeviceView> {
  const response = await fetch(`/api/keeper/auth/device?publicKey=${encodeURIComponent(publicKey)}`, {
    headers: { Authorization: `Bearer ${accessToken}` },
  });
  return readDevice(response);
}

export async function previewPassage(extensionsBase: string, accessToken: string, publicKey: string, nonce: string): Promise<PassagePreview> {
  const response = await fetch(`${extensionsBase}/api/v1/pdks/passages/preview`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${accessToken}`,
    },
    body: JSON.stringify({ nonce, publicKey }),
  });
  const payload = await readJson<PassagePreview>(response);
  if (!response.ok) {
    throw new Error(payload.message || 'Kod ayrılamadı.');
  }
  return payload;
}

export async function confirmPassage(
  extensionsBase: string,
  accessToken: string,
  publicKey: string,
  nonce: string,
  signature: string,
  photo?: string | null,
  action?: string | null,
): Promise<PassageResult> {
  const response = await fetch(`${extensionsBase}/api/v1/pdks/passages/confirm`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${accessToken}`,
    },
    body: JSON.stringify({ nonce, publicKey, signature, photo: photo || undefined, action: action || undefined }),
  });
  const payload = await readJson<PassageResult>(response);
  if (!response.ok) {
    throw new Error(payload.message || 'Geçiş kaydedilemedi.');
  }
  return payload;
}

async function readDevice(response: Response): Promise<DeviceView> {
  const payload = await readJson<DeviceView & TokenPayload>(response);
  if (!response.ok) {
    throw new Error(payload.errorDescription || payload.error || 'Anahtar okunamadı.');
  }
  return payload;
}

async function readJson<T>(response: Response): Promise<T> {
  const text = await response.text();
  if (!text) return {} as T;
  return JSON.parse(text) as T;
}

function bytesToBase64(bytes: Uint8Array): string {
  let binary = '';
  const size = 0x8000;
  for (let index = 0; index < bytes.length; index += size) {
    binary += String.fromCharCode(...bytes.subarray(index, index + size));
  }
  return btoa(binary);
}

function base64ToBytes(value: string): ArrayBuffer {
  const binary = atob(value);
  const bytes = new Uint8Array(binary.length);
  for (let index = 0; index < binary.length; index += 1) bytes[index] = binary.charCodeAt(index);
  return bytes.buffer;
}
