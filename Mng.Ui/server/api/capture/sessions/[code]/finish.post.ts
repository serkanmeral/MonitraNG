import { closeCaptureSession, getCaptureSession, liveStatus } from '../../../../utils/captureSessions';

export default defineEventHandler((event) => {
  const code = getRouterParam(event, 'code')?.trim() || '';
  const session = code ? getCaptureSession(code) : null;
  if (!session) {
    throw createError({ statusCode: 404, statusMessage: 'Bu kodun süresi doldu.' });
  }
  const status = liveStatus(session);
  if (status === 'expired' || status === 'cancelled') {
    throw createError({ statusCode: 410, statusMessage: 'Bu kod artık fotoğraf kabul etmiyor.' });
  }
  if (status === 'done') return { ok: true, uploaded: session.uploaded };
  if (session.uploaded < 1) {
    throw createError({ statusCode: 400, statusMessage: 'Gönderilecek fotoğraf yok.' });
  }
  closeCaptureSession(session, 'done');
  return { ok: true, uploaded: session.uploaded };
});
