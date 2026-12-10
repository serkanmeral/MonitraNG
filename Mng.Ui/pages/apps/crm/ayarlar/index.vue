<script setup lang="ts">
import { computed, provide, ref, watch } from 'vue';
import BaseBreadcrumb from '@/components/shared/BaseBreadcrumb.vue';
import AutomatedFormView from '@/pages/apps/automated-forms/view/[formCode].vue';

definePageMeta({ layout: 'default' });

const route = useRoute();
const router = useRouter();

const tabs = [
  { key: 'sektor', title: 'Sektörler', icon: 'mdi-domain', formCode: 'crm-sectors-form' },
  { key: 'kaynak', title: 'Kaynaklar', icon: 'mdi-source-branch', formCode: 'crm-sources-form' },
  { key: 'program', title: 'Programlar', icon: 'mdi-flag-outline', formCode: 'crm-programs-form' },
  { key: 'etiket', title: 'Etiketler', icon: 'mdi-tag-outline', formCode: 'crm-tags-form' },
  { key: 'asama', title: 'Aşamalar', icon: 'mdi-view-column-outline', formCode: 'crm-stages-form' },
  { key: 'musteri-klasor', title: 'Müşteri klasörleri', icon: 'mdi-folder-account-outline', formCode: 'crm-account-folders-form' },
  { key: 'klasor', title: 'Fırsat klasörleri', icon: 'mdi-folder-outline', formCode: 'crm-folders-form' },
];

const keys = new Set(tabs.map((tab) => tab.key));
const initial = String(route.query.sekme || 'etiket');
const tab = ref(keys.has(initial) ? initial : 'etiket');

const active = computed(() => tabs.find((item) => item.key === tab.value) ?? tabs[0]);
const embeddedFormCode = computed(() => active.value.formCode);
provide('afEmbeddedFormCode', embeddedFormCode);

watch(tab, (value) => {
  if (route.query.sekme === value) return;
  void router.replace({ query: { ...route.query, sekme: value } });
});

const breadcrumbs = [
  { text: 'AnkaraBT-CRM', disabled: false, href: '/apps/automated-forms/view/crm-accounts-form' },
  { text: 'Ayarlar', disabled: true, href: '#' },
];
</script>

<template>
  <div>
    <BaseBreadcrumb title="Ayarlar" :breadcrumbs="breadcrumbs" />

    <v-card variant="outlined" class="rounded-lg">
      <v-tabs v-model="tab" color="primary" class="px-2">
        <v-tab
          v-for="item in tabs"
          :key="item.key"
          :value="item.key"
          class="text-none"
        >
          <v-icon :icon="item.icon" start size="20" />
          {{ item.title }}
        </v-tab>
      </v-tabs>
      <v-divider />
      <v-tabs-window v-model="tab">
        <v-tabs-window-item
          v-for="item in tabs"
          :key="item.key"
          :value="item.key"
        >
          <AutomatedFormView v-if="tab === item.key" />
        </v-tabs-window-item>
      </v-tabs-window>
    </v-card>
  </div>
</template>
