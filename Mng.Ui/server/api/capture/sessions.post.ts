import { getCookie } from 'h3';
import { createCaptureSession } from '../../utils/captureSessions';

const ID_PATTERN = /^[A-Za-z0-9_.:-]{8,80}$/;
const DATASET_PATTERN = /^[A-Za-z][A-Za-z0-9_]{0,63}$/;
const RELATION_PATTERN = /^[a-z]{1,32}$/;

function cleanLine(raw: unknown): { label: string; value: string } | null {
  if (!raw || typeof raw !== 'object') return null;
  const row = raw as Record<string, unknown>;
  const label = typeof row.label === 'string' ? row.label.replace(/\s+/g, ' ').trim() : '';
  const value = typeof row.value === 'string' ? row.value.replace(/<[^>]*>/g, '').replace(/\s+/g, ' ').trim() : '';
  if (!label || !value || label.length > 40 || value.length > 160) return null;
  return { label, value };
}

export default defineEventHandler(async (event) => {
  const token = getCookie(event, 'access_token')?.trim() || '';
  if (!token) {
    throw createError({ statusCode: 401, statusMessage: 'Oturum bulunamadı.' });
  }

  const body = await readBody(event).catch(() => null);
  const row = body && typeof body === 'object' ? body as Record<string, unknown> : {};
  const datasetName = typeof row.datasetName === 'string' ? row.datasetName.trim() : '';
  const dataId = typeof row.dataId === 'string' ? row.dataId.trim() : '';
  const folderId = typeof row.folderId === 'string' ? row.folderId.trim() : '';
  const relationType = typeof row.relationType === 'string' && RELATION_PATTERN.test(row.relationType.trim())
    ? row.relationType.trim()
    : 'reference';
  const lines = Array.isArray(row.lines) ? row.lines.map(cleanLine).filter((line) => line !== null).slice(0, 6) : [];

  if (!DATASET_PATTERN.test(datasetName) || !ID_PATTERN.test(dataId) || !ID_PATTERN.test(folderId)) {
    throw createError({ statusCode: 400, statusMessage: 'Fotoğraf oturumu için satır ve klasör gerekir.' });
  }

  const config = useRuntimeConfig();
  const base = String(config.public.capturePublicBase || 'https://mng.ankarabt.com').replace(/\/$/, '');
  const session = createCaptureSession({
    accessToken: token,
    datasetName,
    dataId,
    folderId,
    relationType,
    lines,
  });

  return {
    code: session.code,
    cancelKey: session.cancelKey,
    url: `${base}/envanter/foto?n=${encodeURIComponent(session.code)}`,
    expiresAt: new Date(session.expiresAt).toISOString(),
  };
});
