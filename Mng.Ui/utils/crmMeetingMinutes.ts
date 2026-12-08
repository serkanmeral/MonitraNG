import { fetchFromDataGateway } from '@/services/apiService';
import { diCreateMarkdown } from '@/services/documentIntelligenceService';
import { ensureCrmAccountLibrary, ensureCrmOpportunityLibrary } from '@/utils/crmAccountLibrary';
import { ensureFolder, findChildFolder } from '@/utils/pmJobPack';

export interface CrmMeetingMinutesInput {
  accountId: string;
  opportunityId?: string;
  occurredAt: unknown;
  place: unknown;
  body: unknown;
  attendeeIds: unknown;
  folderName: string;
}

function text(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

function recordId(raw: unknown): string {
  const row = Array.isArray(raw) ? raw[0] : raw;
  if (!row || typeof row !== 'object') return '';
  const record = row as Record<string, unknown>;
  const direct = text(record.__dataId ?? record.dataId ?? record.id);
  if (direct) return direct;
  for (const key of ['data', 'item', 'result']) {
    const nested = record[key];
    if (nested && typeof nested === 'object') {
      const id = recordId(nested);
      if (id) return id;
    }
  }
  return '';
}

function asRecord(raw: unknown): Record<string, unknown> {
  const row = Array.isArray(raw) ? raw[0] : raw;
  if (!row || typeof row !== 'object') return {};
  const record = row as Record<string, unknown>;
  const nested = record.data;
  if (nested && typeof nested === 'object' && !Array.isArray(nested) && !text(record.shortName)) {
    return nested as Record<string, unknown>;
  }
  return record;
}

function idList(value: unknown): string[] {
  const rows = Array.isArray(value) ? value : value == null || value === '' ? [] : [value];
  const ids: string[] = [];
  for (const row of rows) {
    const id = typeof row === 'string' ? row.trim() : recordId(row);
    if (id && !ids.includes(id)) ids.push(id);
  }
  return ids;
}

function formatWhen(value: unknown): string {
  const date = new Date(String(value ?? ''));
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
}

function pageTitle(when: string, body: string): string {
  const topic = body.split('\n')[0].trim().slice(0, 80);
  const title = [when, topic].filter(Boolean).join(' ');
  return (title || 'Toplantı').slice(0, 120);
}

export async function createCrmMeetingMinutes(input: CrmMeetingMinutesInput): Promise<string> {
  const accountId = input.accountId.trim();
  const folderName = input.folderName.trim();
  if (!accountId || !folderName) throw new Error('Meeting minutes need an account and a folder');

  const account = asRecord(await fetchFromDataGateway(
    `/api/v1/data/crm_accounts/${encodeURIComponent(accountId)}?expand=false`,
    'GET',
  ));
  const opportunityId = text(input.opportunityId);
  let hubId = '';
  if (opportunityId) {
    const opportunity = asRecord(await fetchFromDataGateway(
      `/api/v1/data/crm_opportunities/${encodeURIComponent(opportunityId)}?expand=false`,
      'GET',
    ));
    hubId = await ensureCrmOpportunityLibrary({
      opportunityId,
      accountId,
      subject: text(opportunity.subject),
      accountName: text(account.name) || text(account.shortName),
      accountHubId: text(account.diFolderId) || null,
      existingHubId: text(opportunity.diFolderId) || null,
    });
  } else {
    const folderName = text(account.name) || text(account.shortName);
    if (!folderName) throw new Error('Account name is missing');
    hubId = await ensureCrmAccountLibrary(accountId, folderName, text(account.diFolderId) || null);
  }
  const folder = await findChildFolder(hubId, [folderName]);
  const folderId = folder?.id || await ensureFolder(hubId, folderName);
  if (!folderId) throw new Error('Meeting notes folder is missing');

  const people = await attendeeNames(accountId, idList(input.attendeeIds));
  const when = formatWhen(input.occurredAt);
  const place = text(input.place);
  const body = text(input.body);
  const lines = [
    '# Toplantı',
    '',
    `- Tarih: ${when || '—'}`,
    `- Yer: ${place || '—'}`,
    `- Katılanlar: ${people.length ? people.join(', ') : '—'}`,
    '',
    body,
  ];
  const created = await diCreateMarkdown({
    parentId: folderId,
    title: pageTitle(when, body),
    content: lines.join('\n').trim(),
    isDraft: false,
  });
  if (!created.id) throw new Error('Minutes page was not created');
  return created.id;
}

async function attendeeNames(accountId: string, ids: string[]): Promise<string[]> {
  if (!ids.length) return [];
  const raw = await fetchFromDataGateway(
    `/api/v1/data/crm_contacts?expand=false&limit=200&filter=${encodeURIComponent(`accountId:eq:${accountId}`)}`,
    'GET',
  );
  const rows = Array.isArray(raw) ? raw : [];
  const names = new Map<string, string>();
  for (const row of rows) {
    if (!row || typeof row !== 'object') continue;
    const record = row as Record<string, unknown>;
    const id = text(record.__dataId ?? record.dataId);
    const name = text(record.name);
    if (id && name) names.set(id, name);
  }
  return ids.map((id) => names.get(id) || id);
}
