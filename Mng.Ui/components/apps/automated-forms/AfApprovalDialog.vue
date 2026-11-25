<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue';
import { fetchFromDataGateway } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';
import { formatTrDisplayDate } from '@/utils/trDisplayDate';

const props = defineProps<{
  open: boolean;
  expenseId: string;
}>();

const emit = defineEmits<{
  close: [];
  changed: [];
  preview: [file: unknown];
}>();

const authStore = useAuthStore();
const loading = ref(false);
const acting = ref(false);
const errorText = ref('');
const doneText = ref('');
const header = ref<any>(null);
const lines = ref<any[]>([]);
const amounts = ref<Record<string, string>>({});
const showAllFiles = ref<Record<string, boolean>>({});
const rejectId = ref('');
const rejectReason = ref('');
const bulkRejectOpen = ref(false);
const bulkReason = ref('');
const bulkApproveOpen = ref(false);
let closeTimer = 0;

const paymentLabels: Record<string, string> = {
  cepten: 'Cepten',
  sirket_karti: 'Şirket kartı',
  avans: 'Avans',
};

const statusLabels: Record<string, string> = {
  bekliyor: 'Bekliyor',
  onaylandi: 'Onaylandı',
  reddedildi: 'Reddedildi',
  taslak: 'Taslak',
};

const pending = computed(() => lines.value.filter((row) => row?.durum === 'bekliyor'));
const decided = computed(() => lines.value.filter((row) => row?.durum && row.durum !== 'bekliyor'));

function personId(): string {
  const info = authStore.userInfo;
  return String(info?.mng_person_id || info?.sub || '').trim();
}

function groupText(): string {
  return (authStore.userGroups || []).map((group) => String(group).trim()).filter(Boolean).join(',');
}

function personName(value: any): string {
  if (value == null || value === '') return '—';
  if (typeof value === 'string') return value;
  const first = value.firstName || value.FirstName || '';
  const last = value.lastName || value.LastName || '';
  const full = `${first} ${last}`.trim();
  return full || value.displayName || value.DisplayName || value.username || value.userName || '—';
}

function money(value: unknown): string {
  const number = Number(value);
  if (!Number.isFinite(number)) return '—';
  return `${new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(number)} ₺`;
}

function gross(row: any): number {
  const number = Number(row?.talepTutari);
  return Number.isFinite(number) ? Math.round(number * 100) / 100 : 0;
}

function typedAmount(row: any): number | null {
  const raw = amounts.value[row.__dataId];
  if (raw == null || String(raw).trim() === '') return null;
  const number = Number(String(raw).replace(',', '.'));
  if (!Number.isFinite(number)) return null;
  return Math.round(number * 100) / 100;
}

function amountValid(row: any): boolean {
  const amount = typedAmount(row);
  if (amount == null) return false;
  return amount > 0 && amount <= gross(row) + 0.001;
}

function relationName(value: any): string {
  if (value == null || value === '') return '—';
  if (typeof value === 'object') return String(value.ad || value.no || value.__dataId || '—');
  return String(value);
}

function fileItems(value: any): any[] {
  if (value == null || value === '') return [];
  return (Array.isArray(value) ? value : [value]).filter(Boolean);
}

function fileLabel(file: any): string {
  if (file && typeof file === 'object' && file.file_name) {
    const base = String(file.file_name);
    const ext = typeof file.file_ext === 'string' ? file.file_ext : '';
    if (!ext) return base;
    const suffix = ext.startsWith('.') ? ext : `.${ext}`;
    return base.toLowerCase().endsWith(suffix.toLowerCase()) ? base : base + suffix;
  }
  const path = typeof file === 'string' ? file : String(file?.path || '');
  return path.split('/').pop() || 'Dosya';
}

function asList(payload: any): any[] {
  if (Array.isArray(payload)) return payload;
  if (Array.isArray(payload?.data)) return payload.data;
  if (Array.isArray(payload?.items)) return payload.items;
  return [];
}

function asRecord(payload: any): any {
  if (Array.isArray(payload)) return payload[0] || null;
  if (Array.isArray(payload?.data)) return payload.data[0] || null;
  if (payload?.data && typeof payload.data === 'object') return payload.data;
  return payload || null;
}

function actionFailed(result: any): boolean {
  const failed = Number(result?.failed ?? result?.Failed ?? 0);
  const written = Number(result?.written ?? result?.Written ?? 0);
  return failed > 0 || written < 1;
}

async function load() {
  if (!props.expenseId) return;
  loading.value = true;
  errorText.value = '';
  try {
    const [expense, linePayload] = await Promise.all([
      fetchFromDataGateway(`/api/v1/data/masraf/${encodeURIComponent(props.expenseId)}?expand=true`),
      fetchFromDataGateway(
        `/api/v1/data/masraf_kalemleri?skip=0&limit=100&expand=true&filter=${encodeURIComponent(`masrafId:eq:${props.expenseId}`)}`
      ),
    ]);
    header.value = asRecord(expense);
    lines.value = asList(linePayload);
    const next: Record<string, string> = {};
    for (const row of lines.value) {
      if (row?.durum !== 'bekliyor' || !row.__dataId) continue;
      const current = amounts.value[row.__dataId];
      next[row.__dataId] = current != null && String(current).trim() !== '' ? current : String(gross(row));
    }
    amounts.value = next;
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Masraf açılamadı.';
  } finally {
    loading.value = false;
  }
}

async function postAction(dataset: string, action: string, body: Record<string, unknown>) {
  return fetchFromDataGateway(
    `/api/v1/data/${encodeURIComponent(dataset)}/actions/${encodeURIComponent(action)}`,
    'POST',
    body
  );
}

async function approveRow(row: any) {
  if (!amountValid(row) || acting.value) return;
  acting.value = true;
  errorText.value = '';
  try {
    const result = await postAction('masraf_kalemleri', 'onayla', {
      dataId: row.__dataId,
      actorId: personId(),
      actorGroups: groupText(),
      onaylananTutar: typedAmount(row),
    });
    if (actionFailed(result)) {
      errorText.value = 'Kalem onaylanamadı. Tutar sıfırdan büyük ve talep tutarının altında ya da ona eşit olmalı.';
      return;
    }
    await afterDecision();
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Kalem onaylanamadı.';
  } finally {
    acting.value = false;
  }
}

function startReject(row: any) {
  rejectId.value = rejectId.value === row.__dataId ? '' : row.__dataId;
  rejectReason.value = '';
  errorText.value = '';
}

async function rejectRow(row: any) {
  const reason = rejectReason.value.trim();
  if (!reason || acting.value) return;
  acting.value = true;
  errorText.value = '';
  try {
    const result = await postAction('masraf_kalemleri', 'reddet', {
      dataId: row.__dataId,
      actorId: personId(),
      actorGroups: groupText(),
      redNedeni: reason,
    });
    if (actionFailed(result)) {
      errorText.value = 'Kalem reddedilemedi.';
      return;
    }
    rejectId.value = '';
    rejectReason.value = '';
    await afterDecision();
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Kalem reddedilemedi.';
  } finally {
    acting.value = false;
  }
}

const bulkApproveSummary = computed(() => {
  const rows = pending.value.filter((row) => amountValid(row));
  const total = rows.reduce((sum, row) => sum + (typedAmount(row) || 0), 0);
  return { count: rows.length, total };
});

function askBulkApprove() {
  if (pending.value.some((row) => !amountValid(row))) {
    errorText.value = 'Onaylanan tutar her bekleyen kalemde dolu, sıfırdan büyük ve talep tutarını aşmayan bir sayı olmalı.';
    return;
  }
  errorText.value = '';
  bulkApproveOpen.value = true;
}

async function approveAll() {
  if (acting.value) return;
  acting.value = true;
  errorText.value = '';
  bulkApproveOpen.value = false;
  try {
    for (const row of pending.value) {
      const result = await postAction('masraf_kalemleri', 'onayla', {
        dataId: row.__dataId,
        actorId: personId(),
        actorGroups: groupText(),
        onaylananTutar: typedAmount(row),
      });
      if (actionFailed(result)) {
        errorText.value = 'Kalemlerden biri onaylanamadı. Kalan bekleyenler duruyor.';
        break;
      }
    }
    await afterDecision();
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Toplu onay yazılamadı.';
    await load();
  } finally {
    acting.value = false;
  }
}

async function rejectAll() {
  const reason = bulkReason.value.trim();
  if (!reason || acting.value) return;
  acting.value = true;
  errorText.value = '';
  try {
    const result = await postAction('masraf_kalemleri', 'masrafiReddet', {
      masrafId: props.expenseId,
      actorId: personId(),
      actorGroups: groupText(),
      redNedeni: reason,
    });
    if (actionFailed(result)) {
      errorText.value = 'Masraf reddedilemedi.';
      return;
    }
    bulkRejectOpen.value = false;
    bulkReason.value = '';
    await afterDecision();
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Masraf reddedilemedi.';
  } finally {
    acting.value = false;
  }
}

async function afterDecision() {
  await load();
  emit('changed');
  if (pending.value.length === 0 && !errorText.value) {
    doneText.value = 'Karar tamam.';
    closeTimer = window.setTimeout(() => emit('close'), 900);
  }
}

function close() {
  if (acting.value) return;
  emit('close');
}

watch(
  () => [props.open, props.expenseId] as const,
  ([open]) => {
    window.clearTimeout(closeTimer);
    doneText.value = '';
    errorText.value = '';
    showAllFiles.value = {};
    rejectId.value = '';
    rejectReason.value = '';
    bulkReason.value = '';
    bulkApproveOpen.value = false;
    bulkRejectOpen.value = false;
    if (open) load();
  }
);

onBeforeUnmount(() => window.clearTimeout(closeTimer));
</script>

<template>
  <v-dialog :model-value="open" max-width="1100" persistent scrollable @update:model-value="(value) => !value && close()">
    <v-card>
      <v-card-title class="d-flex align-center flex-wrap ga-2 pa-4">
        <span class="text-h6">{{ header?.no || 'Onay' }}</span>
        <v-chip size="small" variant="tonal">{{ personName(header?.kisiId) }}</v-chip>
        <v-chip v-if="header?.durum" size="small" color="info" variant="tonal">Onayda</v-chip>
        <v-spacer />
        <v-btn variant="text" :disabled="acting" @click="close">Kapat</v-btn>
      </v-card-title>
      <v-card-text>
        <div v-if="header" class="d-flex flex-wrap ga-4 mb-4 text-body-2">
          <div><span class="text-medium-emphasis">Açıklama</span><div>{{ header.aciklama || '—' }}</div></div>
          <div>
            <span class="text-medium-emphasis">Tarih</span>
            <div>{{ formatTrDisplayDate(header.baslangic) || '—' }} – {{ formatTrDisplayDate(header.bitis) || '—' }}</div>
          </div>
          <div>
            <span class="text-medium-emphasis">Ödeme</span>
            <div>{{ paymentLabels[header.odemeTipi] || header.odemeTipi || '—' }}</div>
          </div>
          <div><span class="text-medium-emphasis">Talep</span><div>{{ money(header.talepTutari) }}</div></div>
          <div><span class="text-medium-emphasis">Bekleyen</span><div>{{ pending.length }} kalem</div></div>
        </div>

        <div class="d-flex justify-end ga-2 mb-3">
          <v-btn color="primary" variant="flat" :disabled="acting || pending.length === 0" @click="askBulkApprove">Tümünü onayla</v-btn>
          <v-btn color="error" variant="outlined" :disabled="acting || pending.length === 0" @click="bulkRejectOpen = true">Tümünü reddet</v-btn>
        </div>

        <v-alert v-if="doneText" type="success" variant="tonal" density="compact" class="mb-3">{{ doneText }}</v-alert>
        <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3">{{ errorText }}</v-alert>
        <div v-if="loading" class="text-body-2">Kalemler yükleniyor.</div>
        <p v-else-if="pending.length === 0" class="text-body-2 text-medium-emphasis">Bekleyen kalem kalmadı.</p>

        <v-table v-else density="comfortable">
          <thead>
            <tr>
              <th>Tarih</th>
              <th>Satıcı</th>
              <th>Tür</th>
              <th class="text-right">Talep</th>
              <th>Belgeler</th>
              <th style="width: 140px">Onaylanan</th>
              <th class="text-right">Karar</th>
            </tr>
          </thead>
          <tbody>
            <template v-for="row in pending" :key="row.__dataId">
              <tr>
                <td>{{ formatTrDisplayDate(row.tarih) || '—' }}</td>
                <td>{{ row.satici || '—' }}</td>
                <td>{{ relationName(row.turId) }}</td>
                <td class="text-right">{{ money(row.talepTutari) }}</td>
                <td>
                  <span v-if="fileItems(row.belgeler).length === 0" class="text-medium-emphasis">—</span>
                  <div v-else class="d-flex flex-wrap ga-1">
                    <v-chip
                      v-for="(file, index) in (showAllFiles[row.__dataId] ? fileItems(row.belgeler) : fileItems(row.belgeler).slice(0, 2))"
                      :key="index"
                      size="small"
                      variant="tonal"
                      color="primary"
                      class="cursor-pointer"
                      @click.stop="emit('preview', file)"
                    >
                      <span class="text-truncate" style="max-width: 140px">{{ fileLabel(file) }}</span>
                    </v-chip>
                    <v-chip
                      v-if="fileItems(row.belgeler).length > 2 && !showAllFiles[row.__dataId]"
                      size="small"
                      variant="outlined"
                      class="cursor-pointer"
                      @click.stop="showAllFiles[row.__dataId] = true"
                    >
                      +{{ fileItems(row.belgeler).length - 2 }}
                    </v-chip>
                  </div>
                </td>
                <td>
                  <v-text-field
                    v-model="amounts[row.__dataId]"
                    type="number"
                    density="compact"
                    variant="outlined"
                    hide-details
                    suffix="₺"
                    :disabled="acting"
                  />
                </td>
                <td class="text-right text-no-wrap">
                  <v-btn size="small" color="success" variant="flat" class="mr-2" :disabled="acting || !amountValid(row)" @click="approveRow(row)">Onayla</v-btn>
                  <v-btn size="small" color="error" variant="text" :disabled="acting" @click="startReject(row)">Reddet</v-btn>
                </td>
              </tr>
              <tr v-if="rejectId === row.__dataId">
                <td colspan="7">
                  <div class="d-flex align-center ga-2 py-2">
                    <v-text-field
                      v-model="rejectReason"
                      label="Red nedeni"
                      density="compact"
                      variant="outlined"
                      hide-details
                      autofocus
                      :disabled="acting"
                    />
                    <v-btn color="error" variant="flat" :disabled="acting || !rejectReason.trim()" @click="rejectRow(row)">Reddet</v-btn>
                  </div>
                </td>
              </tr>
            </template>
          </tbody>
        </v-table>

        <v-expansion-panels v-if="decided.length" class="mt-4">
          <v-expansion-panel>
            <v-expansion-panel-title>Kararı verilmiş ({{ decided.length }})</v-expansion-panel-title>
            <v-expansion-panel-text>
              <v-table density="compact">
                <thead>
                  <tr>
                    <th>Tarih</th>
                    <th>Satıcı</th>
                    <th class="text-right">Talep</th>
                    <th>Durum</th>
                    <th>Not</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="row in decided" :key="row.__dataId">
                    <td>{{ formatTrDisplayDate(row.tarih) || '—' }}</td>
                    <td>{{ row.satici || '—' }}</td>
                    <td class="text-right">{{ money(row.talepTutari) }}</td>
                    <td>{{ statusLabels[row.durum] || row.durum }}</td>
                    <td>{{ row.durum === 'reddedildi' ? (row.redNedeni || '—') : money(row.onaylananTutar) }}</td>
                  </tr>
                </tbody>
              </v-table>
            </v-expansion-panel-text>
          </v-expansion-panel>
        </v-expansion-panels>
      </v-card-text>
    </v-card>
  </v-dialog>

  <v-dialog v-model="bulkApproveOpen" max-width="420">
    <v-card>
      <v-card-title>Tümünü onayla</v-card-title>
      <v-card-text>
        {{ bulkApproveSummary.count }} kalem, {{ money(bulkApproveSummary.total) }} onaylanacak.
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="bulkApproveOpen = false">Vazgeç</v-btn>
        <v-btn color="primary" variant="flat" :loading="acting" @click="approveAll">Onayla</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-dialog v-model="bulkRejectOpen" max-width="480">
    <v-card>
      <v-card-title>Tümünü reddet</v-card-title>
      <v-card-text>
        <p class="text-body-2 mb-3">Bekleyen kalemlerin hepsi bu nedenle reddedilir. Kararı verilmiş kalem durur.</p>
        <v-textarea v-model="bulkReason" label="Red nedeni" rows="3" auto-grow />
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="bulkRejectOpen = false">Vazgeç</v-btn>
        <v-btn color="error" variant="flat" :disabled="!bulkReason.trim()" :loading="acting" @click="rejectAll">Reddet</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
