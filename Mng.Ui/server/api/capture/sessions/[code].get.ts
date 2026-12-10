import { getHeader } from 'h3';
import {
  desktopCaptureView,
  getCaptureSession,
  keysMatch,
  markCaptureOpened,
  publicCaptureView,
} from '../../../utils/captureSessions';

export default defineEventHandler((event) => {
  const code = getRouterParam(event, 'code')?.trim() || '';
  const session = code ? getCaptureSession(code) : null;
  if (!session) {
    throw createError({ statusCode: 404, statusMessage: 'Bu kodun süresi doldu.' });
  }

  const key = getHeader(event, 'x-capture-key')?.trim() || '';
  if (key && keysMatch(key, session.cancelKey)) {
    return desktopCaptureView(session);
  }

  markCaptureOpened(session);
  return publicCaptureView(session);
});
