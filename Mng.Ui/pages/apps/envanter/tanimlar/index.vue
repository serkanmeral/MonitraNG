<script setup lang="ts">
import { computed, provide, ref, watch } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import AutomatedFormView from '@/pages/apps/automated-forms/view/[formCode].vue';
import EnvanterAyarlarPanel from '@/components/apps/envanter/EnvanterAyarlarPanel.vue';

definePageMeta({ layout: 'default' });

const route = useRoute();
const router = useRouter();

const tabs = [
  { key: 'ayarlar', title: 'Ayarlar', icon: 'mdi-cog-outline', formCode: '' },
  { key: 'depolar', title: 'Depolar', icon: 'mdi-warehouse', formCode: 'zimmet-depolar-form' },
  { key: 'raflar', title: 'Raflar', icon: 'mdi-bookshelf', formCode: 'zimmet-depo-lokasyonlari-form' },
  { key: 'turler', title: 'Ürün türleri', icon: 'mdi-shape-outline', formCode: 'zimmet-urun-gruplari-form' },
  { key: 'markalar', title: 'Markalar', icon: 'mdi-tag-outline', formCode: 'zimmet-markalar-form' },
  { key: 'katalog', title: 'Katalog', icon: 'mdi-book-open-variant', formCode: 'zimmet-urunler-form' },
  { key: 'tedarikciler', title: 'Tedarikçiler', icon: 'mdi-truck-delivery-outline', formCode: 'tedarikciler-form' },
];

const keys = new Set(tabs.map((item) => item.key));
const initial = String(route.query.sekme || 'depolar');
const tab = ref(keys.has(initial) ? initial : 'depolar');

const active = computed(() => tabs.find((item) => item.key === tab.value) ?? tabs[0]);
const embeddedFormCode = computed(() => active.value.formCode);
provide('afEmbeddedFormCode', embeddedFormCode);

watch(tab, (value) => {
  if (route.query.sekme === value) return;
  void router.replace({ query: { ...route.query, sekme: value } });
});

const breadcrumbs = [
  { text: 'AnkaraBT-Envanter', disabled: false, href: '/apps/envanter/tanimlar' },
  { text: 'Tanımlamalar', disabled: true, href: '#' },
];
</script>

<template>
  <div>
    <BaseBreadcrumb title="Tanımlamalar" :breadcrumbs="breadcrumbs" />

    <v-card variant="outlined" class="rounded-lg">
      <div class="d-flex">
        <v-tabs
          v-model="tab"
          direction="vertical"
          color="primary"
          class="envanter-def-side-tabs flex-shrink-0 py-2"
        >
          <v-tab
            v-for="item in tabs"
            :key="item.key"
            :value="item.key"
            class="text-none justify-start"
          >
            <v-icon :icon="item.icon" start size="20" />
            {{ item.title }}
          </v-tab>
        </v-tabs>
        <v-divider vertical />
        <v-tabs-window v-model="tab" class="flex-grow-1" style="min-width: 0">
          <v-tabs-window-item
            v-for="item in tabs"
            :key="item.key"
            :value="item.key"
          >
            <EnvanterAyarlarPanel v-if="tab === item.key && item.key === 'ayarlar'" />
            <AutomatedFormView v-else-if="tab === item.key" />
          </v-tabs-window-item>
        </v-tabs-window>
      </div>
    </v-card>
  </div>
</template>

<style scoped>
.envanter-def-side-tabs {
  min-width: 220px;
  max-width: 248px;
}

.envanter-def-side-tabs :deep(.v-tab) {
  justify-content: flex-start;
  text-align: left;
  min-height: 44px;
}
</style>
