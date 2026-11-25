import { Platform } from 'react-native';

import { readDeviceSecrets, writeDeviceSecrets } from './deviceVault';
import { readServerOrigin } from './serverAddressStore';

export type DeviceStatus = 'none' | 'pending' | 'valid' | 'unknown';

export type DeviceStatusView = {
  status: DeviceStatus;
  personName: string | null;
};

export type ShellModule = {
  key: string;
  title: string;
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
};

export type PassageResult = {
  result: string;
  rejectReason?: string | null;
  direction?: string | null;
  doorTitle?: string | null;
  greeting?: string | null;
  message?: string | null;
};

export type SessionTokens = {
  accessToken: string;
  refreshToken: string;
  domain: string;
};

type TokenPayload = {
  accessToken?: string;
  refreshToken?: string;
  error?: string;
  errorDescription?: string;
};

function usesLocalProxy(): boolean {
  return Platform.OS === 'web' && typeof window !== 'undefined' && window.location.hostname === 'localhost';
}

function requestUrl(origin: string, path: string): string {
  if (usesLocalProxy()) {
    return `${window.location.origin}/monitra-proxy${path}`;
  }
  return `${origin}${path}`;
}

function requestHeaders(origin: string, headers: Record<string, string> = {}): Record<string, string> {
  if (!usesLocalProxy()) {
    return headers;
  }
  return { ...headers, 'X-Monitra-Server': origin };
}

function keeperPath(path: string): string {
  return `/api/keeper/${path}`;
}

function extensionsPath(path: string): string {
  return `/extensions/api/v1/pdks/${path}`;
}

async function readError(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { error?: string; errorDescription?: string };
    return body.errorDescription || body.error || 'İstek başarısız.';
  } catch {
    return 'İstek başarısız.';
  }
}

export async function login(username: string, password: string, domain: string): Promise<SessionTokens> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const body: { username: string; password: string; domain?: string } = {
    username: username.trim(),
    password,
  };
  if (domain.trim()) {
    body.domain = domain.trim();
  }
  const response = await fetch(requestUrl(origin, '/api/auth/token'), {
    method: 'POST',
    headers: requestHeaders(origin, { 'Content-Type': 'application/json' }),
    body: JSON.stringify(body),
  });
  const payload = (await response.json()) as TokenPayload;
  if (!response.ok || !payload.accessToken || !payload.refreshToken) {
    throw new Error(payload.errorDescription || payload.error || 'Giriş başarısız.');
  }
  return {
    accessToken: payload.accessToken,
    refreshToken: payload.refreshToken,
    domain: domain.trim() || username.trim().split('@')[0] || '',
  };
}

export async function enrollDevice(accessToken: string, publicKey: string): Promise<DeviceStatusView> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const response = await fetch(requestUrl(origin, keeperPath('auth/device')), {
    method: 'POST',
    headers: requestHeaders(origin, {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${accessToken}`,
    }),
    body: JSON.stringify({ publicKey }),
  });
  if (!response.ok) {
    throw new Error(await readError(response));
  }
  return (await response.json()) as DeviceStatusView;
}

export async function readDeviceStatus(accessToken: string, publicKey: string): Promise<DeviceStatusView> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const response = await fetch(
    `${requestUrl(origin, keeperPath('auth/device'))}?publicKey=${encodeURIComponent(publicKey)}`,
    { headers: requestHeaders(origin, { Authorization: `Bearer ${accessToken}` }) },
  );
  if (!response.ok) {
    throw new Error(await readError(response));
  }
  return (await response.json()) as DeviceStatusView;
}

export async function listModules(accessToken: string): Promise<ShellModule[]> {
  try {
    const origin = await readServerOrigin();
    if (!origin) {
      return [];
    }
    const response = await fetch(requestUrl(origin, keeperPath('auth/modules')), {
      headers: requestHeaders(origin, { Authorization: `Bearer ${accessToken}` }),
    });
    if (!response.ok) {
      return [];
    }
    const payload = (await response.json()) as { modules?: ShellModule[] };
    return Array.isArray(payload.modules) ? payload.modules.filter((item) => item.key && item.title) : [];
  } catch {
    return [];
  }
}

export class SessionExpiredError extends Error {
  constructor() {
    super('Oturum kapandı. Yeniden giriş yapın.');
    this.name = 'SessionExpiredError';
  }
}

export async function refreshSession(refreshToken: string, domain: string): Promise<SessionTokens> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const response = await fetch(requestUrl(origin, keeperPath('auth/refresh')), {
    method: 'POST',
    headers: requestHeaders(origin, { 'Content-Type': 'application/json' }),
    body: JSON.stringify({ refreshToken, domain }),
  });
  const payload = (await response.json()) as TokenPayload;
  if (!response.ok || !payload.accessToken || !payload.refreshToken) {
    throw new SessionExpiredError();
  }
  return {
    accessToken: payload.accessToken,
    refreshToken: payload.refreshToken,
    domain,
  };
}

function tokenLeftSeconds(token: string): number {
  try {
    const part = token.split('.')[1] || '';
    const json = JSON.parse(atob(part.replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: number };
    return (json.exp || 0) - Math.floor(Date.now() / 1000);
  } catch {
    return 0;
  }
}

async function usableToken(accessToken: string): Promise<string> {
  if (tokenLeftSeconds(accessToken) > 30) {
    return accessToken;
  }
  const secrets = await readDeviceSecrets();
  if (!secrets) {
    return accessToken;
  }
  const renewed = await refreshSession(secrets.refreshToken, secrets.domain);
  await writeDeviceSecrets({ ...secrets, accessToken: renewed.accessToken, refreshToken: renewed.refreshToken });
  return renewed.accessToken;
}

export async function previewPassage(accessToken: string, publicKey: string, nonce: string): Promise<PassagePreview> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const token = await usableToken(accessToken);
  const response = await fetch(requestUrl(origin, extensionsPath('passages/preview')), {
    method: 'POST',
    headers: requestHeaders(origin, {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
    }),
    body: JSON.stringify({ nonce, publicKey }),
  });
  const text = await response.text();
  const payload = text ? (JSON.parse(text) as PassagePreview) : { status: 'offline', message: 'Bağlantı yok.' };
  if (!response.ok) {
    throw new Error(payload.message || 'Kod ayrılamadı.');
  }
  return payload;
}

export async function confirmPassage(
  accessToken: string,
  publicKey: string,
  nonce: string,
  signature: string,
  photo?: string | null,
  action?: string | null,
): Promise<PassageResult> {
  const origin = await readServerOrigin();
  if (!origin) {
    throw new Error('Sunucu adresi yok.');
  }
  const token = await usableToken(accessToken);
  const response = await fetch(requestUrl(origin, extensionsPath('passages/confirm')), {
    method: 'POST',
    headers: requestHeaders(origin, {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
    }),
    body: JSON.stringify({ nonce, publicKey, signature, photo: photo || undefined, action: action || undefined }),
  });
  const text = await response.text();
  const payload = text
    ? (JSON.parse(text) as PassageResult)
    : { result: 'rejected', message: 'Bağlantı yok.' };
  if (!response.ok) {
    throw new Error(payload.message || 'Geçiş kaydedilemedi.');
  }
  return payload;
}
