<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import { useAppI18n } from '@/composables/useAppI18n';
import { useBackupPlan, type BackupPlan } from '@/composables/useBackupPlan';
import { useAuthStore } from '@/stores/auth';

definePageMeta({ layout: 'default' });

const { t } = useAppI18n();
const auth = useAuthStore();
const { getBackupPlan, saveBackupPlan } = useBackupPlan();

interface TargetForm {
  id: string;
  name: string;
  endpoint: string;
  accessKey: string;
  secretKey: string;
  secretKeySet: boolean;
  prefix: string;
  keepDaily: number;
  keepWeekly: number;
  keepMonthly: number;
  enabled: boolean;
}

const loading = ref(true);
const saving = ref(false);
const loadError = ref('');
const saveMessage = ref('');
const saveError = ref('');
const storedPlan = ref<BackupPlan | null>(null);
const targets = ref<TargetForm[]>([]);

const breadcrumbs = computed(() => [
  { text: t('backupPlan.home'), disabled: false, href: '/' },
  { text: t('backupPlan.title'), disabled: true, href: '/apps/backup' },
]);

function applyPlan(plan: BackupPlan) {
  storedPlan.value = plan;
  targets.value = plan.targets.map((target) => ({
    id: target.id,
    name: target.name,
    endpoint: target.endpoint,
    accessKey: target.accessKey,
    secretKey: '',
    secretKeySet: target.secretKeySet,
    prefix: target.prefix,
    keepDaily: target.keepDaily,
    keepWeekly: target.keepWeekly,
    keepMonthly: target.keepMonthly,
    enabled: target.enabled,
  }));
}

function addTarget() {
  targets.value.push({
    id: '',
    name: '',
    endpoint: '',
    accessKey: '',
    secretKey: '',
    secretKeySet: false,
    prefix: 'offsite',
    keepDaily: 7,
    keepWeekly: 4,
    keepMonthly: 3,
    enabled: true,
  });
}

function removeTarget(index: number) {
  targets.value.splice(index, 1);
}

async function save() {
  const plan = storedPlan.value;
  if (!plan) return;
  saveMessage.value = '';
  saveError.value = '';
  saving.value = true;
  try {
    const saved = await saveBackupPlan({
      enabled: plan.enabled,
      hour: plan.hour,
      minute: plan.minute,
      timeoutSeconds: plan.timeoutSeconds,
      endpointUrl: plan.endpointUrl,
      targets: targets.value.map((target) => ({
        id: target.id || undefined,
        name: target.name.trim(),
        endpoint: target.endpoint.trim(),
        accessKey: target.accessKey.trim(),
        secretKey: target.secretKey.trim(),
        prefix: target.prefix.trim() || 'offsite',
        keepDaily: Number(target.keepDaily),
        keepWeekly: Number(target.keepWeekly),
        keepMonthly: Number(target.keepMonthly),
        enabled: target.enabled,
      })),
    });
    applyPlan(saved);
    saveMessage.value = t('backupPlan.saved');
  } catch (error: unknown) {
    const data = (error as { data?: { error?: string } })?.data;
    saveError.value = data?.error || (error instanceof Error ? error.message : t('backupPlan.saveError'));
  } finally {
    saving.value = false;
  }
}

onMounted(async () => {
  if (!auth.isManager && !auth.isAdmin) {
    await navigateTo('/unauthorized');
    return;
  }
  try {
    applyPlan(await getBackupPlan());
  } catch (error: unknown) {
    loadError.value = error instanceof Error ? error.message : t('backupPlan.loadError');
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <div>
    <BaseBreadcrumb :title="t('backupPlan.title')" :breadcrumbs="breadcrumbs" />
    <p class="text-body-2 text-medium-emphasis mb-4">{{ t('backupPlan.subtitle') }}</p>

    <v-alert v-if="loadError" type="error" variant="tonal" class="mb-4">{{ loadError }}</v-alert>
    <v-progress-linear v-if="loading" indeterminate color="primary" class="mb-4" />

    <template v-else>
      <v-card class="mb-4">
        <v-card-title class="d-flex align-center">
          <span>{{ t('backupPlan.targets') }}</span>
          <v-spacer />
          <v-btn size="small" variant="tonal" color="primary" @click="addTarget">{{ t('backupPlan.addTarget') }}</v-btn>
        </v-card-title>
        <v-card-text>
          <p class="text-body-2 text-medium-emphasis mb-4">{{ t('backupPlan.targetsHint') }}</p>
          <p v-if="!targets.length" class="text-medium-emphasis">{{ t('backupPlan.noTargets') }}</p>

          <v-card v-for="(target, index) in targets" :key="target.id || index" variant="outlined" class="mb-3">
            <v-card-text>
              <v-row>
                <v-col cols="12" md="4">
                  <v-text-field v-model="target.name" :label="t('backupPlan.targetName')" />
                </v-col>
                <v-col cols="12" md="8">
                  <v-text-field v-model="target.endpoint" :label="t('backupPlan.targetEndpoint')" />
                </v-col>
                <v-col cols="12" md="6">
                  <v-text-field v-model="target.accessKey" :label="t('backupPlan.accessKey')" />
                </v-col>
                <v-col cols="12" md="6">
                  <v-text-field
                    v-model="target.secretKey"
                    type="password"
                    :label="t('backupPlan.secretKey')"
                    :hint="target.secretKeySet ? t('backupPlan.secretKeep') : ''"
                    :persistent-hint="target.secretKeySet"
                  />
                </v-col>
                <v-col cols="12" sm="4">
                  <v-text-field v-model="target.prefix" :label="t('backupPlan.prefix')" />
                </v-col>
                <v-col cols="4" sm="2">
                  <v-text-field v-model.number="target.keepDaily" type="number" min="1" :label="t('backupPlan.keepDaily')" />
                </v-col>
                <v-col cols="4" sm="2">
                  <v-text-field v-model.number="target.keepWeekly" type="number" min="1" :label="t('backupPlan.keepWeekly')" />
                </v-col>
                <v-col cols="4" sm="2">
                  <v-text-field v-model.number="target.keepMonthly" type="number" min="1" :label="t('backupPlan.keepMonthly')" />
                </v-col>
                <v-col cols="12" class="d-flex align-center">
                  <v-switch v-model="target.enabled" :label="t('backupPlan.targetEnabled')" color="primary" hide-details />
                  <v-spacer />
                  <v-btn variant="text" color="error" @click="removeTarget(index)">{{ t('backupPlan.remove') }}</v-btn>
                </v-col>
              </v-row>
            </v-card-text>
          </v-card>
        </v-card-text>
      </v-card>

      <v-alert v-if="saveMessage" type="success" variant="tonal" class="mb-3">{{ saveMessage }}</v-alert>
      <v-alert v-if="saveError" type="error" variant="tonal" class="mb-3">{{ saveError }}</v-alert>
      <v-btn color="primary" :loading="saving" :disabled="!storedPlan" @click="save">{{ t('backupPlan.save') }}</v-btn>
    </template>
  </div>
</template>
