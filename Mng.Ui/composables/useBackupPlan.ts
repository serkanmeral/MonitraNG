export interface BackupTargetPlan {
  id: string;
  name: string;
  endpoint: string;
  accessKey: string;
  secretKeySet: boolean;
  prefix: string;
  keepDaily: number;
  keepWeekly: number;
  keepMonthly: number;
  enabled: boolean;
}

export interface BackupPlan {
  enabled: boolean;
  hour: number;
  minute: number;
  timeoutSeconds: number;
  endpointUrl: string;
  targets: BackupTargetPlan[];
  updatedAt?: string | null;
}

export interface BackupTargetWrite {
  id?: string;
  name: string;
  endpoint: string;
  accessKey?: string;
  secretKey?: string;
  prefix?: string;
  keepDaily: number;
  keepWeekly: number;
  keepMonthly: number;
  enabled: boolean;
}

export interface BackupPlanWrite {
  enabled: boolean;
  hour: number;
  minute: number;
  timeoutSeconds: number;
  endpointUrl: string;
  targets: BackupTargetWrite[];
}

function asRecord(value: unknown): Record<string, unknown> {
  return value && typeof value === 'object' ? (value as Record<string, unknown>) : {};
}

function normalizeTarget(raw: unknown): BackupTargetPlan {
  const row = asRecord(raw);
  return {
    id: String(row.id ?? row.Id ?? ''),
    name: String(row.name ?? row.Name ?? ''),
    endpoint: String(row.endpoint ?? row.Endpoint ?? ''),
    accessKey: String(row.accessKey ?? row.AccessKey ?? ''),
    secretKeySet: Boolean(row.secretKeySet ?? row.SecretKeySet ?? false),
    prefix: String(row.prefix ?? row.Prefix ?? 'offsite'),
    keepDaily: Number(row.keepDaily ?? row.KeepDaily ?? 7),
    keepWeekly: Number(row.keepWeekly ?? row.KeepWeekly ?? 4),
    keepMonthly: Number(row.keepMonthly ?? row.KeepMonthly ?? 3),
    enabled: Boolean(row.enabled ?? row.Enabled ?? true),
  };
}

function normalizePlan(raw: unknown): BackupPlan {
  const row = asRecord(raw);
  const targets = Array.isArray(row.targets ?? row.Targets) ? (row.targets ?? row.Targets) as unknown[] : [];
  return {
    enabled: Boolean(row.enabled ?? row.Enabled ?? true),
    hour: Number(row.hour ?? row.Hour ?? 0),
    minute: Number(row.minute ?? row.Minute ?? 45),
    timeoutSeconds: Number(row.timeoutSeconds ?? row.TimeoutSeconds ?? 3600),
    endpointUrl: String(row.endpointUrl ?? row.EndpointUrl ?? 'http://mngadmin:5080/api/v1/backup/full'),
    updatedAt: (row.updatedAt ?? row.UpdatedAt ?? null) as string | null,
    targets: targets.map(normalizeTarget),
  };
}

export function useBackupPlan() {
  const getBackupPlan = async (): Promise<BackupPlan> => {
    const raw = await $fetch<unknown>('/api/admin/backup/plan');
    return normalizePlan(raw);
  };

  const saveBackupPlan = async (plan: BackupPlanWrite): Promise<BackupPlan> => {
    const raw = await $fetch<unknown>('/api/admin/backup/plan', {
      method: 'PUT',
      body: plan,
    });
    return normalizePlan(raw);
  };

  return { getBackupPlan, saveBackupPlan };
}
