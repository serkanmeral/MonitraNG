import { fetchFromDataGateway } from '@/services/apiService';
import {
  diCreateDatasetRowLink,
  diCreateFolder,
  diDelete,
  diDeleteResourceLink,
  diDownloadResource,
  diGenerateFromTemplate,
  diGetById,
  diGetChildren,
  diGetLinkedResourcesForDatasetRow,
  diListTemplates,
  diRename,
  diReplaceFileContent,
} from '@/services/documentIntelligenceService';
import { useUserStore } from '@/stores/apps/user';
import { useAuthStore } from '@/stores/auth';
import type { AfTutanakConfig } from '@/stores/apps/automatedForms';
import { DI_RESOURCE_TYPE, type DiLinkedResource, type DiResource } from '@/types/apps/documentIntelligence';
import { ocRichTextToPlainText } from '@/utils/ocRichText';

const RELATION = 'tutanak';
const SIGNED = 'imza';
const TEMPLATE_CODE = 'ZIMMET-TUTANAK';

const CONDITION_LABELS: Record<string, string> = {
  saglam: 'Sağlam',
  izli: 'Kullanım izi',
  hasarli: 'Hasarlı',
  eksik: 'Eksik parça',
};

export interface EnvanterTutanakSlot {
  linkId: string;
  resourceId: string;
  name: string;
  templateCode: string;
}

export interface EnvanterTutanakView {
  slipNo: string;
  personName: string;
  lineCount: number;
  folderId: string;
  current: EnvanterTutanakSlot | null;
  signed: boolean;
}

function asRecord(value: unknown): Record<string, unknown> | null {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
}

function rowsOf(payload: unknown): Record<string, unknown>[] {
  if (Array.isArray(payload)) return payload.filter((row) => asRecord(row)) as Record<string, unknown>[];
  const record = asRecord(payload);
  const nested = record?.data ?? record?.items;
  return Array.isArray(nested) ? (nested.filter((row) => asRecord(row)) as Record<string, unknown>[]) : [];
}

function textOf(value: unknown): string {
  if (typeof value === 'string' || typeof value === 'number') return String(value).trim();
  const record = asRecord(value);
  if (!record) return '';
  return String(record.__dataId || record.dataId || record.id || record.ad || record.name || '').trim();
}

function plain(value: unknown): string {
  return ocRichTextToPlainText(typeof value === 'string' ? value : textOf(value));
}

function shown(value: string): string {
  return value.trim() || '—';
}

function dateText(value: unknown): string {
  const raw = textOf(value);
  if (!raw) return '—';
  const date = new Date(raw);
  if (Number.isNaN(date.getTime())) return raw;
  return date.toLocaleDateString('tr-TR');
}

function errorText(error: unknown, fallback: string): string {
  const source = error as { data?: { message?: string; error?: { message?: string } }; message?: string };
  return source?.data?.error?.message || source?.data?.message || source?.message || fallback;
}

async function readOne(dataset: string, id: string): Promise<Record<string, unknown> | null> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}/${encodeURIComponent(id)}?expand=false`,
    'GET',
  );
  return asRecord(payload) || rowsOf(payload)[0] || null;
}

async function readRows(dataset: string, filter: string, expand: boolean): Promise<Record<string, unknown>[]> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}?filter=${encodeURIComponent(filter)}&limit=200&expand=${expand ? 'true' : 'false'}`,
    'GET',
  );
  return rowsOf(payload);
}

async function nameMap(dataset: string): Promise<Map<string, string>> {
  const payload = await fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}?limit=500&expand=false`,
    'GET',
  ).catch(() => null);
  const rows = payload ? rowsOf(payload) : [];
  const map = new Map<string, string>();
  for (const row of rows) {
    const id = textOf(row.__dataId || row.dataId);
    const name = textOf(row.ad || row.name || row.unvan);
    if (id && name) map.set(id, name);
  }
  return map;
}

async function folderChild(parentId: string, name: string, description: string): Promise<string> {
  const expected = name.toLocaleLowerCase('tr');
  let skip = 0;
  for (;;) {
    const page = await diGetChildren(parentId, { skip, limit: 100 });
    const found = page.items.find(
      (item) => item.type === DI_RESOURCE_TYPE.folder && item.name.trim().toLocaleLowerCase('tr') === expected,
    );
    if (found?.id) return found.id;
    if (page.items.length < 100 || skip > 1000) break;
    skip += page.items.length;
  }
  const created = await diCreateFolder({ parentId, name, description });
  if (!created.id) throw new Error('Klasör açılamadı.');
  return created.id;
}

async function slipFolder(config: AfTutanakConfig, slipNo: string): Promise<string> {
  const root = await diGetById(config.libraryRootFolderId);
  const envanterId = root.parentId?.trim();
  if (!envanterId) throw new Error('Envanter klasörü bulunamadı.');
  const tutanaklarId = await folderChild(envanterId, config.folderName, 'Zimmet tutanakları. Altında teslim fişi.');
  return folderChild(tutanaklarId, slipNo, slipNo);
}

async function rowLinks(dataset: string, dataId: string): Promise<DiLinkedResource[]> {
  const result = await diGetLinkedResourcesForDatasetRow(dataset, dataId);
  return result.items;
}

async function tutanakLinks(dataset: string, dataId: string): Promise<DiLinkedResource[]> {
  return (await rowLinks(dataset, dataId)).filter((item) => item.relationType === RELATION);
}

async function signedLinks(dataset: string, dataId: string): Promise<DiLinkedResource[]> {
  return (await rowLinks(dataset, dataId)).filter((item) => item.relationType === SIGNED);
}

async function personName(personId: string): Promise<string> {
  if (!personId) return '—';
  try {
    const users = await useUserStore().fetchUsersByIds([personId]);
    const user = users[0];
    const name = `${user?.firstName || ''} ${user?.lastName || ''}`.trim();
    return name || user?.username || personId;
  } catch {
    return personId;
  }
}

function giverName(): string {
  const user = useAuthStore().userInfo;
  const name = user?.name?.trim()
    || `${user?.given_name || ''} ${user?.family_name || ''}`.trim()
    || user?.preferred_username
    || user?.username
    || '';
  return name || '—';
}

async function templateId(code: string): Promise<string> {
  const listed = await diListTemplates();
  const found = listed.items.find((item) => item.code?.trim().toUpperCase() === code.trim().toUpperCase());
  if (!found?.id) throw new Error('Zimmet tutanak şablonu bulunamadı.');
  return found.id;
}

async function blobBase64(blob: Blob): Promise<string> {
  const dataUrl = await new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result || ''));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });
  const comma = dataUrl.indexOf(',');
  return comma >= 0 ? dataUrl.slice(comma + 1) : dataUrl;
}

async function ensureSlipLink(config: AfTutanakConfig, slipId: string, resourceId: string) {
  const links = await tutanakLinks(config.slipDataset, slipId);
  if (links.some((item) => item.resourceId === resourceId)) return;
  await diCreateDatasetRowLink({
    resourceId,
    datasetName: config.slipDataset,
    dataId: slipId,
    relationType: RELATION,
  });
}

async function linkLines(config: AfTutanakConfig, slipId: string, resourceId: string, dropResourceIds: string[]) {
  const lines = await readRows(config.lineDataset, `${config.lineLinkField}:eq:${slipId}`, false);
  const drop = new Set(dropResourceIds.filter((id) => id && id !== resourceId));
  for (const line of lines) {
    const lineId = textOf(line.__dataId || line.dataId);
    if (!lineId) continue;
    const links = await tutanakLinks(config.lineDataset, lineId);
    for (const link of links) {
      if (link.resourceId !== resourceId && (drop.size === 0 || drop.has(link.resourceId))) {
        await diDeleteResourceLink(link.linkId);
      }
    }
    if (!links.some((link) => link.resourceId === resourceId)) {
      await diCreateDatasetRowLink({
        resourceId,
        datasetName: config.lineDataset,
        dataId: lineId,
        relationType: RELATION,
      });
    }
  }
}

async function dropSlipLinks(config: AfTutanakConfig, slipId: string, resourceIds: string[]) {
  const drop = new Set(resourceIds);
  const links = await tutanakLinks(config.slipDataset, slipId);
  for (const link of links) {
    if (drop.has(link.resourceId)) await diDeleteResourceLink(link.linkId);
  }
}

function namedTutanak(items: DiResource[], documentName: string): DiResource | null {
  const expected = documentName.trim().toLocaleLowerCase('tr');
  return items.find((item) => item.type === DI_RESOURCE_TYPE.file && item.name.trim().toLocaleLowerCase('tr') === expected) || null;
}

export async function loadEnvanterTutanak(slipId: string, config: AfTutanakConfig): Promise<EnvanterTutanakView> {
  const slip = await readOne(config.slipDataset, slipId);
  if (!slip) throw new Error('Fiş bulunamadı.');
  const slipNo = textOf(slip.no) || slipId;
  const lines = await readRows(config.lineDataset, `${config.lineLinkField}:eq:${slipId}`, false);
  const folderId = await slipFolder(config, slipNo);
  const links = await rowLinks(config.slipDataset, slipId);
  const signed = links.some((item) => item.relationType === SIGNED);
  const link = links.find((item) => item.relationType === RELATION);
  let current: EnvanterTutanakSlot | null = null;
  if (link) {
    const resource = await diGetById(link.resourceId).catch(() => null);
    current = {
      linkId: link.linkId,
      resourceId: link.resourceId,
      name: resource?.name || link.name || link.title || 'Tutanak',
      templateCode: resource?.templateCode || '',
    };
  }
  return {
    slipNo,
    personName: await personName(textOf(slip.personelId)),
    lineCount: lines.length,
    folderId,
    current,
    signed,
  };
}

export async function generateEnvanterTutanak(slipId: string, config: AfTutanakConfig): Promise<void> {
  try {
    if ((await signedLinks(config.slipDataset, slipId)).length) {
      throw new Error('İmzalanmış tutanak yeniden üretilmez.');
    }
    const slip = await readOne(config.slipDataset, slipId);
    if (!slip) throw new Error('Fiş bulunamadı.');
    const slipNo = textOf(slip.no) || slipId;
    const folderId = await slipFolder(config, slipNo);
    const lines = await readRows(config.lineDataset, `${config.lineLinkField}:eq:${slipId}`, true);
    const [groups, brands, shelves] = await Promise.all([
      nameMap('zimmet_urun_gruplari'),
      nameMap('zimmet_markalar'),
      nameMap('zimmet_depo_lokasyonlari'),
    ]);
    const rows = lines.map((line) => {
      const asset = asRecord(line.demirbasId) || {};
      const groupId = textOf(asset.urunGrubuId);
      const brandId = textOf(asset.markaId);
      const shelfId = textOf(asset.lokasyonId);
      const condition = textOf(line.fizikiDurum);
      return {
        urunTuru: groups.get(groupId) || groupId,
        marka: brands.get(brandId) || textOf(asset.markaId) || '',
        model: textOf(asset.model),
        demirbasNo: textOf(asset.demirbasNo),
        seriNo: textOf(asset.seriNo),
        raf: shelves.get(shelfId) || shelfId,
        fizikiDurum: CONDITION_LABELS[condition] || condition,
        durumNotu: plain(line.durumNotu),
      };
    }).sort((left, right) => left.demirbasNo.localeCompare(right.demirbasNo, 'tr'));

    const children = await diGetChildren(folderId, { limit: 200 });
    const existing = namedTutanak(children.items, config.documentName);
    const generated = existing?.templateCode?.trim().toUpperCase() === (config.templateCode || TEMPLATE_CODE).toUpperCase();
    if (existing && !generated) {
      await diRename(existing.id, { name: `${config.documentName}-yuklenen` });
    }

    const id = await templateId(config.templateCode || TEMPLATE_CODE);
    const request = {
      parentFolderId: folderId,
      documentName: generated && existing ? `${config.documentName}-taslak-${Date.now()}` : config.documentName,
      preserveMissingPlaceholders: false,
      overrides: {
        fisNo: shown(slipNo),
        tarih: dateText(slip.tarih),
        personel: shown(await personName(textOf(slip.personelId))),
        teslimNotu: shown(plain(slip.notlar)),
        teslimEden: giverName(),
      },
      tableOverrides: { satirlar: rows },
    };
    const result = await diGenerateFromTemplate(id, request);
    if (!result.resourceId) throw new Error('Tutanak üretilemedi.');

    let resourceId = result.resourceId;
    if (generated && existing) {
      const downloaded = await diDownloadResource(result.resourceId, result.fileName);
      await diReplaceFileContent(existing.id, {
        content: await blobBase64(downloaded.blob),
        originalFileName: `${config.documentName}.docx`,
        mimeType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
        extension: 'docx',
        changeNote: 'Tutanak yenilendi',
      });
      await diDelete(result.resourceId).catch(() => undefined);
      resourceId = existing.id;
    }

    const previous = (await tutanakLinks(config.slipDataset, slipId))
      .map((item) => item.resourceId)
      .filter((item) => item !== resourceId);
    await dropSlipLinks(config, slipId, previous);
    await ensureSlipLink(config, slipId, resourceId);
    await linkLines(config, slipId, resourceId, previous);
  } catch (error: unknown) {
    throw new Error(errorText(error, 'Tutanak üretilemedi.'));
  }
}

export async function adoptEnvanterTutanak(
  slipId: string,
  config: AfTutanakConfig,
  previousResourceIds: string[],
): Promise<void> {
  if ((await signedLinks(config.slipDataset, slipId)).length) {
    throw new Error('İmzalanmış tutanak yeniden seçilmez.');
  }
  const links = await tutanakLinks(config.slipDataset, slipId);
  const previous = new Set(previousResourceIds);
  const fresh = links.filter((item) => !previous.has(item.resourceId));
  const keep = fresh[fresh.length - 1] || links[links.length - 1];
  if (!keep) return;
  await dropSlipLinks(
    config,
    slipId,
    links.filter((item) => item.resourceId !== keep.resourceId).map((item) => item.resourceId),
  );
  await linkLines(
    config,
    slipId,
    keep.resourceId,
    links.filter((item) => item.resourceId !== keep.resourceId).map((item) => item.resourceId),
  );
}
