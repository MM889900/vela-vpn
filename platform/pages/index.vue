<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const p = usePortal();
const download = useRuntimeConfig().public.windowsUrl;
const windows = /^(https:\/\/|\/downloads\/)/.test(download)
  ? download
  : "https://github.com/MM889900/vela-vpn/tree/main/windows-client";
const platform = ref("Windows");

const { data: c } = await useFetch<any>("/api/public", { key: "catalog" });
const faq = computed(() => [
  [
    p.t("怎样开始使用？", "How do I start?"),
    p.t(
      "注册并验证邮箱，付款后在用户中心添加设备。电脑可下载 WireGuard 配置或导入 Mihomo；iPhone/iPad 使用 Clash Mi、Karing 或 Hiddify 导入 Mihomo 订阅。",
      "Verify your email, pay, add a device, then import WireGuard/Mihomo on desktop or Mihomo in Clash Mi, Karing or Hiddify on iOS.",
    ),
  ],
  [
    p.t("流量如何计算？", "How is usage measured?"),
    p.t(
      "按上传和下载合计。季付和年付一次获得整个周期的流量。同权益续费会延长到期日，剩余流量继续可用。",
      "Upload and download both count. Each cycle is credited upfront. Renewals carry over remaining data.",
    ),
  ],
  [
    p.t("iPhone 怎么连接？", "How do I connect on iPhone?"),
    p.t(
      "OLVU 暂未上架 iOS 客户端。iPhone/iPad 推荐使用免费的 Clash Mi、Karing 或 Hiddify，在用户中心复制 Mihomo 订阅后导入。",
      "There is no OLVU iOS app yet. Use free Clash Mi, Karing or Hiddify and import the Mihomo subscription from your account.",
    ),
  ],
  [
    p.t("可以更换设备吗？", "Can I switch devices?"),
    p.t(
      "可以。先移除旧设备，再添加新设备。订阅链接泄露时，请立即重置。",
      "Remove the old device first. Reset a link if exposed.",
    ),
  ],
]);
function choose(a: any, m: number) {
  navigateTo("/auth?mode=register&plan=" + a.id + "&months=" + m);
}
</script>
<template>
  <main class="wrap">
    <section class="hero">
      <div class="relative z-10">
        <span class="tag"><i /> VELA　/　WIREGUARD VPN</span>
        <h1>
          {{ p.t("一键启程，", "Ready to go.") }}<br /><em>{{
            p.t("自在连接。", "Stay connected.")
          }}</em>
        </h1>
        <p>
          {{
            p.t(
              "从家里的电脑到旅途中的手机，一个账号管理你的加密连接。",
              "Manage encrypted connections across your devices, at home or on the road.",
            )
          }}
        </p>
        <div class="flex gap-3 items-center flex-wrap mt-8">
          <a class="btn lime" href="#download"
            >{{ p.t("下载客户端", "Get the app") }}　↓</a
          >
          <a class="outline-btn" href="#plans"
            >{{ p.t("查看套餐", "See plans") }}　↗</a
          ><NuxtLink class="text-sm" to="/auth"
            >{{ p.t("登录账号", "Sign in") }} →</NuxtLink
          >
        </div>
      </div>
      <div class="orb" aria-hidden="true">
        <svg viewBox="0 0 510 460" fill="none">
          <defs>
            <radialGradient id="sea" cx=".28" cy=".2" r=".86">
              <stop stop-color="#4fd1a9" />
              <stop offset=".58" stop-color="#097e69" />
              <stop offset="1" stop-color="#00483e" />
            </radialGradient>
            <pattern
              id="dots"
              width="8"
              height="8"
              patternUnits="userSpaceOnUse"
            >
              <circle cx="3" cy="3" r="1.6" fill="#bdffd0" opacity=".65" />
            </pattern>
            <clipPath id="clip"><circle cx="260" cy="226" r="172" /></clipPath>
          </defs>
          <circle
            cx="260"
            cy="226"
            r="203"
            stroke="#96ffce"
            stroke-opacity=".14"
            stroke-dasharray="4 8"
          />
          <circle
            cx="260"
            cy="226"
            r="172"
            fill="url(#sea)"
            stroke="#8cfcbd"
            stroke-opacity=".6"
          />
          <g clip-path="url(#clip)" transform="rotate(-18 260 226)">
            <g stroke="#adfadc" stroke-opacity=".23">
              <ellipse
                v-for="n in [45, 96, 144]"
                :key="n"
                cx="260"
                cy="226"
                :rx="n"
                ry="172"
              />
              <path
                v-for="n in [-126, -87, -43, 0, 43, 87, 126]"
                :key="n"
                :d="
                  'M60 ' +
                  (226 + n) +
                  ' Q260 ' +
                  (310 + n) +
                  ' 460 ' +
                  (226 + n)
                "
              />
            </g>
            <path
              fill="url(#dots)"
              d="M125 62L255 40 272 92 240 108 217 155 173 150 145 204 119 174 71 110ZM139 196L174 191 225 241 211 283 187 310 159 386 139 343 151 267 116 245ZM289 92L353 60 446 136 428 226 397 185 375 212 351 157 311 185 270 155ZM277 192L338 184 362 223 333 286 316 330 284 293 293 251 250 229ZM369 312L399 288 452 310 397 352 359 352Z"
            />
          </g>
          <path
            d="M98 207 Q207 1 380 173T446 269 M133 315Q216 114 307 274T397 322"
            stroke="#e2ffa6"
            stroke-dasharray="5 6"
            opacity=".85"
          />
          <path
            d="M92 195C-67 406 373 337 475 155Q509 80 403 101"
            stroke="#dbff9f"
            stroke-width="2"
          />
          <g
            v-for="(v, i) in [
              [103, 201],
              [386, 178],
              [134, 312],
              [309, 270],
              [455, 183],
            ]"
            :key="i"
          >
            <circle :cx="v[0]" :cy="v[1]" r="14" fill="#deffa0" opacity=".18" />
            <circle :cx="v[0]" :cy="v[1]" r="5" fill="#efffb8" />
          </g>
          <g transform="translate(202 150) rotate(9 60 65)">
            <path
              d="M60 0L119 22V68Q119 112 60 143Q1 112 1 68V22Z"
              fill="#e0ffad"
              stroke="#f0ffde"
              stroke-width="3"
            />
            <path
              d="M27 69L51 92 94 46"
              stroke="#075445"
              stroke-width="12"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
          </g>
        </svg>
      </div>
    </section>
    <section id="network" class="strip">
      <div>
        <b>{{ p.t("设备独立密钥", "Per-device keys") }}</b>
        <p>{{ p.t("支持随时撤销和重置", "Revoke or rotate at any time") }}</p>
      </div>
      <div>
        <b>{{ p.t("流量透明", "Clear metering") }}</b>
        <p>{{ p.t("随时查看用量与到期时间", "Track data and expiration") }}</p>
      </div>
      <div>
        <b
          >{{ p.t("在线节点", "Online nodes") }} ·
          {{ c?.nodes?.length || 0 }}</b
        >
        <p>
          {{
            c?.nodes?.map((n: any) => n.name).join(" · ") ||
            p.t("尚无在线节点", "No online nodes")
          }}
        </p>
      </div>
    </section>
    <section class="box mb-16" v-if="c?.nodes?.length">
      <div class="heading">
        <h3>{{ p.t("可用节点", "Available gateways") }}</h3>
        <small class="quiet">{{
          p.t("最近 90 秒内同步", "Synced in the last 90 seconds")
        }}</small>
      </div>
      <div class="grid sm:grid-cols-3 gap-3 mt-5">
        <div class="gateway-tag" v-for="n in c.nodes" :key="n.id">
          <i />{{ n.name }} <small>L{{ n.tier }}</small>
        </div>
      </div>
    </section>
    <Plans :plans="c?.plans || []" @choose="choose" />
    <section class="duo my-20">
      <div id="download" class="box">
        <p class="kicker">DOWNLOADS</p>
        <h2>{{ p.t("选择你的设备", "Choose your device") }}</h2>
        <div class="actions">
          <button
            v-for="v in ['Windows', 'macOS', 'Android', 'iOS']"
            :key="v"
            class="btn small"
            :class="{ subtle: v !== platform }"
            @click="platform = v"
          >
            {{ v }}
          </button>
        </div>
        <div class="my-5 space-y-4" v-if="platform === 'Windows'">
          <h3>Vela Desktop · Windows x64</h3>
          <p class="quiet">
            {{
              p.t(
                "安装 WireGuard 后启动 Vela，填写本站 HTTPS 地址并登录，选择设备和节点后点击连接。",
                "Install WireGuard. Open Vela, enter the HTTPS site address, sign in and select a device and gateway.",
              )
            }}
          </p>
          <a class="btn" :href="windows" rel="noopener" target="_blank"
            >{{
              windows === download
                ? p.t("下载 Windows 版", "Download for Windows")
                : p.t("获取源码与构建说明", "Source and build guide")
            }}
            ↗</a
          >
        </div>
        <div class="my-5 space-y-4" v-else-if="platform === 'iOS'">
          <h3>iPhone / iPad · Clash Mi / Karing / Hiddify</h3>
          <p class="quiet">
            {{
              p.t(
                "OLVU 暂未上架 iOS 客户端。推荐免费的 Clash Mi、Karing 或 Hiddify，在用户中心添加设备并复制 Mihomo 订阅导入。",
                "No OLVU iOS app yet. Use free Clash Mi, Karing or Hiddify and import the Mihomo subscription from your account.",
              )
            }}
          </p>
          <NuxtLink class="btn" to="/ios">{{
            p.t("查看 iOS 教程", "Read the iOS guide")
          }}</NuxtLink>
        </div>
        <p class="quiet my-5" v-else>
          {{
            p.t(
              "在用户中心添加设备并下载配置，然后在 WireGuard 中导入文件并开启连接。",
              "Add a device in your account, download its configuration and import it into WireGuard.",
            )
          }}
        </p>
        <a
          v-if="platform !== 'iOS'"
          href="https://www.wireguard.com/install/"
          target="_blank"
          rel="noopener"
          class="text-emerald-800 font-bold"
          >{{ platform }} · WireGuard ↗</a
        >
      </div>
      <div id="faq">
        <p class="kicker">FAQ</p>
        <h2>{{ p.t("常见问题", "Common questions") }}</h2>
        <details v-for="f in faq" :key="f[0]">
          <summary>{{ f[0] }}</summary>
          <p>{{ f[1] }}</p>
        </details>
      </div>
    </section>
  </main>
</template>
