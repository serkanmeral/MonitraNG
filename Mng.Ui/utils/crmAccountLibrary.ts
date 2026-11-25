import { fetchFromDataGateway } from '@/services/apiService';
import {
  diBreakInheritance,
  diGetById,
  diGetPermissions,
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
export const CRM_LIBRARY_FOLDERS = ['Teklifler', 'Sözleşmeler', 'Görüşme notları'] as const;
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
  for (const folder of CRM_LIBRARY_FOLDERS) {
    await ensureFolder(hubId, folder);
  }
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
  const docs = await findChildFolder(null, [...DOCS_FOLDER_NAMES]);
  if (!docs?.id) {
    throw new CrmLibraryError(CRM_LIBRARY_MISSING_ROOT, 'Documents root is missing');
  }
  const parentId = await ensureFolder(docs.id, CRM_LIBRARY_PARENT);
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
