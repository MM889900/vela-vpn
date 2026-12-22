<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const p = usePortal(),
  route = useRoute();
const { data: c } = await useFetch<any>("/api/public", {
  default: () => ({ settings: {}, plans: [], nodes: [], channels: [] }),
});
const brand = computed(() => c.value?.settings?.brand || "帆行 Vela");
useHead({ title: brand });
</script>
<template>
  <div>
    <header>
      <nav class="wrap flex items-center justify-between gap-4">
        <NuxtLink class="brand" to="/"
          ><img
            v-if="c?.settings?.logo"
            :src="c.settings.logo"
            alt=""
            class="h-9 w-9 object-contain"
          /><svg v-else width="34" height="34" viewBox="0 0 36 36" fill="none">
            <rect width="36" height="36" rx="11" fill="#08765d" />
            <path d="M6 12L17 29 30 6 17 19Z" fill="#ceff92" />
            <path d="M6 12L17 19 24 6Z" fill="white" /></svg
          >{{ brand }}</NuxtLink
        >
        <div v-if="route.path === '/'" class="hidden md:flex gap-9 text-sm">
          <a href="#network">{{ p.t("节点网络", "Network") }}</a
          ><a href="#plans">{{ p.t("套餐价格", "Pricing") }}</a
          ><a href="#download">{{ p.t("客户端下载", "Clients") }}</a
          ><a href="#faq">{{ p.t("常见问题", "FAQ") }}</a>
        </div>
        <div class="flex items-center gap-3">
          <button
            v-if="route.path !== '/admin'"
            class="text-sm"
            @click="p.en = !p.en"
          >
            {{ p.en ? "中文" : "EN" }}
          </button>
          <NuxtLink
            v-if="route.path === '/admin' || route.path === '/'"
            class="btn dark small"
            to="/account"
            >{{ p.t("用户中心", "Account") }} ↗</NuxtLink
          >
          <NuxtLink
            v-if="p.data?.user.role === 'ADMIN' && route.path === '/account'"
            class="btn small"
            to="/admin"
            >管理后台</NuxtLink
          >
          <NuxtLink
            v-if="p.data?.user.role === 'SUPPORT' && route.path === '/account'"
            to="/support"
            class="btn small"
            >客服后台</NuxtLink
          >
          <button
            v-if="p.data && route.path !== '/'"
            class="text-sm"
            @click="p.run(p.logout)"
          >
            {{ p.t("退出", "Sign out") }}
          </button>
        </div>
      </nav>
    </header>
    <div class="toast" v-if="p.message" :class="{ bad: p.bad }" role="status">
      {{ p.message }}
    </div>
    <p v-if="c?.settings?.banner" class="banner">{{ c.settings.banner }}</p>
    <NuxtPage />
    <footer class="wrap flex flex-wrap justify-between gap-4 py-10 text-sm">
      <span>© {{ new Date().getFullYear() }} {{ brand }}</span
      ><span>{{ c?.settings?.support }}</span
      ><NuxtLink to="/status">{{ p.t("节点状态", "Status") }}</NuxtLink
      ><NuxtLink to="/ios">{{ p.t("iOS 教程", "iOS guide") }}</NuxtLink
      ><NuxtLink to="/terms">{{
        p.t("服务条款与退款", "Terms & refunds")
      }}</NuxtLink
      ><NuxtLink to="/privacy">{{
        p.t("隐私与日志说明", "Privacy & logs")
      }}</NuxtLink>
    </footer>
  </div>
</template>
