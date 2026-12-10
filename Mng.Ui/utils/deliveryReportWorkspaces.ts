export type DeliveryTeam = 'yazilim' | 'tasarim';

export interface DeliveryWorkspaceSeed {
  team: DeliveryTeam;
  prefix: string;
  name: string;
}

/** Yazılım ve Tasarım kümeleri. Yeni alan buraya eklenmeden rapora girmez. */
export const DELIVERY_WORKSPACES: DeliveryWorkspaceSeed[] = [
  { team: 'yazilim', prefix: 'HEY', name: 'HEY' },
  { team: 'yazilim', prefix: 'CIT', name: 'CarbonIT' },
  { team: 'yazilim', prefix: 'TDH', name: 'TAS-DHMI' },
  { team: 'yazilim', prefix: 'TTE', name: 'TAS-TEI' },
  { team: 'yazilim', prefix: 'CAY', name: 'Caykur' },
  { team: 'yazilim', prefix: 'PWP', name: 'WebPortal' },
  { team: 'yazilim', prefix: 'PTTERP', name: 'ERP' },
  { team: 'yazilim', prefix: 'TAKP', name: 'Dev-TAKP' },
  { team: 'yazilim', prefix: 'TYEM', name: 'TEIAS-Yemekhane' },
  { team: 'yazilim', prefix: 'TTRN', name: 'TEIAS-Turnike' },
  { team: 'yazilim', prefix: 'SUAS', name: 'Su Altı' },
  { team: 'yazilim', prefix: 'TEDAS', name: 'TEDAS' },
  { team: 'tasarim', prefix: 'TAS', name: 'Tasarım' },
];

export interface ResolvedDeliveryWorkspace extends DeliveryWorkspaceSeed {
  id: string;
  title: string;
}

export function matchDeliveryWorkspaces(
  items: { id: string; name: string; prefix: string }[],
): { found: ResolvedDeliveryWorkspace[]; missing: DeliveryWorkspaceSeed[] } {
  const used = new Set<string>();
  const found: ResolvedDeliveryWorkspace[] = [];
  const missing: DeliveryWorkspaceSeed[] = [];
  for (const seed of DELIVERY_WORKSPACES) {
    const byPrefix = items.find((item) => same(item.prefix, seed.prefix) && !used.has(item.id));
    const byName = items.find((item) => same(item.name, seed.name) && !used.has(item.id));
    const hit = byPrefix ?? byName;
    if (!hit) {
      missing.push(seed);
      continue;
    }
    used.add(hit.id);
    found.push({ ...seed, id: hit.id, title: hit.name || seed.name });
  }
  return { found, missing };
}

function same(left: string, right: string) {
  return left.trim().localeCompare(right.trim(), 'tr', { sensitivity: 'accent' }) === 0;
}
