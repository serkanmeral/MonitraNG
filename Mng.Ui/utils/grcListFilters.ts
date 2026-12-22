import type { AfListFilter } from '@/utils/afListFilters';

export function grcFilterText(value: unknown): string {
  return String(value ?? '').trim();
}

function norm(value: unknown): string {
  return grcFilterText(value).toLocaleLowerCase('tr');
}

export function grcMatchFilter(actual: unknown, filter: AfListFilter): boolean {
  const left = grcFilterText(actual);
  const right = grcFilterText(filter.value);
  if (!filter.operator || !right) return true;
  const leftN = norm(left);
  const rightN = norm(right);
  const many = right.split(',').map((item) => item.trim()).filter(Boolean);

  switch (filter.operator) {
    case 'eq':
      return left === right || leftN === rightN;
    case 'ne':
      return left !== right && leftN !== rightN;
    case 'contains':
      return leftN.includes(rightN);
    case 'startsWith':
      return leftN.startsWith(rightN);
    case 'endsWith':
      return leftN.endsWith(rightN);
    case 'in':
      return many.includes(left);
    case 'nin':
      return !many.includes(left);
    default:
      return true;
  }
}

export function grcMatchFilters(values: Record<string, unknown>, filters: AfListFilter[]): boolean {
  return filters.every((filter) => grcMatchFilter(values[filter.field], filter));
}
