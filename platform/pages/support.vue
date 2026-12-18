<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const p = usePortal(),
  ready = ref(false);
onMounted(() =>
  p.init(async () => {
    p.data = await p.api("user");
    if (!["SUPPORT", "ADMIN"].includes(p.data.user.role))
      return navigateTo("/account");
    ready.value = true;
  }),
);
</script>
<template>
  <main class="wrap max-w-3xl py-10">
    <div class="heading mb-6">
      <h2>客服工作台</h2>
      <NuxtLink to="/account">用户中心 ↗</NuxtLink>
    </div>
    <Tickets v-if="ready" staff />
  </main>
</template>
