import { fetchFromDataGateway } from '@/services/apiService';

export const CRM_PRODUCT = 'CarbonIT';

type Row = Record<string, unknown>;

export function crmRows(payload: unknown): Row[] {
  if (Array.isArray(payload)) return payload as Row[];
  if (payload && typeof payload === 'object') {
    const row = payload as Row;
    for (const key of ['data', 'items', 'results']) {
      if (Array.isArray(row[key])) return row[key] as Row[];
    }
  }
  return [];
}

export function crmId(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (Array.isArray(value)) return crmId(value[0]);
  if (!value || typeof value !== 'object') return '';
  const row = value as Row;
  for (const key of ['__dataId', 'dataId', 'id']) {
    const raw = row[key];
    if (typeof raw === 'string' && raw.trim()) return raw.trim();
  }
  for (const key of ['data', 'Data', 'item', 'result']) {
    const nested = row[key];
    if (nested && typeof nested === 'object') {
      const id = crmId(nested);
      if (id) return id;
    }
  }
  return '';
}

function one(payload: unknown): Row | null {
  if (Array.isArray(payload)) return (payload[0] as Row) || null;
  const rows = crmRows(payload);
  if (rows.length) return rows[0];
  if (payload && typeof payload === 'object') return payload as Row;
  return null;
}

export async function promoteAccountIfStageWon(accountId: unknown, stageId: unknown): Promise<void> {
  const account = crmId(accountId);
  const stage = crmId(stageId);
  if (!account || !stage) return;
  const stageRow = one(await fetchFromDataGateway(`/api/v1/data/crm_stages/${encodeURIComponent(stage)}`, 'GET'));
  if (String(stageRow?.outcome || '') !== 'won') return;
  const accountRow = one(await fetchFromDataGateway(`/api/v1/data/crm_accounts/${encodeURIComponent(account)}`, 'GET'));
  if (String(accountRow?.kind || '') === 'customer') return;
  await fetchFromDataGateway(`/api/v1/data/crm_accounts/${encodeURIComponent(account)}`, 'PUT', { kind: 'customer' });
}
