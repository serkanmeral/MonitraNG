export interface BackupResponse {
  id: string
  type: 'system' | 'domain'
  databaseName: string
  domainName?: string
  status: 'in_progress' | 'completed' | 'failed'
  startedAt: string
  completedAt?: string
  durationMs?: number
  sizeBytes?: number
  remoteCopies?: BackupRemoteCopy[]
  errorMessage?: string
  backupPath: string
}

export interface BackupRemoteCopy {
  name: string
  status: string
  fileCount: number
  fileBytes: number
  durationMs: number
  path: string
  errorMessage?: string | null
}

export interface BackupListResponse {
  backups: BackupResponse[]
  totalCount: number
}

export interface BackupRequest {
  databaseType?: 'mongodb' | 'postgresql'
  databaseName?: string
}

export interface FullBackupResponse {
  id: string
  status: string
  totalBackups: number
  successfulBackups: number
  failedBackups: number
  errorMessage?: string | null
  domainsBackedUp: string[]
}
