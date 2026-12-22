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
        pattern: "{agent.py,enroll.py,setup.sh}",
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
      meta: [
        { name: "referrer", content: "no-referrer" },
        {
          name: "description",
          content:
            "Vela 提供多设备加密连接、设备独立密钥、流量透明与实时节点状态，支持 Windows、Android、Mihomo 与 iOS Shadowrocket 订阅。",
        },
        { property: "og:type", content: "website" },
        { property: "og:title", content: "Vela · 帆行" },
        {
          property: "og:description",
          content: "一键启程，自在连接。设备独立密钥、流量透明、节点状态公开。",
        },
        { name: "twitter:card", content: "summary" },
      ],
    },
  },
});
