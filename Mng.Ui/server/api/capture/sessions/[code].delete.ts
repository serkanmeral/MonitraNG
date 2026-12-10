import { getHeader } from 'h3';
import { closeCaptureSession, getCaptureSession, keysMatch, liveStatus } from '../../../utils/captureSessions';

export default defineEventHandler((event) => {
  const code = getRouterParam(event, 'code')?.trim() || '';
  const session = code ? getCaptureSession(code) : null;
  if (!session) return { ok: true };

  const key = getHeader(event, 'x-capture-key')?.trim() || '';
  if (!key || !keysMatch(key, session.cancelKey)) {
    throw createError({ statusCode: 403, statusMessage: 'Kod kapatılamadı.' });
  }
  if (liveStatus(session) !== 'done') closeCaptureSession(session, 'cancelled');
  return { ok: true };
});
