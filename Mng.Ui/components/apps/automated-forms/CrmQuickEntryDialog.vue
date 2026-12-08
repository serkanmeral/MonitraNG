<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import OcRichTextEditor from '@/components/apps/operation-core/OcRichTextEditor.client.vue';
import { fetchFromDataGateway } from '@/services/apiService';
import { useAuthStore } from '@/stores/auth';
import { isOcRichTextEmpty } from '@/utils/ocRichText';
import { CRM_PRODUCT, crmId, crmRows } from '@/utils/crmQuickEntry';

const props = defineProps<{ modelValue: boolean }>();
const emit = defineEmits<{
  (e: 'update:modelValue', value: boolean): void;
  (e: 'saved'): void;
}>();

type Row = Record<string, unknown>;

const authStore = useAuthStore();
const open = computed({
  get: () => props.modelValue,
  set: (value: boolean) => emit('update:modelValue', value),
});

const loading = ref(false);
const saving = ref(false);
const loaded = ref(false);
const errorText = ref('');
const successText = ref('');
const accounts = ref<Row[]>([]);
const sources = ref<Row[]>([]);
const firm = ref('');
const sourceId = ref('');
const personName = ref('');
const personAddress = ref('');
const personPhone = ref('');
const personEmail = ref('');
const occurredAt = ref(nowLocal());
const status = ref<'planned' | 'done'>('done');
const mailState = ref<'planned' | 'done'>('planned');
const outcome = ref('');
const score = ref<number | null>(null);
const note = ref('');

const firmNames = computed(() => accounts.value.map((row) => String(row.name || '')).filter(Boolean));

function nowLocal(): string {
  const date = new Date();
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function sameName(left: string, right: string): boolean {
  return left.trim().toLocaleLowerCase('tr-TR') === right.trim().toLocaleLowerCase('tr-TR');
}

function personId(): string {
  const info = authStore.userInfo as { mng_person_id?: string; sub?: string } | null;
  return String(info?.mng_person_id || info?.sub || '').trim();
}

function shortCode(name: string): string {
  const folded = name
    .replace(/ç/g, 'c').replace(/Ç/g, 'C')
    .replace(/ğ/g, 'g').replace(/Ğ/g, 'G')
    .replace(/ı/g, 'i').replace(/İ/g, 'I')
    .replace(/ö/g, 'o').replace(/Ö/g, 'O')
    .replace(/ş/g, 's').replace(/Ş/g, 'S')
    .replace(/ü/g, 'u').replace(/Ü/g, 'U');
  const compact = folded.toUpperCase().replace(/[^A-Z0-9]/g, '');
  return (compact || 'FIRMA').slice(0, 12);
}

function uniqueShort(name: string): string {
  const used = new Set(accounts.value.map((row) => String(row.shortName || '').toUpperCase()));
  const base = shortCode(name);
  if (!used.has(base)) return base;
  for (let index = 2; index < 100; index += 1) {
    const suffix = String(index);
    const next = `${base.slice(0, 12 - suffix.length)}${suffix}`;
    if (!used.has(next)) return next;
  }
  return `${base.slice(0, 8)}${Date.now().toString().slice(-4)}`;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    const [accountPayload, sourcePayload] = await Promise.all([
      fetchFromDataGateway('/api/v1/data/crm_accounts?skip=0&limit=500&expand=false', 'GET'),
      fetchFromDataGateway('/api/v1/data/crm_sources?skip=0&limit=200', 'GET'),
    ]);
    accounts.value = crmRows(accountPayload);
    sources.value = crmRows(sourcePayload);
    loaded.value = true;
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Listeler yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function findProgramId(): Promise<string> {
  const rows = crmRows(await fetchFromDataGateway('/api/v1/data/crm_programs?skip=0&limit=50', 'GET'));
  const found = rows.find((row) => String(row.name || '') === 'KOSGEB');
  return crmId(found?.__dataId || found);
}

async function findStageId(): Promise<string> {
  const rows = crmRows(await fetchFromDataGateway('/api/v1/data/crm_stages?skip=0&limit=20', 'GET'));
  const found = rows.find((row) => String(row.key || '') === 'first_meeting');
  return crmId(found?.__dataId || found);
}

async function findAccountId(name: string): Promise<string> {
  const local = accounts.value.find((row) => sameName(String(row.name || ''), name));
  const localId = crmId(local?.__dataId || local);
  if (localId) return localId;
  const filter = `name:eq:${name}`;
  const rows = crmRows(await fetchFromDataGateway(
    `/api/v1/data/crm_accounts?skip=0&limit=5&expand=false&filter=${encodeURIComponent(filter)}`,
    'GET',
  ));
  const found = rows.find((row) => sameName(String(row.name || ''), name));
  return crmId(found?.__dataId || found);
}

async function findOpportunity(accountId: string): Promise<string> {
  const filter = `accountId:eq:${accountId},subject:eq:${CRM_PRODUCT}`;
  const rows = crmRows(await fetchFromDataGateway(
    `/api/v1/data/crm_opportunities?skip=0&limit=5&filter=${encodeURIComponent(filter)}`,
    'GET',
  ));
  return crmId(rows[0]?.__dataId || rows[0]);
}

async function saveContact(accountId: string): Promise<string> {
  const name = personName.value.trim();
  if (!name) return '';
  const address = personAddress.value.trim();
  const phone = personPhone.value.trim();
  const email = personEmail.value.trim();
  const filter = `accountId:eq:${accountId}`;
  const rows = crmRows(await fetchFromDataGateway(
    `/api/v1/data/crm_contacts?skip=0&limit=200&filter=${encodeURIComponent(filter)}`,
    'GET',
  ));
  const existing = rows.find((row) => sameName(String(row.name || ''), name));
  const body: Record<string, unknown> = { name };
  if (address) body.address = address;
  if (phone) body.phone = phone;
  if (email) body.email = email;
  if (existing) {
    const id = crmId(existing.__dataId || existing);
    await fetchFromDataGateway(`/api/v1/data/crm_contacts/${encodeURIComponent(id)}`, 'PUT', body);
    return id;
  }
  const created = await fetchFromDataGateway('/api/v1/data/crm_contacts', 'POST', { accountId, ...body });
  return crmId(created);
}

async function save() {
  errorText.value = '';
  successText.value = '';
  const name = String(firm.value || '').trim();
  const owner = personId();
  const contactName = personName.value.trim();
  const contactBits = [personAddress.value, personPhone.value, personEmail.value].some((value) => value.trim());
  if (!name) {
    errorText.value = 'Firma adı gerekli.';
    return;
  }
  const known = accounts.value.find((row) => sameName(String(row.name || ''), name));
  if (!known && !sourceId.value) {
    errorText.value = 'Yeni firma için kaynak gerekli.';
    return;
  }
  if (!contactName && contactBits) {
    errorText.value = 'Adres, telefon veya e-posta için kişi adı gerekli.';
    return;
  }
  if (personEmail.value.trim() && !personEmail.value.includes('@')) {
    errorText.value = 'E-posta adresi geçersiz.';
    return;
  }
  if (isOcRichTextEmpty(note.value)) {
    errorText.value = 'Not gerekli.';
    return;
  }
  if (!owner) {
    errorText.value = 'Oturumdaki kişi bulunamadı.';
    return;
  }
  saving.value = true;
  try {
    const stageId = await findStageId();
    if (!stageId) {
      errorText.value = 'İlk görüşme aşaması yok.';
      return;
    }
    let accountId = await findAccountId(name);
    let createdFirm = false;
    if (!accountId) {
      const programId = await findProgramId();
      if (!programId) {
        errorText.value = 'KOSGEB programı yok.';
        return;
      }
      const created = await fetchFromDataGateway('/api/v1/data/crm_accounts', 'POST', {
        name,
        shortName: uniqueShort(name),
        status: 'quiet',
        kind: 'target',
        qualification: 'candidate',
        sourceId: sourceId.value,
        programId,
        owner,
      });
      accountId = crmId(created) || await findAccountId(name);
      createdFirm = true;
    }
    if (!accountId) throw new Error('Firma kaydı açılmadı.');

    let opportunityId = await findOpportunity(accountId);
    let createdOpportunity = false;
    if (!opportunityId) {
      const created = await fetchFromDataGateway('/api/v1/data/crm_opportunities', 'POST', {
        accountId,
        subject: CRM_PRODUCT,
        stage: stageId,
        owner,
      });
      opportunityId = crmId(created);
      createdOpportunity = true;
    }

    const contactId = await saveContact(accountId);
    const when = occurredAt.value ? new Date(occurredAt.value).toISOString() : new Date().toISOString();
    const activity: Record<string, unknown> = {
      accountId,
      opportunityId: opportunityId || null,
      contactId: contactId || null,
      kind: 'meeting',
      status: status.value,
      occurredAt: when,
      body: note.value.trim(),
      staffIds: [owner],
      attendeeIds: contactId ? [contactId] : [],
      postponeCount: 0,
    };
    if (status.value === 'done') {
      if (outcome.value) activity.outcome = outcome.value;
      if (score.value) activity.score = score.value;
    }
    await fetchFromDataGateway('/api/v1/data/crm_activities', 'POST', activity);
    await fetchFromDataGateway('/api/v1/data/crm_activities', 'POST', {
      accountId,
      opportunityId: opportunityId || null,
      contactId: contactId || null,
      kind: 'email',
      status: mailState.value,
      occurredAt: when,
      body: mailState.value === 'done' ? 'E-posta gönderildi.' : 'E-posta gönderilmedi.',
      staffIds: [owner],
      attendeeIds: contactId ? [contactId] : [],
      postponeCount: 0,
    });

    const parts = [
      createdFirm ? 'Firma hedef olarak açıldı' : 'Var olan firma kullanıldı',
      createdOpportunity ? `${CRM_PRODUCT} fırsatı açıldı` : `${CRM_PRODUCT} fırsatı duruyordu`,
      contactId ? 'kişi yazıldı' : '',
      'görüşme yazıldı',
      mailState.value === 'done' ? 'e-posta gönderildi yazıldı' : 'e-posta gönderilmedi yazıldı',
    ].filter(Boolean);
    successText.value = `${parts.join('. ')}.`;
    firm.value = '';
    personName.value = '';
    personAddress.value = '';
    personPhone.value = '';
    personEmail.value = '';
    note.value = '';
    outcome.value = '';
    score.value = null;
    mailState.value = 'planned';
    occurredAt.value = nowLocal();
    emit('saved');
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kayıt yazılamadı.';
  } finally {
    saving.value = false;
  }
}

watch(
  () => props.modelValue,
  (visible) => {
    if (!visible) return;
    successText.value = '';
    load();
  },
);
</script>

<template>
  <v-dialog v-model="open" max-width="980" scrollable :persistent="saving">
    <v-card>
      <v-card-title class="d-flex align-center">
        <span>Hızlı kayıt</span>
        <v-spacer />
        <v-btn icon variant="text" :disabled="saving" @click="open = false">
          <v-icon icon="mdi-close" />
        </v-btn>
      </v-card-title>
      <v-divider />
      <v-card-text class="pt-4">
        <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
        <v-alert v-if="successText" type="success" variant="tonal" class="mb-4">{{ successText }}</v-alert>
        <div v-if="loading && !loaded" class="text-body-2">Listeler yükleniyor.</div>
        <v-row v-else>
          <v-col cols="12" md="6" class="d-flex flex-column ga-3">
            <div>
              <div class="text-subtitle-2">Firma</div>
              <div class="text-caption text-medium-emphasis">Yoksa hedef olarak açılır. Yeni firmada kaynak zorunlu.</div>
            </div>
            <v-combobox
              v-model="firm"
              :items="firmNames"
              label="Firma"
              variant="outlined"
              density="comfortable"
              hide-details
              clearable
            />
            <v-select
              v-model="sourceId"
              :items="sources"
              item-title="name"
              item-value="__dataId"
              label="Kaynak"
              variant="outlined"
              density="comfortable"
              hide-details
              clearable
            />
            <div class="mt-1">
              <div class="text-subtitle-2">Kişi</div>
              <div class="text-caption text-medium-emphasis">Ad boşsa kişi kartı açılmaz.</div>
            </div>
            <v-text-field
              v-model="personName"
              label="Kişi adı"
              variant="outlined"
              density="comfortable"
              hide-details
            />
            <v-row dense>
              <v-col cols="12" sm="6">
                <v-text-field
                  v-model="personPhone"
                  label="Telefon"
                  variant="outlined"
                  density="comfortable"
                  hide-details
                />
              </v-col>
              <v-col cols="12" sm="6">
                <v-text-field
                  v-model="personEmail"
                  label="E-posta"
                  variant="outlined"
                  density="comfortable"
                  hide-details
                />
              </v-col>
            </v-row>
            <v-textarea
              v-model="personAddress"
              label="Adres"
              variant="outlined"
              rows="3"
              no-resize
              hide-details
            />
          </v-col>
          <v-col cols="12" md="6" class="d-flex flex-column ga-3">
            <div>
              <div class="text-subtitle-2">Görüşme</div>
              <div class="text-caption text-medium-emphasis">Not görüşme olarak yazılır. Skor aşamayı ilerletmez.</div>
            </div>
            <v-text-field
              v-model="occurredAt"
              type="datetime-local"
              label="Başlangıç"
              variant="outlined"
              density="comfortable"
              hide-details
            />
            <v-row dense>
              <v-col cols="12" sm="4">
                <v-select
                  v-model="status"
                  :items="[
                    { title: 'Yapıldı', value: 'done' },
                    { title: 'Planlandı', value: 'planned' },
                  ]"
                  label="Hal"
                  variant="outlined"
                  density="comfortable"
                  hide-details
                />
              </v-col>
              <v-col v-if="status === 'done'" cols="12" sm="5">
                <v-select
                  v-model="outcome"
                  :items="[
                    { title: 'İlgili', value: 'interested' },
                    { title: 'Takip', value: 'follow_up' },
                    { title: 'Uygun değil', value: 'unfit' },
                  ]"
                  label="Sonuç"
                  variant="outlined"
                  density="comfortable"
                  hide-details
                  clearable
                />
              </v-col>
              <v-col v-if="status === 'done'" cols="12" sm="3">
                <v-select
                  v-model="score"
                  :items="[1, 2, 3, 4, 5]"
                  label="Skor"
                  variant="outlined"
                  density="comfortable"
                  hide-details
                  clearable
                />
              </v-col>
            </v-row>
            <div>
              <div class="text-subtitle-2">E-posta</div>
              <div class="text-caption text-medium-emphasis">Aynı fırsata ayrı satır olarak yazılır.</div>
            </div>
            <v-btn-toggle
              v-model="mailState"
              mandatory
              density="comfortable"
              color="primary"
              variant="outlined"
              divided
            >
              <v-btn value="planned" class="flex-grow-1">Gönderilmedi</v-btn>
              <v-btn value="done" class="flex-grow-1">Gönderildi</v-btn>
            </v-btn-toggle>
            <div class="text-subtitle-2">Not</div>
            <ClientOnly>
              <OcRichTextEditor v-model="note" placeholder="Görüşme notu" :min-height="220" />
            </ClientOnly>
          </v-col>
        </v-row>
      </v-card-text>
      <v-divider />
      <v-card-actions class="pa-4">
        <v-spacer />
        <v-btn variant="outlined" :disabled="saving" @click="open = false">Kapat</v-btn>
        <v-btn color="primary" variant="flat" :loading="saving" :disabled="loading" @click="save">Kaydet</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
