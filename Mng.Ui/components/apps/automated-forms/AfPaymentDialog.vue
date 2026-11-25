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
const payDate = ref('');
const confirmOpen = ref(false);
const showAllFiles = ref<Record<string, boolean>>({});
let closeTimer = 0;

const approved = computed(() => lines.value.filter((row) => row?.durum === 'onaylandi'));

function todayInput(): string {
  const now = new Date();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return `${now.getFullYear()}-${month}-${day}`;
}

function personId(): string {
  const info = authStore.userInfo;
  return String(info?.mng_person_id || info?.sub || '').trim();
}

function groups(): string[] {
  return (authStore.userGroups || []).map((group) => String(group).trim()).filter(Boolean);
}

function personKey(value: any): string {
  if (value == null || value === '') return '';
  if (typeof value === 'string') return value.trim();
  if (typeof value === 'object') return String(value.__dataId || value.id || value.userId || '').trim();
  return String(value).trim();
}

function personName(value: any): string {
  if (value == null || value === '') return '—';
  if (typeof value === 'string') return value;
  const full = `${value.firstName || value.FirstName || ''} ${value.lastName || value.LastName || ''}`.trim();
  return full || value.displayName || value.DisplayName || value.username || value.userName || '—';
}

function money(value: unknown): string {
  const number = Number(value);
  if (!Number.isFinite(number)) return '—';
  return `${new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(number)} ₺`;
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

const ownExpense = computed(() => {
  const owner = personKey(header.value?.kisiId);
  return !!owner && owner === personId();
});

const canPay = computed(() => {
  const allowed = groups().some((group) => group === 'Yonetim' || group === 'idari isler' || group === 'admins');
  return allowed && !ownExpense.value && !!payDate.value && Number(header.value?.odenecekTutar) > 0;
});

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
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Masraf açılamadı.';
  } finally {
    loading.value = false;
  }
}

async function pay() {
  if (!canPay.value || acting.value) return;
  acting.value = true;
  errorText.value = '';
  confirmOpen.value = false;
  try {
    const [year, month, day] = payDate.value.split('-').map(Number);
    const result = await fetchFromDataGateway('/api/v1/data/masraf/actions/ode', 'POST', {
      masrafId: props.expenseId,
      actorId: personId(),
      actorGroups: groups().join(','),
      odemeTarihi: new Date(Date.UTC(year, month - 1, day)).toISOString(),
    });
    const failed = Number(result?.failed ?? result?.Failed ?? 0);
    const written = Number(result?.written ?? result?.Written ?? 0);
    if (failed > 0 || written < 1) {
      errorText.value = 'Ödeme yazılamadı.';
      return;
    }
    doneText.value = 'Ödendi.';
    emit('changed');
    closeTimer = window.setTimeout(() => emit('close'), 900);
  } catch (error: any) {
    errorText.value = error?.data?.error?.message || error?.message || 'Ödeme yazılamadı.';
  } finally {
    acting.value = false;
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
    confirmOpen.value = false;
    showAllFiles.value = {};
    payDate.value = todayInput();
    if (open) load();
  }
);

onBeforeUnmount(() => window.clearTimeout(closeTimer));
</script>

<template>
  <v-dialog :model-value="open" max-width="980" persistent scrollable @update:model-value="(value) => !value && close()">
    <v-card>
      <v-card-title class="d-flex align-center flex-wrap ga-2 pa-4">
        <span class="text-h6">{{ header?.no || 'Ödeme' }}</span>
        <v-chip size="small" variant="tonal">{{ personName(header?.kisiId) }}</v-chip>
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
          <div><span class="text-medium-emphasis">Ödeme</span><div>Cepten</div></div>
          <div><span class="text-medium-emphasis">Ödenecek</span><div>{{ money(header.odenecekTutar) }}</div></div>
        </div>

        <v-alert v-if="doneText" type="success" variant="tonal" density="compact" class="mb-3">{{ doneText }}</v-alert>
        <v-alert v-if="ownExpense" type="info" variant="tonal" density="compact" class="mb-3">Kendi masrafınızı ödeyemezsiniz.</v-alert>
        <v-alert v-if="errorText" type="error" variant="tonal" density="compact" class="mb-3">{{ errorText }}</v-alert>
        <div v-if="loading" class="text-body-2">Kalemler yükleniyor.</div>
        <p v-else-if="approved.length === 0" class="text-body-2 text-medium-emphasis">Onaylı kalem yok.</p>

        <v-table v-else density="comfortable">
          <thead>
            <tr>
              <th>Tarih</th>
              <th>Satıcı</th>
              <th>Tür</th>
              <th class="text-right">Onaylanan</th>
              <th>Belgeler</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in approved" :key="row.__dataId">
              <td>{{ formatTrDisplayDate(row.tarih) || '—' }}</td>
              <td>{{ row.satici || '—' }}</td>
              <td>{{ relationName(row.turId) }}</td>
              <td class="text-right">{{ money(row.onaylananTutar) }}</td>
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
                    :title="fileLabel(file)"
                    @click.stop="emit('preview', file)"
                  >
                    <v-icon icon="mdi-file" size="14" class="mr-1" />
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
            </tr>
          </tbody>
        </v-table>

        <div class="d-flex align-center justify-end ga-3 mt-4">
          <v-text-field
            v-model="payDate"
            type="date"
            label="Ödeme tarihi"
            density="compact"
            variant="outlined"
            hide-details
            style="max-width: 220px"
            :disabled="acting || ownExpense"
          />
          <v-btn color="primary" variant="flat" :disabled="!canPay || acting" @click="confirmOpen = true">Öde</v-btn>
        </div>
      </v-card-text>
    </v-card>
  </v-dialog>

  <v-dialog v-model="confirmOpen" max-width="420">
    <v-card>
      <v-card-title>Öde</v-card-title>
      <v-card-text>{{ money(header?.odenecekTutar) }} ödenecek.</v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="confirmOpen = false">Vazgeç</v-btn>
        <v-btn color="primary" variant="flat" :loading="acting" @click="pay">Öde</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
