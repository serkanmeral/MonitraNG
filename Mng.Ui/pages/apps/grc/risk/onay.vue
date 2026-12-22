<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  grcRiskCanApproveFallback,
  grcRiskIsYonetim,
  grcRiskNotify,
  grcRiskStatusMap,
} from '@/composables/useGrcRisk';
import {
  grcCurrentPersonId,
  grcDay,
  grcGet,
  grcId,
  grcList,
  grcManagerOf,
  grcPersonName,
  grcText,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const saving = ref(false);
const errorText = ref('');
const risks = ref<GrcRow[]>([]);
const actions = ref<GrcRow[]>([]);
const maps = ref<Record<string, GrcRow>>({});
const managers = ref<Record<string, string>>({});
const rejectOpen = ref(false);
const rejectNote = ref('');
const rejectKind = ref<'kabul' | 'aksiyon'>('kabul');
const selectedRisk = ref<GrcRow | null>(null);
const selectedAction = ref<GrcRow | null>(null);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/risk' },
  { text: 'Risk onayları', disabled: true, href: '#' },
];

const pendingRisks = computed(() => risks.value.filter((row) => String(row.kabulDurum) === 'talep'));
const talepId = computed(() => grcId(maps.value.talep));
const pendingActions = computed(() => actions.value.filter((row) => grcId(row.durumId) === talepId.value || grcText(row.durumId) === 'Kapanış talebi'));

function canDecide(ownerId: string): boolean {
  const manager = managers.value[ownerId] || '';
  if (manager && manager === grcCurrentPersonId()) return true;
  if (grcRiskIsYonetim()) return true;
  if (!manager && grcRiskCanApproveFallback()) return true;
  return false;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcRiskStatusMap();
    const [riskRows, actionRows] = await Promise.all([
      grcList('grc_riskler', 'skip=0&limit=500&expand=true'),
      grcList('grc_risk_aksiyonlar', 'skip=0&limit=500&expand=true'),
    ]);
    risks.value = riskRows;
    actions.value = actionRows;
    const next: Record<string, string> = {};
    for (const row of pendingRisks.value) {
      const owner = grcId(row.sorumluId);
      if (owner && next[owner] === undefined) next[owner] = await grcManagerOf(owner);
    }
    for (const row of pendingActions.value) {
      const risk = await grcGet('grc_riskler', grcId(row.riskId), false);
      const owner = grcId(risk.sorumluId);
      if (owner && next[owner] === undefined) next[owner] = await grcManagerOf(owner);
    }
    managers.value = next;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay kutusu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function approveRisk(row: GrcRow) {
  saving.value = true;
  try {
    await grcUpdate('grc_riskler', grcId(row), { kabulDurum: 'kabul', kabulRedGerekce: '' });
    await grcRiskNotify(grcId(row.sorumluId), 'Risk kabul edildi', String(row.tanim || ''), `/apps/grc/risk/${grcId(row)}`);
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kabul yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function approveAction(row: GrcRow) {
  saving.value = true;
  try {
    await grcUpdate('grc_risk_aksiyonlar', grcId(row), {
      durumId: grcId(maps.value.kapali),
      kapanisTarihi: new Date().toISOString(),
      redGerekce: '',
      gecikmeli: false,
    });
    await grcRiskNotify(grcId(row.sorumluId), 'Risk aksiyonu kapandı', String(row.aciklama || ''), `/apps/grc/risk/${grcId(row.riskId)}`);
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function openRejectRisk(row: GrcRow) {
  selectedRisk.value = row;
  selectedAction.value = null;
  rejectKind.value = 'kabul';
  rejectNote.value = '';
  rejectOpen.value = true;
}

function openRejectAction(row: GrcRow) {
  selectedAction.value = row;
  selectedRisk.value = null;
  rejectKind.value = 'aksiyon';
  rejectNote.value = '';
  rejectOpen.value = true;
}

async function reject() {
  if (!rejectNote.value.trim()) {
    errorText.value = 'Red için gerekçe yazın.';
    return;
  }
  saving.value = true;
  try {
    if (rejectKind.value === 'kabul' && selectedRisk.value) {
      await grcUpdate('grc_riskler', grcId(selectedRisk.value), { kabulDurum: 'red', kabulRedGerekce: rejectNote.value.trim() });
      await grcRiskNotify(grcId(selectedRisk.value.sorumluId), 'Risk kabulü reddedildi', rejectNote.value.trim(), `/apps/grc/risk/${grcId(selectedRisk.value)}`);
    }
    if (rejectKind.value === 'aksiyon' && selectedAction.value) {
      await grcUpdate('grc_risk_aksiyonlar', grcId(selectedAction.value), {
        durumId: grcId(maps.value.acik),
        redGerekce: rejectNote.value.trim(),
      });
      await grcRiskNotify(grcId(selectedAction.value.sorumluId), 'Risk aksiyon kapanışı reddedildi', rejectNote.value.trim(), `/apps/grc/risk/${grcId(selectedAction.value.riskId)}`);
    }
    rejectOpen.value = false;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Red yazılamadı.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb title="Risk onayları" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Kabul ve aksiyon kapanışını risk sorumlusunun yöneticisi verir. Yönetici yoksa GRC Risk bakar. Yonetim de onaylar. Red gerekçesi zorunludur.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Talepler yükleniyor.</div>
    <template v-else>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Kabul talepleri</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Tanım</th>
              <th>Kalan</th>
              <th>Sorumlu</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="pendingRisks.length === 0">
              <td colspan="5" class="text-medium-emphasis">Bekleyen kabul talebi yok.</td>
            </tr>
            <tr v-for="row in pendingRisks" :key="grcId(row)">
              <td>
                <a class="text-primary" href="#" @click.prevent="navigateTo(`/apps/grc/risk/${grcId(row)}`)">{{ row.kod }}</a>
              </td>
              <td>{{ row.tanim }}</td>
              <td>{{ row.kalanSkor || 0 }} · <GrcToneChip :label="row.kalanSeviye" /></td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td class="text-no-wrap">
                <v-btn v-if="canDecide(grcId(row.sorumluId))" size="small" color="primary" class="mr-2" :loading="saving" @click="approveRisk(row)">Onayla</v-btn>
                <v-btn v-if="canDecide(grcId(row.sorumluId))" size="small" variant="tonal" @click="openRejectRisk(row)">Reddet</v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Aksiyon kapanışları</v-card-title>
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Risk</th>
              <th>Aksiyon</th>
              <th>Sorumlu</th>
              <th>Hedef</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="pendingActions.length === 0">
              <td colspan="6" class="text-medium-emphasis">Bekleyen kapanış talebi yok.</td>
            </tr>
            <tr v-for="row in pendingActions" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>
                <a class="text-primary" href="#" @click.prevent="navigateTo(`/apps/grc/risk/${grcId(row.riskId)}`)">{{ grcText(row.riskId) || 'Kart' }}</a>
              </td>
              <td>{{ row.aciklama }}</td>
              <td>{{ grcPersonName(row.sorumluId) }}</td>
              <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
              <td class="text-no-wrap">
                <v-btn v-if="canDecide(grcId((risks.find((item) => grcId(item) === grcId(row.riskId)) || {}).sorumluId))" size="small" color="primary" class="mr-2" :loading="saving" @click="approveAction(row)">Onayla</v-btn>
                <v-btn v-if="canDecide(grcId((risks.find((item) => grcId(item) === grcId(row.riskId)) || {}).sorumluId))" size="small" variant="tonal" @click="openRejectAction(row)">Reddet</v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card>
    </template>

    <v-dialog v-model="rejectOpen" max-width="520">
      <v-card>
        <v-card-title>Reddet</v-card-title>
        <v-card-text>
          <v-textarea v-model="rejectNote" label="Gerekçe" variant="outlined" rows="3" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="rejectOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="reject">Reddet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
