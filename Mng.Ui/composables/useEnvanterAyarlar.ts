import { fetchFromDataGateway } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';
import { userHasManagerRole } from '@/utils/authRoles';

const DATASET = 'zimmet_ayarlar';
const KEY = 'ayar';

export type EnvanterAyarlarRow = {
  id: string;
  groups: string[];
};

function rowsOf(payload: unknown): any[] {
  if (Array.isArray(payload)) return payload;
  if (payload && typeof payload === 'object') {
    const record = payload as Record<string, unknown>;
    for (const key of ['data', 'items', 'Items']) {
      if (Array.isArray(record[key])) return record[key] as any[];
    }
  }
  return [];
}

function groupNames(value: unknown): string[] {
  const source = Array.isArray(value) ? value : value ? [value] : [];
  const names: string[] = [];
  const seen = new Set<string>();
  for (const item of source) {
    const name = String(item ?? '').trim();
    const key = name.toLocaleLowerCase('tr-TR');
    if (!name || seen.has(key)) continue;
    seen.add(key);
    names.push(name);
  }
  return names;
}

export async function loadEnvanterAyarlar(): Promise<EnvanterAyarlarRow> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${DATASET}?limit=5&expand=false&filter=${encodeURIComponent(`tekil:eq:${KEY}`)}`,
    'GET',
  );
  const row = rowsOf(payload)[0];
  return {
    id: String(row?.__dataId || row?.dataId || row?.id || ''),
    groups: groupNames(row?.yonetimGruplari),
  };
}

export async function saveEnvanterAyarlar(id: string, groups: string[]): Promise<string> {
  const body = { tekil: KEY, yonetimGruplari: groupNames(groups) };
  if (id) {
    await fetchFromDataGateway(`/api/v1/data/${DATASET}/${encodeURIComponent(id)}`, 'PUT', body);
    return id;
  }
  const created = await fetchFromDataGateway(`/api/v1/data/${DATASET}`, 'POST', body);
  const row = Array.isArray(created) ? created[0] : created;
  return String(row?.__dataId || row?.dataId || row?.id || '');
}

export function seesAllEnvanterRecords(groupNamesOnFile: string[]): boolean {
  const auth = useAuthStore();
  if (userHasManagerRole(auth.userInfo)) return true;
  const own = new Set((auth.userGroups || []).map((group) => String(group).trim().toLocaleLowerCase('tr-TR')));
  return groupNamesOnFile.some((name) => own.has(name.trim().toLocaleLowerCase('tr-TR')));
}
