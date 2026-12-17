export default defineNuxtConfig({
  compatibilityDate: "2025-07-15",
  telemetry: false,
  devtools: { enabled: false },
  modules: ["@pinia/nuxt"],
  css: ["~/assets/main.css"],
  postcss: { plugins: { tailwindcss: {}, autoprefixer: {} } },
  typescript: { strict: true },
  app: {
    head: {
      htmlAttrs: { lang: "zh-CN" },
      title: "Vela · 帆行",
      meta: [{ name: "referrer", content: "no-referrer" }],
    },
  },
});
