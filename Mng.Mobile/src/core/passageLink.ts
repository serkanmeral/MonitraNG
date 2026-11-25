export function readPassageNonce(text: string, serverOrigin: string): string | null {
  const trimmed = text.trim();
  if (!trimmed) {
    return null;
  }
  let url: URL;
  try {
    url = new URL(trimmed);
  } catch {
    return null;
  }
  if (url.origin !== serverOrigin || !url.pathname.endsWith('/gecis')) {
    return null;
  }
  const nonce = url.searchParams.get('n')?.trim() ?? '';
  return nonce || null;
}
