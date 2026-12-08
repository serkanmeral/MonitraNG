import { fetchBlobFromDataGateway, fetchFromDataGateway } from '@/services/apiService';
import {
  diBreakInheritance,
  diCreateFileResource,
  diGetById,
  diGetChildren,
  diGetPermissions,
  diReplaceFileContent,
  diRestoreInheritance,
  diSetPermissions,
} from '@/services/documentIntelligenceService';
import { useGroupStore } from '@/stores/apps/group';
import {
  DOCS_FOLDER_NAMES,
  collapseEmptyDuplicateFolders,
  ensureFolder,
  findChildFolder,
} from '@/utils/pmJobPack';

export const CRM_LIBRARY_PARENT = 'CRM';
export const CRM_OPPORTUNITY_ROOT = 'Fırsatlar';
export const CRM_LOGO_FOLDER = 'Logo';
export const CRM_LIBRARY_GROUPS = ['admins', 'managers', 'Yonetim'] as const;
export const CRM_LIBRARY_MISSING_ROOT = 'CRM_LIBRARY_MISSING_ROOT';

const FULL = ['view', 'create', 'edit', 'delete', 'upload', 'download', 'move', 'share'];
const locks = new Map<string, Promise<string>>();

export class CrmLibraryError extends Error {
  readonly code: string;

  constructor(code: string, message: string) {
    super(message);
    this.name = 'CrmLibraryError';
    this.code = code;
  }
}

export function isCrmLibraryMissingRoot(error: unknown): boolean {
  return error instanceof CrmLibraryError && error.code === CRM_LIBRARY_MISSING_ROOT;
}

function relationId(value: unknown): string {
  if (typeof value === 'string') return value.trim();
  if (value && typeof value === 'object') {
    const row = value as Record<string, unknown>;
    const id = row.__dataId ?? row.dataId ?? row.id;
    return typeof id === 'string' ? id.trim() : '';
  }
  return '';
}

async function catalogFolderNames(dataset: string): Promise<string[]> {
  let raw: unknown;
  try {
    raw = await fetchFromDataGateway(`/api/v1/data/${encodeURIComponent(dataset)}?limit=200&expand=false`, 'GET');
  } catch {
    return [];
  }
  const rows = Array.isArray(raw) ? raw : (raw as { data?: unknown; items?: unknown })?.data || (raw as { items?: unknown })?.items || [];
  const list = (Array.isArray(rows) ? rows : [])
    .map((row) => {
      const record = row as Record<string, unknown>;
      return {
        name: folderLabel(String(record.name ?? '')),
        order: Number(record.order),
      };
    })
    .filter((row) => row.name);
  list.sort((left, right) => (Number.isFinite(left.order) ? left.order : 0) - (Number.isFinite(right.order) ? right.order : 0) || left.name.localeCompare(right.name, 'tr'));
  return list.map((row) => row.name);
}

export async function crmDefaultFolderNames(): Promise<string[]> {
  return catalogFolderNames('crm_folders');
}

async function accountFolderNames(): Promise<string[]> {
  return catalogFolderNames('crm_account_folders');
}

export async function ensureCrmDefaultFolders(parentId: string): Promise<void> {
  const names = await crmDefaultFolderNames();
  for (const name of names) {
    await ensureFolder(parentId, name);
  }
  if (names.length) await collapseEmptyDuplicateFolders(parentId);
}

export async function ensureCrmOpportunityLibrary(input: {
  opportunityId: string;
  accountId: string;
  subject: string;
  accountName: string;
  accountHubId?: string | null;
  existingHubId?: string | null;
}): Promise<string> {
  const opportunityId = input.opportunityId.trim();
  const accountId = input.accountId.trim();
  const subject = folderLabel(input.subject);
  const accountName = folderLabel(input.accountName);
  if (!opportunityId || !accountId || !subject || !accountName) {
    throw new CrmLibraryError(CRM_LIBRARY_MISSING_ROOT, 'Opportunity library needs a customer and a subject');
  }
  const pending = locks.get(opportunityId);
  if (pending) return pending;

  const task = ensureOpportunityOnce(
    opportunityId,
    accountId,
    subject,
    accountName,
    input.accountHubId,
    input.existingHubId,
  ).finally(() => {
    if (locks.get(opportunityId) === task) locks.delete(opportunityId);
  });
  locks.set(opportunityId, task);
  return task;
}

async function ensureOpportunityOnce(
  opportunityId: string,
  accountId: string,
  subject: string,
  accountName: string,
  accountHubId?: string | null,
  existingHubId?: string | null,
): Promise<string> {
  const customerHub = await ensureCrmAccountLibrary(accountId, accountName, accountHubId);
  const hubId = await resolveOpportunityHub(customerHub, subject, existingHubId);
  await ensureCrmDefaultFolders(hubId);
  await grantCrmGroups(hubId);
  if ((existingHubId || '').trim() !== hubId) {
    await fetchFromDataGateway(
      `/api/v1/data/crm_opportunities/${encodeURIComponent(opportunityId)}`,
      'PUT',
      { diFolderId: hubId },
    );
  }
  return hubId;
}

async function resolveOpportunityHub(customerHubId: string, subject: string, existingHubId?: string | null): Promise<string> {
  const existing = existingHubId?.trim();
  if (existing) {
    try {
      const resource = await diGetById(existing);
      if (resource?.id && resource.type === 'folder') return resource.id;
    } catch {
      // The stored folder is gone. A new one is created under the customer Fırsatlar folder.
    }
  }
  const rootId = await ensureFolder(customerHubId, CRM_OPPORTUNITY_ROOT);
  return ensureFolder(rootId, subject);
}

async function ensureDocumentsRoot(): Promise<string> {
  const docs = await findChildFolder(null, [...DOCS_FOLDER_NAMES]);
  if (docs?.id) return docs.id;
  return ensureFolder(null, DOCS_FOLDER_NAMES[0]);
}

function folderLabel(value: string): string {
  return value.replace(/[\\/]/g, ' ').replace(/\s+/g, ' ').trim();
}

export async function ensureCrmAccountLibrary(
  accountId: string,
  shortName: string,
  existingHubId?: string | null,
): Promise<string> {
  const id = accountId.trim();
  const name = shortName.trim();
  if (!id || !name) {
    throw new CrmLibraryError(CRM_LIBRARY_MISSING_ROOT, 'Account library needs an id and a short name');
  }
  const pending = locks.get(id);
  if (pending) return pending;

  const task = ensureOnce(id, name, existingHubId).finally(() => {
    if (locks.get(id) === task) locks.delete(id);
  });
  locks.set(id, task);
  return task;
}

async function ensureOnce(accountId: string, shortName: string, existingHubId?: string | null): Promise<string> {
  const hubId = await resolveHub(shortName, existingHubId);
  const reserved = new Set([
    CRM_OPPORTUNITY_ROOT.toLocaleLowerCase('tr'),
    CRM_LOGO_FOLDER.toLocaleLowerCase('tr'),
  ]);
  for (const folder of await accountFolderNames()) {
    if (reserved.has(folder.toLocaleLowerCase('tr'))) continue;
    await ensureFolder(hubId, folder);
  }
  await ensureFolder(hubId, CRM_LOGO_FOLDER);
  await ensureFolder(hubId, CRM_OPPORTUNITY_ROOT);
  await collapseEmptyDuplicateFolders(hubId);
  await grantCrmGroups(hubId);
  if ((existingHubId || '').trim() !== hubId) {
    await fetchFromDataGateway(
      `/api/v1/data/crm_accounts/${encodeURIComponent(accountId)}`,
      'PUT',
      { diFolderId: hubId },
    );
  }
  return hubId;
}

async function resolveHub(shortName: string, existingHubId?: string | null): Promise<string> {
  const existing = existingHubId?.trim();
  if (existing) {
    try {
      const resource = await diGetById(existing);
      if (resource?.id && resource.type === 'folder') return resource.id;
    } catch {
      // The stored folder is gone. A new one is created under Documents/CRM.
    }
  }
  const docsId = await ensureDocumentsRoot();
  const parentId = await ensureFolder(docsId, CRM_LIBRARY_PARENT);
  return ensureFolder(parentId, shortName);
}

async function grantCrmGroups(folderId: string): Promise<void> {
  const current = await diGetPermissions(folderId);
  if (current.inheritanceBroken) return;

  const store = useGroupStore();
  await store.fetchGroups({ page: 1, pageSize: 200, isActive: true });
  const wanted = new Set(CRM_LIBRARY_GROUPS.map((name) => name.toLocaleLowerCase('tr')));
  const groups = store.groups
    .filter((group) => wanted.has(group.name.trim().toLocaleLowerCase('tr')))
    .map((group) => ({
      groupId: (group.groupId || group.id || '').trim(),
      groupName: group.name.trim(),
      permissions: [...FULL],
    }))
    .filter((group) => group.groupId && group.groupName);

  if (!groups.length) return;

  await diBreakInheritance(folderId);
  try {
    await diSetPermissions(folderId, { groups });
  } catch (error) {
    try {
      await diRestoreInheritance(folderId);
    } catch {
      // The folder keeps the broken copy when restore is also refused.
    }
    throw error;
  }
}

export function readRelationId(value: unknown): string {
  return relationId(value);
}

export async function publishCrmAccountLogo(input: {
  accountId: string;
  accountName: string;
  accountHubId?: string | null;
  logo: unknown;
}): Promise<void> {
  const file = await readLogoFile(input.logo);
  if (!file) return;
  const hubId = await ensureCrmAccountLibrary(input.accountId, input.accountName, input.accountHubId);
  const folderId = await ensureFolder(hubId, CRM_LOGO_FOLDER);
  const listing = await diGetChildren(folderId);
  const wanted = file.name.toLocaleLowerCase('tr');
  const existing = (listing.items || []).find((row) =>
    row.type !== 'folder' && row.name.trim().toLocaleLowerCase('tr') === wanted
  );
  if (existing?.id) {
    await diReplaceFileContent(existing.id, {
      content: file.content,
      originalFileName: file.name,
      mimeType: file.mime,
      extension: file.extension,
    });
    return;
  }
  await diCreateFileResource({
    parentId: folderId,
    name: file.name,
    originalFileName: file.name,
    content: file.content,
    mimeType: file.mime,
    extension: file.extension,
    size: file.size,
  });
}

async function readLogoFile(value: unknown): Promise<{ name: string; content: string; mime: string; extension: string; size: number } | null> {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
  const row = value as Record<string, unknown>;
  const rawContent = typeof row.content === 'string' ? row.content.trim() : '';
  const fileName = logoFileName(row);
  if (rawContent) {
    const content = rawContent.replace(/^data:[^;]+;base64,/, '');
    const extension = logoExtension(fileName, row);
    return {
      name: withExtension(fileName, extension),
      content,
      mime: logoMime(extension),
      extension,
      size: Math.ceil((content.length * 3) / 4),
    };
  }
  const path = typeof row.path === 'string' ? row.path.trim() : '';
  if (!path) return null;
  const blob = await fetchBlobFromDataGateway(
    `/api/v1/files/download?filePath=${encodeURIComponent(path)}`
  );
  const extension = logoExtension(fileName, row);
  const content = await blobToBase64(blob);
  return {
    name: withExtension(fileName, extension),
    content,
    mime: blob.type.startsWith('image/') ? blob.type : logoMime(extension),
    extension,
    size: blob.size,
  };
}

function logoFileName(row: Record<string, unknown>): string {
  const name = row.originalFileName ?? row.file_name ?? row.fileName;
  return folderLabel(typeof name === 'string' ? name : '') || 'logo.png';
}

function logoExtension(fileName: string, row: Record<string, unknown>): string {
  const fromName = fileName.includes('.') ? fileName.split('.').pop() || '' : '';
  const raw = typeof row.file_ext === 'string' ? row.file_ext : fromName;
  return raw.replace(/^\./, '').trim().toLowerCase() || 'png';
}

function withExtension(fileName: string, extension: string): string {
  return fileName.toLowerCase().endsWith(`.${extension}`) ? fileName : `${fileName}.${extension}`;
}

function logoMime(extension: string): string {
  if (extension === 'jpg' || extension === 'jpeg') return 'image/jpeg';
  if (extension === 'gif') return 'image/gif';
  if (extension === 'webp') return 'image/webp';
  return 'image/png';
}

async function blobToBase64(blob: Blob): Promise<string> {
  const bytes = new Uint8Array(await blob.arrayBuffer());
  let binary = '';
  const step = 0x8000;
  for (let index = 0; index < bytes.length; index += step) {
    binary += String.fromCharCode(...bytes.subarray(index, index + step));
  }
  return btoa(binary);
}
