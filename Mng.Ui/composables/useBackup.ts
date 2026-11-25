import type { BackupResponse, BackupListResponse, BackupRequest, FullBackupResponse } from '@/types/backup'

const FULL_BACKUP_TIMEOUT_MS = 60 * 60 * 1000

export const useBackup = () => {
  /**
   * Get domain backup list
   */
  const getDomainBackups = async (domainName: string, databaseName?: string): Promise<BackupListResponse> => {
    const query = databaseName ? `?databaseName=${encodeURIComponent(databaseName)}` : ''
    return $fetch<BackupListResponse>(`/api/admin/backup/domain/${encodeURIComponent(domainName)}${query}`)
  }

  /**
   * Create domain backup
   */
  const createDomainBackup = async (domainName: string, request?: BackupRequest): Promise<BackupResponse> => {
    return $fetch<BackupResponse>(`/api/admin/backup/domain/${encodeURIComponent(domainName)}`, {
      method: 'POST',
      body: request || { databaseType: 'mongodb' },
    })
  }

  /**
   * Start the same full backup the nightly scheduler calls.
   * The request stays open until MngAdmin finishes.
   */
  const createFullBackup = async (): Promise<FullBackupResponse> => {
    return $fetch<FullBackupResponse>('/api/admin/backup/full', {
      method: 'POST',
      timeout: FULL_BACKUP_TIMEOUT_MS,
    })
  }

  /**
   * Get backup status by ID
   */
  const getBackupStatus = async (backupId: string): Promise<BackupResponse> => {
    return $fetch<BackupResponse>(`/api/admin/backup/${encodeURIComponent(backupId)}`)
  }

  /**
   * Get system backup list
   */
  const getSystemBackups = async (databaseName?: string): Promise<BackupListResponse> => {
    const query = databaseName ? `?databaseName=${encodeURIComponent(databaseName)}` : ''
    return $fetch<BackupListResponse>(`/api/admin/backup/system${query}`)
  }

  return {
    getDomainBackups,
    createDomainBackup,
    createFullBackup,
    getBackupStatus,
    getSystemBackups,
  }
}
