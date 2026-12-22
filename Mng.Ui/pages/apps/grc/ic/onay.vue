<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import {
  grcCanApproveFallback,
  grcCurrentPersonId,
  grcIsYonetim,
  grcDay,
  grcGet,
  grcId,
  grcList,
  grcManagerOf,
  grcNotify,
  grcPersonName,
  grcRecomputeFinding,
  grcStatusMaps,
  grcText,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const loading = ref(true);
const errorText = ref('');
const rows = ref<GrcRow[]>([]);
const maps = ref<{ finding: Record<string, GrcRow>; action: Record<string, GrcRow> }>({ finding: {}, action: {} });
const managers = ref<Record<string, string>>({});
const rejectOpen = ref(false);
const rejectNote = ref('');
const selected = ref<GrcRow | null>(null);
const saving = ref(false);

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/ic' },
  { text: 'Kapanış onayları', disabled: true, href: '#' },
];

const talepId = computed(() => grcId(maps.value.action.talep));
const kapaliId = computed(() => grcId(maps.value.action.kapali));
const acikId = computed(() => grcId(maps.value.action.acik));

const pending = computed(() => rows.value.filter((row) => grcId(row.durumId) === talepId.value || grcText(row.durumId) === 'Kapanış talebi'));

function canDecide(row: GrcRow): boolean {
  const findingId = grcId(row.bulguId);
  const manager = managers.value[findingId] || '';
  if (manager && manager === grcCurrentPersonId()) return true;
  if (grcIsYonetim()) return true;
  if (!manager && grcCanApproveFallback()) return true;
  return false;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    maps.value = await grcStatusMaps();
    rows.value = await grcList('grc_ic_aksiyonlar', 'skip=0&limit=500&expand=true');
    const next: Record<string, string> = {};
    for (const row of pending.value) {
      const findingId = grcId(row.bulguId);
      if (!findingId || next[findingId] !== undefined) continue;
      const finding = await grcGet('grc_ic_bulgular', findingId, false);
      next[findingId] = await grcManagerOf(grcId(finding.sahipId));
    }
    managers.value = next;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay kutusu yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function approve(row: GrcRow) {
  saving.value = true;
  errorText.value = '';
  try {
    await grcUpdate('grc_ic_aksiyonlar', grcId(row), {
      durumId: kapaliId.value,
      kapanisTarihi: new Date().toISOString(),
      redGerekce: '',
    });
    await grcNotify(grcId(row.sorumluId), 'Kapanış onaylandı', String(row.aciklama || ''), `/apps/grc/ic/${grcId(row.bulguId)}`);
    await grcRecomputeFinding(grcId(row.bulguId));
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Onay yazılamadı.';
  } finally {
    saving.value = false;
  }
}

function openReject(row: GrcRow) {
  selected.value = row;
  rejectNote.value = '';
  rejectOpen.value = true;
}

async function reject() {
  if (!selected.value) return;
  if (!rejectNote.value.trim()) {
    errorText.value = 'Red için gerekçe yazın.';
    return;
  }
  saving.value = true;
  try {
    await grcUpdate('grc_ic_aksiyonlar', grcId(selected.value), {
      durumId: acikId.value,
      redGerekce: rejectNote.value.trim(),
    });
    await grcNotify(grcId(selected.value.sorumluId), 'Kapanış reddedildi', rejectNote.value.trim(), `/apps/grc/ic/${grcId(selected.value.bulguId)}`);
    await grcRecomputeFinding(grcId(selected.value.bulguId));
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
    <BaseBreadcrumb title="Kapanış onayları" :breadcrumbs="breadcrumbs" />
    <v-alert type="info" variant="tonal" class="mb-4">
      Onaycı, bulgu sahibinin yöneticisidir. Yönetici yoksa GRC İç Kontrol bakar. Red gerekçesi zorunludur.
    </v-alert>
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Talepler yükleniyor.</div>
    <v-card v-else variant="outlined" class="rounded-lg">
      <v-table density="comfortable" class="grc-table">
        <thead>
          <tr>
            <th>Kod</th>
            <th>Bulgu</th>
            <th>Aksiyon</th>
            <th>Sorumlu</th>
            <th>Hedef</th>
            <th>Not</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="pending.length === 0">
            <td colspan="7" class="text-medium-emphasis">Bekleyen kapanış talebi yok.</td>
          </tr>
          <tr v-for="row in pending" :key="grcId(row)">
            <td>{{ row.kod }}</td>
            <td>
              <a class="text-primary" href="#" @click.prevent="navigateTo(`/apps/grc/ic/${grcId(row.bulguId)}`)">{{ grcText(row.bulguId) || 'Kart' }}</a>
            </td>
            <td>{{ row.aciklama }}</td>
            <td>{{ grcPersonName(row.sorumluId) }}</td>
            <td>{{ grcDay(row.hedefTarih) || '—' }}</td>
            <td>{{ row.kapanisNotu || '—' }}</td>
            <td class="text-no-wrap">
              <v-btn v-if="canDecide(row)" size="small" color="primary" class="mr-2" :loading="saving" @click="approve(row)">Onayla</v-btn>
              <v-btn v-if="canDecide(row)" size="small" variant="tonal" @click="openReject(row)">Reddet</v-btn>
            </td>
          </tr>
        </tbody>
      </v-table>
    </v-card>

    <v-dialog v-model="rejectOpen" max-width="520">
      <v-card>
        <v-card-title>Kapanışı reddet</v-card-title>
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
