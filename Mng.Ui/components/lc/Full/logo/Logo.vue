<template>
  <div class="logo">
    <NuxtLink to="/" class="logo-brand">
      <span class="logo-brand__full">
        <img src="/images/logos/monitra-horizontal.png" alt="MonitraNG" />
      </span>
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
  display: inline-flex;
  align-items: center;
  height: 44px;
  padding: 0 12px;
  background: #ffffff;
  border-radius: 12px;
}

.logo-brand__full img {
  display: block;
  height: 28px;
  width: auto;
}

.logo-brand__compact {
  display: none;
  width: 40px;
  height: 40px;
}
</style>
