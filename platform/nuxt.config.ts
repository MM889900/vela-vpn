import { fileURLToPath } from "node:url";
export default defineNuxtConfig({
  compatibilityDate: "2025-07-15",
  telemetry: false,
  runtimeConfig: { public: { windowsUrl: "" } },
  nitro: {
    serverAssets: [
      {
        baseName: "gateway",
        dir: fileURLToPath(new URL("./node", import.meta.url)),
        pattern: "{agent.py,enroll.py,setup.sh,multiprotocol.py,enable-proxy.sh,managed.sh}",
      },
    ],
  },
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
