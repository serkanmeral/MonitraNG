import { diGetChildren } from '@/services/documentIntelligenceService';
import { DI_RESOURCE_TYPE, type DiResource } from '@/types/apps/documentIntelligence';

export type GrcHelpTarget = {
  folders: string[];
  title: string;
};

export const GRC_TANIM_HELP: Record<string, GrcHelpTarget> = {
  intro: { folders: [], title: '00 Tanımlamalar ne işe yarar' },
  'cekirdek-tur': { folders: ['Çekirdek'], title: '01 Kontrol türleri ne işe yarar' },
  'cekirdek-siklik': { folders: ['Çekirdek'], title: '02 Kontrol sıklıkları ne işe yarar' },
  'ic-risk': { folders: ['İç kontrol'], title: '01 Risk seviyeleri ne işe yarar' },
  'ic-konu': { folders: ['İç kontrol'], title: '02 Konular ne işe yarar' },
  'ic-bulgu': { folders: ['İç kontrol'], title: '03 Bulgu durumları ne işe yarar' },
  'ic-aksiyon': { folders: ['İç kontrol'], title: '04 Aksiyon durumları ne işe yarar' },
  'ic-bildirim': { folders: ['İç kontrol'], title: '05 Bildirim ayarları ne işe yarar' },
  'id-denetim': { folders: ['İç denetim'], title: '01 Denetimler ne işe yarar' },
  'id-risk': { folders: ['İç denetim'], title: '02 Risk seviyeleri ne işe yarar' },
  'id-aciklama': { folders: ['İç denetim'], title: '03 Risk açıklamaları ne işe yarar' },
  'id-oneri': { folders: ['İç denetim'], title: '04 Öneriler ne işe yarar' },
  'id-grup': { folders: ['İç denetim'], title: '05 Bulgu grupları ne işe yarar' },
  'id-bulgu': { folders: ['İç denetim'], title: '06 Bulgu durumları ne işe yarar' },
  'id-aksiyon': { folders: ['İç denetim'], title: '07 Aksiyon durumları ne işe yarar' },
  'id-bildirim': { folders: ['İç denetim'], title: '08 Bildirim ayarları ne işe yarar' },
  'risk-tip': { folders: ['Risk'], title: '01 Tipler ne işe yarar' },
  'risk-faaliyet': { folders: ['Risk'], title: '02 Faaliyetler ne işe yarar' },
  'risk-sinif': { folders: ['Risk'], title: '03 Etki sınıfları ne işe yarar' },
  'risk-olasilik': { folders: ['Risk'], title: '04 Olasılıklar ne işe yarar' },
  'risk-cevap': { folders: ['Risk'], title: '05 Cevaplar ne işe yarar' },
  'risk-kabul': { folders: ['Risk'], title: '06 Kabul seviyeleri ne işe yarar' },
  'risk-matris': { folders: ['Risk'], title: '07 Matris ne işe yarar' },
  'risk-aksiyon': { folders: ['Risk'], title: '08 Aksiyon durumları ne işe yarar' },
  'risk-bildirim': { folders: ['Risk'], title: '09 Bildirim ayarları ne işe yarar' },
  'kvkk-kisi': { folders: ['KVKK'], title: '01 Kişi grupları ne işe yarar' },
  'kvkk-kategori': { folders: ['KVKK'], title: '02 Veri kategorileri ne işe yarar' },
  'kvkk-amac': { folders: ['KVKK'], title: '03 Amaçlar ne işe yarar' },
  'kvkk-sebep': { folders: ['KVKK'], title: '04 Hukuki sebepler ne işe yarar' },
  'kvkk-alici': { folders: ['KVKK'], title: '05 Alıcı grupları ne işe yarar' },
  'kvkk-tedbir': { folders: ['KVKK'], title: '06 Tedbirler ne işe yarar' },
  'kvkk-dayanak': { folders: ['KVKK'], title: '07 Aktarım dayanakları ne işe yarar' },
  'kvkk-taraf': { folders: ['KVKK'], title: '08 Taraflar ne işe yarar' },
};

const LIBRARY_NAMES = ['Dökümanlar', 'Dokümanlar', 'Dokumanlar'];
const PATH = ['MonitraNG', 'Eğitim', 'GRC', 'Tanımlamalar'];

let tanimFolderId: string | null = null;
const folderCache = new Map<string, DiResource[]>();
const pageCache = new Map<string, DiResource>();

function resourceName(row: DiResource): string {
  return (row.title || row.name || '').trim();
}

async function childrenOf(parentId: string | null): Promise<DiResource[]> {
  const key = parentId || '__root__';
  const cached = folderCache.get(key);
  if (cached) return cached;
  const result = await diGetChildren(parentId, { limit: 200 });
  folderCache.set(key, result.items);
  return result.items;
}

function findFolder(rows: DiResource[], names: string[]): DiResource | undefined {
  return rows.find((row) => row.type === DI_RESOURCE_TYPE.folder && names.includes(row.name));
}

async function resolveTanimFolder(): Promise<string> {
  if (tanimFolderId) return tanimFolderId;
  const roots = await childrenOf(null);
  const library = findFolder(roots, LIBRARY_NAMES);
  if (!library) throw new Error('Dökümanlar klasörü bulunamadı.');
  let parentId = library.id;
  for (const name of PATH) {
    const next = findFolder(await childrenOf(parentId), [name]);
    if (!next) throw new Error(`Eğitim klasörü bulunamadı: ${name}`);
    parentId = next.id;
  }
  tanimFolderId = parentId;
  return parentId;
}

export async function grcHelpResource(tabKey: string): Promise<DiResource> {
  const cached = pageCache.get(tabKey);
  if (cached) return cached;
  const target = GRC_TANIM_HELP[tabKey];
  if (!target) throw new Error('Bu sekme için eğitim sayfası tanımlı değil.');
  let parentId = await resolveTanimFolder();
  for (const folder of target.folders) {
    const next = findFolder(await childrenOf(parentId), [folder]);
    if (!next) throw new Error(`Eğitim klasörü bulunamadı: ${folder}`);
    parentId = next.id;
  }
  const page = (await childrenOf(parentId)).find(
    (row) => row.type === DI_RESOURCE_TYPE.markdown && resourceName(row) === target.title,
  );
  if (!page) throw new Error('Eğitim sayfası kütüphanede yok.');
  pageCache.set(tabKey, page);
  return page;
}
