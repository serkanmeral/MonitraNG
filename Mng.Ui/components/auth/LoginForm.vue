<script setup lang="ts">
import { ref, onMounted } from "vue";
import { Form } from "vee-validate";
import { useAuthStore } from "@/stores/auth";
import { takePassageReturn } from "@/utils/pdksReturn";

const props = defineProps<{
  /** Set when the host is a tenant login address, e.g. abt.localhost. */
  lockedDomain?: string | null;
}>();

const router = useRouter();
const route = useRoute();
const authStore = useAuthStore();
const config = useRuntimeConfig();

const password = ref("");
const username = ref("");
const domain = ref("");
const errorMessage = ref("");
const isLoading = ref(false);

// Note: Validation rules will use $t() in template, but we need to access i18n in script
// Since vue-i18n is in legacy mode, we'll use hardcoded fallback messages
// The actual translations will be shown via $t() in the template
const passwordRules = ref([
  (v: string) => !!v || "Şifre gereklidir", // Fallback - will be overridden by $t() in template
  (v: string) => (v && v.length >= 3) || "Şifre en az 3 karakter olmalıdır", // Fallback
]);

const usernameRules = ref([
  (v: string) => !!v || "Kullanıcı adı gereklidir", // Fallback
]);

// Local npm run dev: fill the form from .env. Production and Docker UI stay empty.
onMounted(() => {
  if (!import.meta.dev) return;
  const user = String(config.public.devLoginUsername || "").trim();
  const pass = String(config.public.devLoginPassword || "");
  const domainName = String(config.public.devLoginDomain || "abt").trim();
  if (!user || !pass) return;
  const bareUser = user.includes("@") ? (user.split("@").pop() || user) : user;
  username.value = props.lockedDomain ? bareUser : `${domainName}@${bareUser}`;
  password.value = pass;
});


async function validate() {
  errorMessage.value = "";
  isLoading.value = true;

    try {
    // Host tenant wins. domain@username still supplies the username, not another domain.
    let selectedDomain: string | undefined = props.lockedDomain || undefined;
    let selectedUsername = username.value.trim();

    if (selectedUsername.includes("@")) {
      const parts = selectedUsername.split("@");
      if (parts.length === 2 && parts[1]) {
        if (!selectedDomain) selectedDomain = parts[0];
        selectedUsername = parts[1];
      }
    }

    await authStore.login(selectedUsername, password.value, selectedDomain);

    const passageReturn = takePassageReturn(route.query.return);
    if (passageReturn) {
      await router.push(passageReturn);
      return;
    }
    router.push({ path: "/" });
  } catch (error) {
    if (error instanceof Error) {
      errorMessage.value = error.message;
    } else {
      // Note: This will be shown in template, but we can't use $t() here in script setup
      // The template will handle the translation
      errorMessage.value = "Giriş başarısız. Lütfen tekrar deneyin."; // Fallback
    }
  } finally {
    isLoading.value = false;
  }
}

</script>

<template>
  <Form @submit="validate" v-slot="{ errors, isSubmitting }" class="mt-5">
    <!-- Username Field -->
    <v-label class="text-subtitle-1 font-weight-medium pb-2 text-lightText"
      >{{ $t('login.form.username') }}</v-label
    >
    <VTextField
      v-model="username"
      :rules="[
        (v: string) => !!v || $t('login.validation.usernameRequired'),
      ]"
      class="mb-4"
      required
      hide-details="auto"
      :placeholder="props.lockedDomain
        ? String($t('login.form.usernameOnlyPlaceholder'))
        : String($t('login.form.usernamePlaceholder')).replace(/\{'@'\}/g, '@')"
      variant="outlined"
      density="comfortable"
    ></VTextField>

    <!-- Password Field -->
    <v-label class="text-subtitle-1 font-weight-medium pb-2 text-lightText"
      >{{ $t('login.form.password') }}</v-label
    >
    <VTextField
      v-model="password"
      :rules="[
        (v: string) => !!v || $t('login.validation.passwordRequired'),
        (v: string) => (v && v.length >= 3) || $t('login.validation.passwordMinLength'),
      ]"
      required
      hide-details="auto"
      type="password"
      variant="outlined"
      density="comfortable"
      :placeholder="$t('login.form.passwordPlaceholder')"
    ></VTextField>

    <!-- Error Message -->
    <div v-if="errorMessage" class="mt-4">
      <v-alert type="error" variant="tonal" density="compact">
        {{ errorMessage || $t('login.form.error') }}
      </v-alert>
    </div>

    <!-- Submit Button -->
    <v-btn
      size="large"
      :loading="isLoading || isSubmitting"
      color="primary"
      :disabled="!username || !password"
      block
      type="submit"
      class="mt-6"
      flat
    >
      {{ $t('login.form.submit') }}
    </v-btn>
  </Form>
</template>
