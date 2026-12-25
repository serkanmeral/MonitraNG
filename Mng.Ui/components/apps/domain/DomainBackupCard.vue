<template>
  <v-card elevation="10" class="mb-4">
    <v-card-title class="d-flex align-center justify-space-between">
      <div class="d-flex align-center">
        <v-icon class="mr-2">mdi-archive</v-icon>
        {{ t('domain.cards.backupInfo') }}
      </div>
      <div class="d-flex align-center gap-2">
        <v-btn
          icon=""
          size="small"
          variant="text"
          :loading="loading"
          @click="refreshBackups"
        >
          <RefreshIcon size="20" />
        </v-btn>
        <v-btn
          color="primary"
          size="small"
          prepend-icon="mdi-download"
          :loading="creatingBackup"
          @click="handleCreateBackup"
        >
          {{ t('domain.backup.createBackup') }}
        </v-btn>
      </div>
    </v-card-title>

    <v-divider />

    <v-card-text>
      <p class="text-body-2 text-medium-emphasis mb-4">{{ t('domain.backup.fullHint') }}</p>

      <!-- Success/Error Messages -->
      <v-alert
        v-if="actionMessage"
        :type="actionSuccess ? 'success' : 'error'"
        variant="tonal"
        class="mb-4"
        closable
        @click:close="actionMessage = null"
      >
        {{ actionMessage }}
      </v-alert>

      <!-- Loading State -->
      <div v-if="loading" class="text-center py-8">
        <v-progress-circular indeterminate color="primary" size="32" />
        <p class="mt-2">{{ t('domain.messages.loading') }}</p>
      </div>

      <!-- Empty State -->
      <div v-else-if="backups.length === 0" class="text-center py-8">
        <v-icon size="64" color="grey-lighten-1" class="mb-4">mdi-archive-off</v-icon>
        <p class="text-h6 mb-2">{{ t('domain.backup.noBackups') }}</p>
        <p class="text-body-2 text-medium-emphasis">{{ t('domain.backup.noBackupsDescription') }}</p>
      </div>

      <!-- Backup List -->
      <v-table v-else>
        <thead>
          <tr>
            <th class="text-left" />
            <th class="text-left">{{ t('domain.backup.status') }}</th>
            <th class="text-left">{{ t('domain.backup.database') }}</th>
            <th class="text-left">{{ t('domain.backup.created') }}</th>
            <th class="text-left">{{ t('domain.backup.size') }}</th>
            <th class="text-left">{{ t('domain.backup.duration') }}</th>
            <th class="text-left">{{ t('domain.backup.path') }}</th>
          </tr>
        </thead>
        <tbody>
          <template v-for="backup in backups" :key="backup.id">
            <tr>
              <td>
                <v-btn icon size="x-small" variant="text" @click="toggleRemote(backup.id)">
                  <v-icon>{{ expanded[backup.id] ? 'mdi-chevron-up' : 'mdi-chevron-down' }}</v-icon>
                </v-btn>
              </td>
              <td>
                <v-chip
                  :color="getStatusColor(backup.status)"
                  size="small"
                  variant="tonal"
                >
                  {{ getStatusLabel(backup.status) }}
                </v-chip>
              </td>
              <td>{{ backup.databaseName }}</td>
              <td>{{ formatDate(backup.startedAt) }}</td>
              <td>{{ backup.sizeBytes ? formatBytes(backup.sizeBytes) : '-' }}</td>
              <td>{{ backup.durationMs ? formatDuration(backup.durationMs) : '-' }}</td>
              <td class="text-caption font-mono">{{ backup.backupPath || '-' }}</td>
            </tr>
            <tr v-if="expanded[backup.id]">
              <td colspan="7" class="bg-grey-lighten-4">
                <div class="text-subtitle-2 py-2">{{ t('domain.backup.remoteTitle') }}</div>
                <p v-if="!backup.remoteCopies?.length" class="text-medium-emphasis pb-3">
                  {{ t('domain.backup.remoteNone') }}
                </p>
                <v-table v-else density="compact" class="mb-3 bg-transparent">
                  <thead>
                    <tr>
                      <th class="text-left">{{ t('domain.backup.remoteServer') }}</th>
                      <th class="text-left">{{ t('domain.backup.status') }}</th>
                      <th class="text-left">{{ t('domain.backup.fileCount') }}</th>
                      <th class="text-left">{{ t('domain.backup.fileSize') }}</th>
                      <th class="text-left">{{ t('domain.backup.duration') }}</th>
                      <th class="text-left">{{ t('domain.backup.path') }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="remote in backup.remoteCopies" :key="remote.name">
                      <td>{{ remote.name }}</td>
                      <td>
                        <v-chip :color="getStatusColor(remote.status)" size="small" variant="tonal">
                          {{ getStatusLabel(remote.status) }}
                        </v-chip>
                      </td>
                      <td>{{ remote.fileCount }}</td>
                      <td>{{ formatBytes(remote.fileBytes || 0) }}</td>
                      <td>{{ formatDuration(remote.durationMs || 0) }}</td>
                      <td class="text-caption font-mono">{{ remote.path || '-' }}</td>
                    </tr>
                  </tbody>
                </v-table>
              </td>
            </tr>
          </template>
        </tbody>
      </v-table>
    </v-card-text>
  </v-card>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { RefreshIcon } from 'vue-tabler-icons'
import type { BackupResponse } from '@/types/backup'
import { useBackup } from '@/composables/useBackup'

// Get i18n instance for legacy mode
const nuxtApp = useNuxtApp()
const i18n = nuxtApp.vueApp.config.globalProperties.$i18n
const t = (key: string, params?: any) => {
  if (i18n && i18n.t) {
    return i18n.t(key, params)
  }
  if (i18n?.global?.t) {
    return i18n.global.t(key, params)
  }
  return key
}

interface Props {
  domainName: string
}

const props = defineProps<Props>()

const { getDomainBackups, createFullBackup } = useBackup()
const backups = ref<BackupResponse[]>([])
const expanded = ref<Record<string, boolean>>({})
const loading = ref(false)
const creatingBackup = ref(false)
const actionMessage = ref<string | null>(null)
const actionSuccess = ref(false)

const getStatusColor = (status: string): string => {
  switch (status) {
    case 'completed':
      return 'success'
    case 'in_progress':
      return 'warning'
    case 'failed':
      return 'error'
    default:
      return 'grey'
  }
}

const getStatusLabel = (status: string): string => {
  const statusMap: Record<string, string> = {
    completed: t('domain.backup.statusCompleted'),
    in_progress: t('domain.backup.statusInProgress'),
    failed: t('domain.backup.statusFailed'),
  }
  return statusMap[status] || status
}

const formatDate = (dateString: string): string => {
  const date = new Date(dateString)
  return new Intl.DateTimeFormat('tr-TR', {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  }).format(date)
}

const formatBytes = (bytes: number): string => {
  if (bytes === 0) return '0 Bytes'
  const k = 1024
  const sizes = ['Bytes', 'KB', 'MB', 'GB', 'TB']
  const i = Math.floor(Math.log(bytes) / Math.log(k))
  return Math.round(bytes / Math.pow(k, i) * 100) / 100 + ' ' + sizes[i]
}

const formatDuration = (ms: number): string => {
  if (ms < 1000) return `${ms}ms`
  if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`
  const minutes = Math.floor(ms / 60000)
  const seconds = Math.floor((ms % 60000) / 1000)
  return `${minutes}m ${seconds}s`
}

const fetchBackups = async () => {
  if (!props.domainName) return

  loading.value = true
  try {
    const result = await getDomainBackups(props.domainName)
    backups.value = result.backups || []
  } catch (err: any) {
    console.error('Failed to fetch backups:', err)
    backups.value = []
    actionMessage.value = err.message || t('domain.backup.fetchError')
    actionSuccess.value = false
  } finally {
    loading.value = false
  }
}

const toggleRemote = (id: string) => {
  expanded.value[id] = !expanded.value[id]
}

const refreshBackups = async () => {
  await fetchBackups()
}

const applyFullBackupResult = (result: { status?: string; errorMessage?: string | null }) => {
  const status = String(result?.status || '')
  if (status === 'completed') {
    actionSuccess.value = true
    actionMessage.value = t('domain.backup.createSuccess')
  } else if (status === 'completed_with_errors') {
    actionSuccess.value = false
    actionMessage.value = t('domain.backup.createPartial')
  } else {
    actionSuccess.value = false
    actionMessage.value = result?.errorMessage || t('domain.backup.createError')
  }
}

const handleCreateBackup = async () => {
  if (!props.domainName) return

  creatingBackup.value = true
  actionMessage.value = null

  try {
    const result = await createFullBackup()
    applyFullBackupResult(result)
    await fetchBackups()
  } catch (err: any) {
    const payload = err?.data?.data || err?.data || err?.response?._data
    if (payload && typeof payload === 'object' && payload.status) {
      applyFullBackupResult(payload)
    } else {
      actionSuccess.value = false
      actionMessage.value = err.message || t('domain.backup.createError')
    }
    console.error('Failed to create backup:', err)
    await fetchBackups()
  } finally {
    creatingBackup.value = false
  }
}

onMounted(() => {
  fetchBackups()
})
</script>
