<template>
  <div class="logo">
    <NuxtLink to="/" class="logo-brand">
      <img
        src="/images/logos/monitra-horizontal-on-dark.png"
        alt="MonitraNG"
        class="logo-brand__full"
      />
      <img
        src="/images/logos/monitra-app-icon.png"
        alt=""
        class="logo-brand__compact"
        width="40"
        height="40"
      />
    </NuxtLink>
  </div>
</template>

<style scoped>
.logo-brand {
  display: inline-flex;
  align-items: center;
  text-decoration: none;
  line-height: 1;
}

.logo-brand__full {
  display: block;
  height: 40px;
  width: auto;
  max-width: 100%;
}

.logo-brand__compact {
  display: none;
  width: 40px;
  height: 40px;
}
</style>
