import { randomBytes, timingSafeEqual } from 'node:crypto';

export type CaptureLine = { label: string; value: string };

export type CaptureStatus = 'waiting' | 'opened' | 'uploading' | 'done' | 'cancelled' | 'expired';

export type CaptureSession = {
  code: string;
  cancelKey: string;
  accessToken: string;
  datasetName: string;
  dataId: string;
  folderId: string;
  relationType: string;
  lines: CaptureLine[];
  expiresAt: number;
  maxFiles: number;
  uploaded: number;
  resourceIds: string[];
  status: CaptureStatus;
  doneKeptUntil: number;
};

const sessions = new Map<string, CaptureSession>();

const TTL_MS = 10 * 60 * 1000;
const KEEP_MS = 3 * 60 * 1000;

export const CAPTURE_MAX_FILES = 8;
export const CAPTURE_MAX_BYTES = 10 * 1024 * 1024;

function secret(): string {
  return randomBytes(24).toString('base64url');
}

export function sweepCaptureSessions(now = Date.now()): void {
  for (const [code, session] of sessions) {
    if (session.status === 'done' || session.status === 'cancelled' || session.status === 'expired') {
      if (session.doneKeptUntil <= now) sessions.delete(code);
      continue;
    }
    if (session.expiresAt <= now) {
      session.status = 'expired';
      session.doneKeptUntil = now + 60_000;
    }
  }
}

export function createCaptureSession(input: {
  accessToken: string;
  datasetName: string;
  dataId: string;
  folderId: string;
  relationType: string;
  lines: CaptureLine[];
}): CaptureSession {
  sweepCaptureSessions();
  const session: CaptureSession = {
    code: secret(),
    cancelKey: secret(),
    accessToken: input.accessToken,
    datasetName: input.datasetName,
    dataId: input.dataId,
    folderId: input.folderId,
    relationType: input.relationType,
    lines: input.lines,
    expiresAt: Date.now() + TTL_MS,
    maxFiles: CAPTURE_MAX_FILES,
    uploaded: 0,
    resourceIds: [],
    status: 'waiting',
    doneKeptUntil: 0,
  };
  sessions.set(session.code, session);
  return session;
}

export function getCaptureSession(code: string): CaptureSession | null {
  sweepCaptureSessions();
  const session = sessions.get(code.trim());
  return session ?? null;
}

export function keysMatch(left: string, right: string): boolean {
  const a = Buffer.from(left);
  const b = Buffer.from(right);
  if (a.length === 0 || a.length !== b.length) return false;
  return timingSafeEqual(a, b);
}

export function liveStatus(session: CaptureSession, now = Date.now()): CaptureStatus {
  if (session.status === 'done' || session.status === 'cancelled' || session.status === 'expired') {
    return session.status;
  }
  if (session.expiresAt <= now) return 'expired';
  return session.status;
}

export function markCaptureOpened(session: CaptureSession): void {
  if (liveStatus(session) === 'waiting') session.status = 'opened';
}

export function publicCaptureView(session: CaptureSession) {
  const status = liveStatus(session);
  return {
    status,
    expiresAt: new Date(session.expiresAt).toISOString(),
    remaining: Math.max(0, session.maxFiles - session.uploaded),
    lines: session.lines,
  };
}

export function desktopCaptureView(session: CaptureSession) {
  return {
    status: liveStatus(session),
    expiresAt: new Date(session.expiresAt).toISOString(),
    uploaded: session.uploaded,
    remaining: Math.max(0, session.maxFiles - session.uploaded),
    resourceIds: [...session.resourceIds],
  };
}

export function closeCaptureSession(session: CaptureSession, status: 'done' | 'cancelled'): void {
  session.status = status;
  session.doneKeptUntil = Date.now() + KEEP_MS;
}

export type PhotoKind = { ext: 'jpg' | 'png' | 'webp' | 'heic'; mime: string };

export function sniffPhoto(bytes: Uint8Array): PhotoKind | null {
  if (bytes.length >= 3 && bytes[0] === 0xff && bytes[1] === 0xd8 && bytes[2] === 0xff) {
    return { ext: 'jpg', mime: 'image/jpeg' };
  }
  if (
    bytes.length >= 8
    && bytes[0] === 0x89
    && bytes[1] === 0x50
    && bytes[2] === 0x4e
    && bytes[3] === 0x47
  ) {
    return { ext: 'png', mime: 'image/png' };
  }
  if (bytes.length >= 12 && bytes[0] === 0x52 && bytes[1] === 0x49 && bytes[2] === 0x46 && bytes[3] === 0x46) {
    const tag = String.fromCharCode(bytes[8], bytes[9], bytes[10], bytes[11]);
    if (tag === 'WEBP') return { ext: 'webp', mime: 'image/webp' };
  }
  if (bytes.length >= 12 && bytes[4] === 0x66 && bytes[5] === 0x74 && bytes[6] === 0x79 && bytes[7] === 0x70) {
    const brand = String.fromCharCode(bytes[8], bytes[9], bytes[10], bytes[11]).toLowerCase();
    if (brand === 'heic' || brand === 'heif' || brand === 'mif1' || brand === 'msf1') {
      return { ext: 'heic', mime: 'image/heic' };
    }
  }
  return null;
}

export function photoFileName(ext: string): string {
  const now = new Date();
  const pad = (value: number) => String(value).padStart(2, '0');
  const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
  const suffix = randomBytes(3).toString('hex');
  return `foto-${stamp}-${suffix}.${ext}`;
}
