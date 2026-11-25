<script setup lang="ts">
import { computed } from "vue";
import { useCustomizerStore } from "@/stores/customizer";

withDefaults(defineProps<{ variant?: "stacked" | "horizontal" }>(), {
  variant: "stacked",
});

const customizer = useCustomizerStore();
const dark = computed(() => {
  return (
    customizer.actTheme === "DARK_BLUE_THEME" ||
    customizer.actTheme === "DARK_AQUA_THEME" ||
    customizer.actTheme === "DARK_ORANGE_THEME" ||
    customizer.actTheme === "DARK_PURPLE_THEME" ||
    customizer.actTheme === "DARK_GREEN_THEME" ||
    customizer.actTheme === "DARK_CYAN_THEME"
  );
});
</script>
<template>
  <LcFullLogoLight v-if="dark && variant === 'horizontal'" />
  <LcFullLogoDark v-else-if="variant === 'horizontal'" />
  <div v-else class="auth-logo">
    <NuxtLink to="/">
      <img
        :src="dark ? '/images/logos/monitra-stacked-on-dark.png' : '/images/logos/monitra-stacked.png'"
        alt="MonitraNG"
      />
    </NuxtLink>
  </div>
</template>

<style scoped>
.auth-logo a {
  display: inline-flex;
  text-decoration: none;
}

.auth-logo img {
  display: block;
  height: 88px;
  width: auto;
}
</style>
