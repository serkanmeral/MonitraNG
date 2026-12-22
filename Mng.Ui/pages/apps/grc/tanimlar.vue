<script setup lang="ts">
import { computed, provide, ref, watch } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import GrcHelpButton from '@/components/apps/grc/GrcHelpButton.vue';
import AutomatedFormView from '@/pages/apps/automated-forms/view/[formCode].vue';
import { grcTanimChrome } from '@/composables/useAfEmbeddedChrome';
import { useAuthStore } from '@/stores/auth';

definePageMeta({ layout: 'default' });

type DefTab = {
  key: string;
  title: string;
  icon: string;
  formCode: string;
  groups: string[];
};

type DefGroup = {
  key: string;
  title: string;
  tabs: DefTab[];
};

const route = useRoute();
const router = useRouter();
const auth = useAuthStore();

const catalog: DefGroup[] = [
  {
    key: 'cekirdek',
    title: 'Çekirdek',
    tabs: [
      { key: 'cekirdek-tur', title: 'Kontrol türleri', icon: 'mdi-shield-outline', formCode: 'grc-kontrol-turleri-form', groups: ['GRC İç Kontrol', 'GRC İç Denetim', 'GRC Risk', 'GRC KVKK', 'GRC Uyum'] },
      { key: 'cekirdek-siklik', title: 'Kontrol sıklıkları', icon: 'mdi-timer-outline', formCode: 'grc-kontrol-sikliklari-form', groups: ['GRC İç Kontrol', 'GRC İç Denetim', 'GRC Risk', 'GRC KVKK', 'GRC Uyum'] },
    ],
  },
  {
    key: 'ic',
    title: 'İç kontrol',
    tabs: [
      { key: 'ic-risk', title: 'Risk seviyeleri', icon: 'mdi-chart-bar', formCode: 'grc-ic-risk-seviyeleri-form', groups: ['GRC İç Kontrol'] },
      { key: 'ic-konu', title: 'Konular', icon: 'mdi-format-list-bulleted', formCode: 'grc-ic-konular-form', groups: ['GRC İç Kontrol'] },
      { key: 'ic-bulgu', title: 'Bulgu durumları', icon: 'mdi-flag-outline', formCode: 'grc-ic-bulgu-durumlari-form', groups: ['GRC İç Kontrol'] },
      { key: 'ic-aksiyon', title: 'Aksiyon durumları', icon: 'mdi-checkbox-marked-outline', formCode: 'grc-ic-aksiyon-durumlari-form', groups: ['GRC İç Kontrol'] },
      { key: 'ic-bildirim', title: 'Bildirim ayarları', icon: 'mdi-bell-outline', formCode: 'grc-ic-bildirim-ayarlari-form', groups: ['GRC İç Kontrol'] },
    ],
  },
  {
    key: 'id',
    title: 'İç denetim',
    tabs: [
      { key: 'id-denetim', title: 'Denetimler', icon: 'mdi-clipboard-text-outline', formCode: 'grc-id-denetimler-form', groups: ['GRC İç Denetim'] },
      { key: 'id-risk', title: 'Risk seviyeleri', icon: 'mdi-chart-bar', formCode: 'grc-id-risk-seviyeleri-form', groups: ['GRC İç Denetim'] },
      { key: 'id-aciklama', title: 'Risk açıklamaları', icon: 'mdi-text', formCode: 'grc-id-risk-aciklamalari-form', groups: ['GRC İç Denetim'] },
      { key: 'id-oneri', title: 'Öneriler', icon: 'mdi-lightbulb-outline', formCode: 'grc-id-oneriler-form', groups: ['GRC İç Denetim'] },
      { key: 'id-grup', title: 'Bulgu grupları', icon: 'mdi-folder-outline', formCode: 'grc-id-bulgu-gruplari-form', groups: ['GRC İç Denetim'] },
      { key: 'id-bulgu', title: 'Bulgu durumları', icon: 'mdi-flag-outline', formCode: 'grc-id-bulgu-durumlari-form', groups: ['GRC İç Denetim'] },
      { key: 'id-aksiyon', title: 'Aksiyon durumları', icon: 'mdi-checkbox-marked-outline', formCode: 'grc-id-aksiyon-durumlari-form', groups: ['GRC İç Denetim'] },
      { key: 'id-bildirim', title: 'Bildirim ayarları', icon: 'mdi-bell-outline', formCode: 'grc-id-bildirim-ayarlari-form', groups: ['GRC İç Denetim'] },
    ],
  },
  {
    key: 'risk',
    title: 'Risk',
    tabs: [
      { key: 'risk-tip', title: 'Tipler', icon: 'mdi-shape-outline', formCode: 'grc-risk-tipleri-form', groups: ['GRC Risk'] },
      { key: 'risk-faaliyet', title: 'Faaliyetler', icon: 'mdi-briefcase-outline', formCode: 'grc-risk-faaliyetleri-form', groups: ['GRC Risk'] },
      { key: 'risk-sinif', title: 'Etki sınıfları', icon: 'mdi-chart-box-outline', formCode: 'grc-risk-etki-siniflari-form', groups: ['GRC Risk'] },
      { key: 'risk-olasilik', title: 'Olasılıklar', icon: 'mdi-percent-outline', formCode: 'grc-risk-olasiliklar-form', groups: ['GRC Risk'] },
      { key: 'risk-cevap', title: 'Cevaplar', icon: 'mdi-reply-outline', formCode: 'grc-risk-cevaplar-form', groups: ['GRC Risk'] },
      { key: 'risk-kabul', title: 'Kabul seviyeleri', icon: 'mdi-check-decagram-outline', formCode: 'grc-risk-kabul-seviyeleri-form', groups: ['GRC Risk'] },
      { key: 'risk-matris', title: 'Matris', icon: 'mdi-grid', formCode: 'grc-risk-matris-form', groups: ['GRC Risk'] },
      { key: 'risk-aksiyon', title: 'Aksiyon durumları', icon: 'mdi-checkbox-marked-outline', formCode: 'grc-risk-aksiyon-durumlari-form', groups: ['GRC Risk'] },
      { key: 'risk-bildirim', title: 'Bildirim ayarları', icon: 'mdi-bell-outline', formCode: 'grc-risk-bildirim-ayarlari-form', groups: ['GRC Risk'] },
    ],
  },
  {
    key: 'kvkk',
    title: 'KVKK',
    tabs: [
      { key: 'kvkk-kisi', title: 'Kişi grupları', icon: 'mdi-account-group-outline', formCode: 'grc-kvkk-kisi-gruplari-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-kategori', title: 'Veri kategorileri', icon: 'mdi-database-outline', formCode: 'grc-kvkk-veri-kategorileri-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-amac', title: 'Amaçlar', icon: 'mdi-flag-outline', formCode: 'grc-kvkk-isleme-amaclari-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-sebep', title: 'Hukuki sebepler', icon: 'mdi-scale-balance', formCode: 'grc-kvkk-hukuki-sebepler-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-alici', title: 'Alıcı grupları', icon: 'mdi-share-variant-outline', formCode: 'grc-kvkk-alici-gruplari-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-tedbir', title: 'Tedbirler', icon: 'mdi-shield-check-outline', formCode: 'grc-kvkk-tedbirler-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-dayanak', title: 'Aktarım dayanakları', icon: 'mdi-file-document-outline', formCode: 'grc-kvkk-aktarim-dayanaklari-form', groups: ['GRC KVKK', 'GRC Uyum'] },
      { key: 'kvkk-taraf', title: 'Taraflar', icon: 'mdi-domain', formCode: 'grc-kvkk-taraflar-form', groups: ['GRC KVKK', 'GRC Uyum'] },
    ],
  },
];

function canSee(groups: string[]): boolean {
  if (auth.isAdmin) return true;
  return auth.userGroups.some((group) => group === 'Yonetim' || group === 'admins' || groups.includes(group));
}

const visibleGroups = computed(() =>
  catalog
    .map((group) => ({ ...group, tabs: group.tabs.filter((tab) => canSee(tab.groups)) }))
    .filter((group) => group.tabs.length > 0),
);

const visibleTabs = computed(() => visibleGroups.value.flatMap((group) => group.tabs));
const keys = computed(() => new Set(visibleTabs.value.map((tab) => tab.key)));
const fallback = computed(() => visibleTabs.value[0]?.key || '');
const initial = String(route.query.sekme || '');
const tab = ref(initial);

watch(
  [visibleTabs, () => route.query.sekme],
  () => {
    const requested = String(route.query.sekme || tab.value || '');
    tab.value = keys.value.has(requested) ? requested : fallback.value;
  },
  { immediate: true },
);

const active = computed(() => visibleTabs.value.find((item) => item.key === tab.value) ?? visibleTabs.value[0]);
const embeddedFormCode = computed(() => active.value?.formCode || '');
const embeddedChrome = computed(() => grcTanimChrome(embeddedFormCode.value));
provide('afEmbeddedFormCode', embeddedFormCode);
provide('afEmbeddedChrome', embeddedChrome);

watch(tab, (value) => {
  if (!value || route.query.sekme === value) return;
  void router.replace({ query: { ...route.query, sekme: value } });
});

const breadcrumbs = [
  { text: 'GRC', disabled: false, href: '/apps/grc/tanimlar' },
  { text: 'Tanımlamalar', disabled: true, href: '#' },
];
</script>

<template>
  <div class="grc-defs">
    <BaseBreadcrumb title="Tanımlamalar" :breadcrumbs="breadcrumbs" />
    <div class="d-flex align-start justify-space-between ga-3 mb-4 flex-wrap">
      <v-alert type="info" variant="tonal" class="flex-grow-1 mb-0">
        GRC sözlükleri bu sayfada durur. Durum kodları sistem tarafından okunur; ad düzeltilebilir, kod değişmez.
      </v-alert>
      <GrcHelpButton tab-key="intro" label="Sayfa yardımı" />
    </div>
    <v-alert v-if="visibleTabs.length === 0" type="warning" variant="tonal">
      Bu kullanıcı için görüntülenecek tanımlama yok.
    </v-alert>
    <v-card v-else variant="outlined" class="rounded-lg">
      <div class="d-flex">
        <div class="grc-def-side flex-shrink-0 py-2">
          <div v-for="group in visibleGroups" :key="group.key" class="mb-2">
            <div class="text-caption text-medium-emphasis px-4 py-1">{{ group.title }}</div>
            <button
              v-for="item in group.tabs"
              :key="item.key"
              type="button"
              class="grc-def-tab"
              :class="{ 'grc-def-tab-active': tab === item.key }"
              @click="tab = item.key"
            >
              <v-icon :icon="item.icon" start size="20" />
              {{ item.title }}
            </button>
          </div>
        </div>
        <v-divider vertical />
        <div class="flex-grow-1" style="min-width: 0">
          <div v-if="active" class="d-flex align-center justify-space-between ga-3 px-4 pt-3">
            <div class="text-subtitle-1 font-weight-medium">{{ active.title }}</div>
            <GrcHelpButton :tab-key="active.key" />
          </div>
          <v-locale-provider locale="tr">
            <AutomatedFormView v-if="active" :key="active.formCode" />
          </v-locale-provider>
        </div>
      </div>
    </v-card>
  </div>
</template>

<style scoped>
.grc-def-side {
  min-width: 248px;
  max-width: 280px;
  max-height: calc(100vh - 220px);
  overflow-y: auto;
}

.grc-def-tab {
  display: flex;
  align-items: center;
  width: 100%;
  min-height: 42px;
  padding: 0 16px;
  border: 0;
  background: transparent;
  color: inherit;
  text-align: left;
  cursor: pointer;
}

.grc-def-tab-active {
  color: rgb(var(--v-theme-primary));
  background: rgba(var(--v-theme-primary), 0.08);
  font-weight: 600;
  box-shadow: inset 3px 0 0 rgb(var(--v-theme-primary));
}
</style>
