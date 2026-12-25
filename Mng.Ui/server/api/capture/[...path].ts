import { getCookie, getHeader, getRequestURL, readRawBody, setResponseHeader, setResponseStatus } from 'h3';

/** Local dev has no capture service. The phone opens the office host, so the session lives there. */
export default defineEventHandler(async (event) => {
  const config = useRuntimeConfig();
  const base = String(config.public.capturePublicBase || 'https://mng.ankarabt.com').replace(/\/$/, '');
  const url = getRequestURL(event);
  const target = `${base}${url.pathname}${url.search}`;
  const headers = new Headers();
  headers.set('accept', 'application/json');
  const authorization = getHeader(event, 'authorization');
  const token = getCookie(event, 'access_token')?.trim();
  if (authorization) headers.set('authorization', authorization);
  else if (token) headers.set('authorization', `Bearer ${token}`);
  const captureKey = getHeader(event, 'x-capture-key');
  if (captureKey) headers.set('x-capture-key', captureKey);
  const contentType = getHeader(event, 'content-type');
  if (contentType) headers.set('content-type', contentType);

  const method = event.method.toUpperCase();
  const response = await fetch(target, {
    method,
    headers,
    body: method === 'GET' || method === 'HEAD' ? undefined : await readRawBody(event),
  });
  setResponseStatus(event, response.status);
  const type = response.headers.get('content-type');
  if (type) setResponseHeader(event, 'content-type', type);
  const text = await response.text();
  if (type?.includes('json')) {
    try {
      return JSON.parse(text);
    } catch {
      return text;
    }
  }
  return text;
});
