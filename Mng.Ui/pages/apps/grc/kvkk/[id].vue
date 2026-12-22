<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcToneChip from '@/components/apps/grc/GrcToneChip.vue';
import {
  kvkkCanEdit,
  kvkkCanPublish,
  kvkkDurumLabel,
  kvkkIds,
  kvkkUploadNotice,
  kvkkYonLabel,
} from '@/composables/useGrcKvkk';
import {
  grcCreate,
  grcGet,
  grcId,
  grcList,
  grcPeople,
  grcPersonName,
  grcText,
  grcUpdate,
  type GrcRow,
} from '@/composables/useGrcIc';

definePageMeta({ layout: 'default' });

const route = useRoute();
const faaliyetId = computed(() => String(route.params.id || ''));
const loading = ref(true);
const saving = ref(false);
const errorText = ref('');
const faaliyet = ref<GrcRow>({});
const envanter = ref<GrcRow>({});
const aktarimlar = ref<GrcRow[]>([]);
const history = ref<GrcRow[]>([]);
const people = ref<{ id: string; title: string }[]>([]);
const surecler = ref<GrcRow[]>([]);
const taraflar = ref<GrcRow[]>([]);
const kisiGruplari = ref<GrcRow[]>([]);
const kategoriler = ref<GrcRow[]>([]);
const amaclar = ref<GrcRow[]>([]);
const sebepler = ref<GrcRow[]>([]);
const alicilar = ref<GrcRow[]>([]);
const tedbirler = ref<GrcRow[]>([]);
const dayanaklar = ref<GrcRow[]>([]);
const noticeFile = ref<File[] | File | null>(null);
const transferOpen = ref(false);
const transferDraft = ref({ yon: 'yurtIci', tarafId: '', dayanakId: '', aciklama: '' });
const form = ref({
  ad: '',
  birim: '',
  surecId: '',
  sahipId: '',
  urunHizmet: '',
  sistemOrtam: '',
  tarafIds: [] as string[],
  durum: 'taslak',
});
const envForm = ref({
  kisiGrubuIds: [] as string[],
  veriKategoriIds: [] as string[],
  amacIds: [] as string[],
  hukukiSebepIds: [] as string[],
  aliciGrubuIds: [] as string[],
  tedbirIds: [] as string[],
  saklamaSuresi: '',
  yurtDisiAktarim: false,
  durum: 'taslak',
});

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/kvkk' },
  { text: 'Faaliyet kartı', disabled: true, href: '#' },
];

const canEdit = computed(() => kvkkCanEdit(faaliyet.value));
const noticeIds = computed(() => kvkkIds(faaliyet.value.dokumanIds));

async function ensureInventory(): Promise<GrcRow> {
  const rows = await grcList('grc_kvkk_envanter', `skip=0&limit=20&expand=true&filter=${encodeURIComponent(`faaliyetId:eq:${faaliyetId.value}`)}`);
  if (rows[0]) return rows[0];
  const created = await grcCreate('grc_kvkk_envanter', {
    faaliyetId: faaliyetId.value,
    kisiGrubuIds: [],
    veriKategoriIds: [],
    amacIds: [],
    hukukiSebepIds: [],
    aliciGrubuIds: [],
    tedbirIds: [],
    saklamaSuresi: '',
    yurtDisiAktarim: false,
    durum: 'taslak',
  });
  const id = grcId(created);
  return id ? grcGet('grc_kvkk_envanter', id) : created;
}

async function load() {
  loading.value = true;
  errorText.value = '';
  try {
    people.value = await grcPeople();
    faaliyet.value = await grcGet('grc_kvkk_faaliyetler', faaliyetId.value, true);
    envanter.value = await ensureInventory();
    const envId = grcId(envanter.value);
    const [surecRows, tarafRows, kisiRows, kategoriRows, amacRows, sebepRows, aliciRows, tedbirRows, dayanakRows, transferRows] = await Promise.all([
      grcList('grc_surecler'),
      grcList('grc_kvkk_taraflar'),
      grcList('grc_kvkk_kisi_gruplari'),
      grcList('grc_kvkk_veri_kategorileri'),
      grcList('grc_kvkk_isleme_amaclari'),
      grcList('grc_kvkk_hukuki_sebepler'),
      grcList('grc_kvkk_alici_gruplari'),
      grcList('grc_kvkk_tedbirler'),
      grcList('grc_kvkk_aktarim_dayanaklari'),
      envId
        ? grcList('grc_kvkk_aktarimlar', `skip=0&limit=200&expand=true&filter=${encodeURIComponent(`envanterId:eq:${envId}`)}`)
        : Promise.resolve([] as GrcRow[]),
    ]);
    surecler.value = surecRows;
    taraflar.value = tarafRows;
    kisiGruplari.value = kisiRows;
    kategoriler.value = kategoriRows;
    amaclar.value = amacRows;
    sebepler.value = sebepRows;
    alicilar.value = aliciRows;
    tedbirler.value = tedbirRows;
    dayanaklar.value = dayanakRows;
    aktarimlar.value = transferRows;
    form.value = {
      ad: String(faaliyet.value.ad || ''),
      birim: String(faaliyet.value.birim || ''),
      surecId: grcId(faaliyet.value.surecId),
      sahipId: grcId(faaliyet.value.sahipId),
      urunHizmet: String(faaliyet.value.urunHizmet || ''),
      sistemOrtam: String(faaliyet.value.sistemOrtam || ''),
      tarafIds: kvkkIds(faaliyet.value.tarafIds),
      durum: String(faaliyet.value.durum || 'taslak'),
    };
    envForm.value = {
      kisiGrubuIds: kvkkIds(envanter.value.kisiGrubuIds),
      veriKategoriIds: kvkkIds(envanter.value.veriKategoriIds),
      amacIds: kvkkIds(envanter.value.amacIds),
      hukukiSebepIds: kvkkIds(envanter.value.hukukiSebepIds),
      aliciGrubuIds: kvkkIds(envanter.value.aliciGrubuIds),
      tedbirIds: kvkkIds(envanter.value.tedbirIds),
      saklamaSuresi: String(envanter.value.saklamaSuresi || ''),
      yurtDisiAktarim: Boolean(envanter.value.yurtDisiAktarim),
      durum: String(envanter.value.durum || 'taslak'),
    };
    const hist = faaliyet.value.__history;
    history.value = Array.isArray(hist) ? (hist as GrcRow[]) : [];
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Faaliyet yüklenemedi.';
  } finally {
    loading.value = false;
  }
}

async function saveCard() {
  if (!canEdit.value) return;
  saving.value = true;
  errorText.value = '';
  try {
    const nextDurum = kvkkCanPublish() ? form.value.durum : 'taslak';
    await grcUpdate('grc_kvkk_faaliyetler', faaliyetId.value, {
      ad: form.value.ad.trim(),
      birim: form.value.birim.trim(),
      surecId: form.value.surecId || null,
      sahipId: form.value.sahipId || null,
      urunHizmet: form.value.urunHizmet.trim(),
      sistemOrtam: form.value.sistemOrtam.trim(),
      tarafIds: form.value.tarafIds,
      durum: nextDurum,
    });
    const envId = grcId(envanter.value);
    if (envId) {
      await grcUpdate('grc_kvkk_envanter', envId, {
        kisiGrubuIds: envForm.value.kisiGrubuIds,
        veriKategoriIds: envForm.value.veriKategoriIds,
        amacIds: envForm.value.amacIds,
        hukukiSebepIds: envForm.value.hukukiSebepIds,
        aliciGrubuIds: envForm.value.aliciGrubuIds,
        tedbirIds: envForm.value.tedbirIds,
        saklamaSuresi: envForm.value.saklamaSuresi.trim(),
        yurtDisiAktarim: envForm.value.yurtDisiAktarim,
        durum: kvkkCanPublish() ? envForm.value.durum : 'taslak',
      });
    }
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Kart yazılamadı.';
  } finally {
    saving.value = false;
  }
}

async function publishCard() {
  if (!kvkkCanPublish()) return;
  form.value.durum = 'yayinda';
  envForm.value.durum = 'yayinda';
  await saveCard();
}

async function uploadNotice() {
  if (!canEdit.value) return;
  const files = Array.isArray(noticeFile.value) ? noticeFile.value : noticeFile.value ? [noticeFile.value] : [];
  if (!files.length) return;
  saving.value = true;
  errorText.value = '';
  try {
    const ids = [...noticeIds.value];
    for (const file of files) ids.push(await kvkkUploadNotice(file));
    await grcUpdate('grc_kvkk_faaliyetler', faaliyetId.value, { dokumanIds: ids });
    noticeFile.value = null;
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aydınlatma belgesi yüklenemedi.';
  } finally {
    saving.value = false;
  }
}

async function addTransfer() {
  if (!canEdit.value) return;
  const envId = grcId(envanter.value);
  if (!envId) return;
  saving.value = true;
  errorText.value = '';
  try {
    await grcCreate('grc_kvkk_aktarimlar', {
      envanterId: envId,
      yon: transferDraft.value.yon,
      tarafId: transferDraft.value.tarafId || null,
      dayanakId: transferDraft.value.dayanakId || null,
      aciklama: transferDraft.value.aciklama.trim(),
      durum: 'taslak',
    });
    transferOpen.value = false;
    transferDraft.value = { yon: 'yurtIci', tarafId: '', dayanakId: '', aciklama: '' };
    await load();
  } catch (error: unknown) {
    errorText.value = (error as { message?: string })?.message || 'Aktarım yazılamadı.';
  } finally {
    saving.value = false;
  }
}

onMounted(load);
</script>

<template>
  <div>
    <BaseBreadcrumb :title="String(faaliyet.kod || 'Faaliyet kartı')" :breadcrumbs="breadcrumbs" />
    <v-alert v-if="errorText" type="error" variant="tonal" class="mb-4">{{ errorText }}</v-alert>
    <div v-else-if="loading" class="text-body-2">Faaliyet yükleniyor.</div>
    <template v-else>
      <v-alert type="info" variant="tonal" class="mb-4">
        Süreç sahibi taslağı doldurur. Yayını GRC KVKK yapar. Aydınlatma belgesi bu karta yüklenir; ayrı süreç yoktur.
      </v-alert>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-text class="d-flex flex-column ga-3">
          <div class="d-flex flex-wrap ga-2">
            <v-chip variant="tonal">{{ kvkkDurumLabel(faaliyet.durum) }}</v-chip>
            <v-chip variant="outlined">{{ envanter.kod || 'Envanter yok' }}</v-chip>
            <v-chip v-if="envanter.yurtDisiAktarim" color="warning" variant="tonal">Yurt dışı aktarım</v-chip>
          </div>
          <div class="text-body-2">Sahip: {{ grcPersonName(faaliyet.sahipId) }}</div>
          <v-text-field v-model="form.ad" label="Ad" variant="outlined" density="compact" :readonly="!canEdit" />
          <div class="d-flex flex-wrap ga-3">
            <v-text-field v-model="form.birim" label="Birim" variant="outlined" density="compact" :readonly="!canEdit" />
            <v-select v-model="form.surecId" :items="surecler" item-title="ad" item-value="__dataId" label="Süreç" variant="outlined" density="compact" clearable :readonly="!canEdit" />
            <v-select v-model="form.sahipId" :items="people" item-title="title" item-value="id" label="Süreç sahibi" variant="outlined" density="compact" :readonly="!canEdit" />
          </div>
          <v-text-field v-model="form.urunHizmet" label="Ürün veya hizmet" variant="outlined" density="compact" :readonly="!canEdit" />
          <v-text-field v-model="form.sistemOrtam" label="Sistem veya ortam" variant="outlined" density="compact" :readonly="!canEdit" />
          <v-select v-model="form.tarafIds" :items="taraflar" item-title="ad" item-value="__dataId" label="Taraflar" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <div v-if="canEdit" class="d-flex flex-wrap ga-3">
            <v-btn color="primary" :loading="saving" @click="saveCard">Kartı kaydet</v-btn>
            <v-btn v-if="kvkkCanPublish() && faaliyet.durum !== 'yayinda'" variant="tonal" :loading="saving" @click="publishCard">Yayınla</v-btn>
          </div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Envanter</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="envForm.kisiGrubuIds" :items="kisiGruplari" item-title="ad" item-value="__dataId" label="Kişi grupları" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-select v-model="envForm.veriKategoriIds" :items="kategoriler" item-title="ad" item-value="__dataId" label="Veri kategorileri" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-select v-model="envForm.amacIds" :items="amaclar" item-title="ad" item-value="__dataId" label="Amaçlar" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-select v-model="envForm.hukukiSebepIds" :items="sebepler" item-title="ad" item-value="__dataId" label="Hukuki sebepler" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-select v-model="envForm.aliciGrubuIds" :items="alicilar" item-title="ad" item-value="__dataId" label="Alıcı grupları" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-select v-model="envForm.tedbirIds" :items="tedbirler" item-title="ad" item-value="__dataId" label="Tedbirler" variant="outlined" density="compact" multiple chips :readonly="!canEdit" />
          <v-text-field v-model="envForm.saklamaSuresi" label="Saklama süresi" variant="outlined" density="compact" :readonly="!canEdit" />
          <v-switch v-model="envForm.yurtDisiAktarim" label="Yurt dışı aktarım" color="primary" :readonly="!canEdit" hide-details />
        </v-card-text>
      </v-card>

      <div class="d-flex align-center mb-3">
        <div class="text-subtitle-1">Aktarımlar</div>
        <v-spacer />
        <v-btn v-if="canEdit" size="small" color="primary" @click="transferOpen = true">Aktarım ekle</v-btn>
      </div>
      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-table density="comfortable" class="grc-table">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Yön</th>
              <th>Taraf</th>
              <th>Dayanak</th>
              <th>Açıklama</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="aktarimlar.length === 0">
              <td colspan="6" class="text-medium-emphasis">Bu envanterde aktarım yok.</td>
            </tr>
            <tr v-for="row in aktarimlar" :key="grcId(row)">
              <td>{{ row.kod }}</td>
              <td>{{ kvkkYonLabel(row.yon) }}</td>
              <td>{{ grcText(row.tarafId) || '—' }}</td>
              <td>{{ grcText(row.dayanakId) || '—' }}</td>
              <td>{{ row.aciklama || '—' }}</td>
              <td><GrcToneChip :label="kvkkDurumLabel(row.durum)" /></td>
            </tr>
          </tbody>
        </v-table>
      </v-card>

      <v-card variant="outlined" class="rounded-lg mb-4">
        <v-card-title>Aydınlatma belgeleri</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <div v-if="noticeIds.length === 0" class="text-medium-emphasis">Yüklü aydınlatma belgesi yok.</div>
          <div v-for="(id, index) in noticeIds" :key="id" class="text-body-2">Aydınlatma belgesi {{ index + 1 }}</div>
          <v-file-input v-if="canEdit" v-model="noticeFile" label="Belge" variant="outlined" density="compact" />
          <div v-if="canEdit">
            <v-btn variant="tonal" :loading="saving" @click="uploadNotice">Belgeyi yükle</v-btn>
          </div>
        </v-card-text>
      </v-card>

      <v-card variant="outlined" class="rounded-lg">
        <v-card-title>Geçmiş</v-card-title>
        <v-list>
          <v-list-item v-if="history.length === 0" title="Geçmiş kaydı yok." />
          <v-list-item v-for="(row, index) in history" :key="index" :title="String(row.timestamp || row.__lastUpdateInfo || 'Kayıt')" :subtitle="String(row.username || row.user || '')" />
        </v-list>
      </v-card>
    </template>

    <v-dialog v-model="transferOpen" max-width="640">
      <v-card>
        <v-card-title>Yeni aktarım</v-card-title>
        <v-card-text class="d-flex flex-column ga-3">
          <v-select v-model="transferDraft.yon" :items="[{ title: 'Yurt içi', value: 'yurtIci' }, { title: 'Yurt dışı', value: 'yurtDisi' }]" label="Yön" variant="outlined" density="compact" />
          <v-select v-model="transferDraft.tarafId" :items="taraflar" item-title="ad" item-value="__dataId" label="Taraf" variant="outlined" density="compact" clearable />
          <v-select v-model="transferDraft.dayanakId" :items="dayanaklar" item-title="ad" item-value="__dataId" label="Dayanak" variant="outlined" density="compact" clearable />
          <v-textarea v-model="transferDraft.aciklama" label="Açıklama" variant="outlined" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="transferOpen = false">Vazgeç</v-btn>
          <v-btn color="primary" :loading="saving" @click="addTransfer">Kaydet</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
