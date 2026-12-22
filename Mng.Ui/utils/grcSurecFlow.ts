export type GrcFlowKind = 'baslangic' | 'adim' | 'kontrol' | 'surec' | 'bitis';

export type GrcFlowNode = {
  id: string;
  kind: GrcFlowKind;
  label: string;
  x: number;
  y: number;
  kontrolId?: string;
  surecId?: string;
  bulguId?: string;
  bulguKaynak?: 'ic' | 'id';
  sahipId?: string;
  birim?: string;
  unvan?: string;
};

export type GrcFlowEdge = {
  id: string;
  source: string;
  target: string;
  label?: string;
};

export type GrcFlowGraph = {
  nodes: GrcFlowNode[];
  edges: GrcFlowEdge[];
};

export function emptyFlowGraph(): GrcFlowGraph {
  return { nodes: [], edges: [] };
}

export function parseFlowGraph(raw: unknown): GrcFlowGraph {
  let value = raw;
  if (typeof raw === 'string') {
    const text = raw.trim();
    if (!text) return emptyFlowGraph();
    value = JSON.parse(text);
  }
  if (!value || typeof value !== 'object') throw new Error('Çizim JSON nesne olmalıdır.');
  const row = value as { nodes?: unknown; edges?: unknown };
  if (!Array.isArray(row.nodes) || !Array.isArray(row.edges)) {
    throw new Error('Çizimde nodes ve edges listesi olmalıdır.');
  }
  const nodes = row.nodes.map((item, index) => normalizeNode(item, index));
  const ids = new Set(nodes.map((node) => node.id));
  const edges = row.edges.map((item, index) => normalizeEdge(item, index, ids));
  return { nodes, edges };
}

function normalizeNode(item: unknown, index: number): GrcFlowNode {
  if (!item || typeof item !== 'object') throw new Error(`Düğüm ${index + 1} geçersiz.`);
  const row = item as Record<string, unknown>;
  const id = String(row.id || '').trim();
  const label = String(row.label || '').trim();
  const kind = String(row.kind || 'adim') as GrcFlowKind;
  if (!id || !label) throw new Error(`Düğüm ${index + 1} kimlik ve ad ister.`);
  if (!['baslangic', 'adim', 'kontrol', 'surec', 'bitis'].includes(kind)) {
    throw new Error(`Düğüm ${label} türü tanınmıyor.`);
  }
  return {
    id,
    kind,
    label,
    x: Number(row.x) || 0,
    y: Number(row.y) || 0,
    kontrolId: textOrEmpty(row.kontrolId),
    surecId: textOrEmpty(row.surecId),
    bulguId: textOrEmpty(row.bulguId),
    bulguKaynak: row.bulguKaynak === 'id' ? 'id' : row.bulguId ? 'ic' : undefined,
    sahipId: textOrEmpty(row.sahipId),
    birim: textOrEmpty(row.birim),
    unvan: textOrEmpty(row.unvan),
  };
}

function normalizeEdge(item: unknown, index: number, ids: Set<string>): GrcFlowEdge {
  if (!item || typeof item !== 'object') throw new Error(`Ok ${index + 1} geçersiz.`);
  const row = item as Record<string, unknown>;
  const source = String(row.source || '').trim();
  const target = String(row.target || '').trim();
  if (!ids.has(source) || !ids.has(target)) throw new Error(`Ok ${index + 1} bilinmeyen düğüme bağlı.`);
  return {
    id: String(row.id || `e-${source}-${target}-${index}`),
    source,
    target,
    label: textOrEmpty(row.label),
  };
}

function textOrEmpty(value: unknown): string | undefined {
  const text = String(value || '').trim();
  return text || undefined;
}

export function starterFlowGraph(input: {
  processName: string;
  controls: { id: string; label: string; birinci: boolean }[];
  related: { id: string; label: string }[];
}): GrcFlowGraph {
  const nodes: GrcFlowNode[] = [
    { id: 'start', kind: 'baslangic', label: 'Başlangıç', x: 40, y: 160 },
  ];
  const edges: GrcFlowEdge[] = [];
  let previous = 'start';
  let x = 240;
  const firstLevel = input.controls.filter((row) => row.birinci);
  const steps = firstLevel.length
    ? firstLevel
    : [{ id: '', label: input.processName || 'Adım', birinci: false }];
  steps.forEach((step, index) => {
    const id = step.id ? `k-${step.id}` : `adim-${index + 1}`;
    nodes.push({
      id,
      kind: step.id ? 'kontrol' : 'adim',
      label: step.label,
      x,
      y: 150,
      kontrolId: step.id || undefined,
    });
    edges.push({ id: `e-${previous}-${id}`, source: previous, target: id });
    previous = id;
    x += 220;
  });
  nodes.push({ id: 'end', kind: 'bitis', label: 'Bitiş', x, y: 160 });
  edges.push({ id: `e-${previous}-end`, source: previous, target: 'end' });
  return { nodes, edges };
}

export function withoutLooseProcessNodes(graph: GrcFlowGraph): GrcFlowGraph {
  const linked = new Set(graph.edges.flatMap((edge) => [edge.source, edge.target]));
  const nodes = graph.nodes.filter((node) => node.kind !== 'surec' || linked.has(node.id));
  const ids = new Set(nodes.map((node) => node.id));
  return {
    nodes,
    edges: graph.edges.filter((edge) => ids.has(edge.source) && ids.has(edge.target)),
  };
}

export function flowKindLabel(kind: GrcFlowKind): string {
  if (kind === 'baslangic') return 'Başlangıç';
  if (kind === 'bitis') return 'Bitiş';
  if (kind === 'kontrol') return 'Kontrol';
  if (kind === 'surec') return 'Süreç';
  return 'Adım';
}
