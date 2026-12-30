<script setup lang="ts">
import QRCode from "qrcode";
import { clashImportLink, clashSubscription, shadowrocketImportLink, shadowrocketSubscription } from "~/utils/ios-import";
import { usePortal, date, gb, money, status } from "~/stores/portal";
const p = usePortal(),
  route = useRoute();
const tabs = [
  ["概览", "Overview"],
  ["购买套餐", "Plans"],
  ["设备管理", "Devices"],
  ["订单记录", "Orders"],
  ["邀请返佣", "Referrals"],
  ["客服工单", "Support"],
];
const tab = ref(route.query.tab === "orders" ? 3 : 0),
  page = ref(1);
const d = computed(() => p.data),
  a = computed(() => d.value?.access);
const subQr = ref<Record<number, string>>({});
const name = ref(""),
  plan = ref<any>(),
  months = ref(1),
  channel = ref(""),
  order = ref<any>(),
  qr = ref(""),
  checkoutOpen = ref(false),
  checkoutRefreshing = ref(false),
  amount = ref(""),
  dest = ref("");
const onlineCount = computed(
  () =>
    a.value?.devices?.filter(
      (x: any) => x.seen && Date.now() - +new Date(x.seen) < 180000,
    ).length || 0,
);
const active = computed(
  () =>
    a.value &&
    !a.value.suspended &&
    new Date(a.value.until).getTime() > Date.now() &&
    BigInt(a.value.used) < BigInt(a.value.quota),
);
const pct = computed(() =>
  a.value
    ? Math.min(100, (Number(a.value.used) / Number(a.value.quota)) * 100)
    : 0,
);
let polling: ReturnType<typeof setInterval> | undefined;
onUnmounted(() => clearInterval(polling));
function pollReturn() {
  let attempts = 0,
    working = false;
  polling = setInterval(async () => {
    if (
      tab.value !== 3 ||
      page.value !== 1 ||
      ++attempts > 18 ||
      !d.value?.sales?.some((o: any) => o.state === "PENDING")
    ) {
      clearInterval(polling);
      return;
    }
    if (working || p.busy || document.hidden) return;
    working = true;
    try {
      const result = await p.api("user?page=1");
      if (tab.value === 3 && page.value === 1) {
        p.data = result;
        if (order.value)
          order.value = result.sales.find((o: any) => o.id === order.value.id);
      }
    } catch {
      clearInterval(polling);
    } finally {
      working = false;
    }
  }, 5000);
}
async function load() {
  p.data = await p.api("user?page=" + page.value);
}
function go(i: number, n = 1) {
  tab.value = i;
  page.value = n;
  checkoutOpen.value = false;
  order.value = null;
  plan.value = null;
  p.run(load);
}
onMounted(() =>
  p.init(async () => {
    await load();
    if (route.query.tab === "orders") pollReturn();
    const item = d.value.plans.find((x: any) => x.id === route.query.plan);
    if (item)
      choose(
        item,
        [1, 3, 12].includes(Number(route.query.months))
          ? Number(route.query.months)
          : 1,
      );
  }),
);
function choose(item: any, m: number) {
  tab.value = 1;
  plan.value = item;
  months.value = m;
  channel.value = d.value.methods[0]?.id || d.value.channels[0] || "";
  nextTick(() =>
    document
      .getElementById("checkout")
      ?.scrollIntoView({ behavior: "smooth", block: "center" }),
  );
}
async function show(o: any) {
  tab.value = 3;
  order.value = o;
  qr.value = "";
  if (o.channel === "USDT" && o.payUrl && o.state === "PENDING") {
    checkoutOpen.value = true;
    clearInterval(polling);
    const image = await QRCode.toDataURL(o.payUrl, { width: 208, margin: 2 });
    if (order.value?.id === o.id) qr.value = image;
  }
}
async function refreshCheckout(silent = false) {
  if (checkoutRefreshing.value || !order.value || p.busy) return;
  const id = order.value.id;
  checkoutRefreshing.value = true;
  try {
    const result = await p.api("user?page=" + page.value);
    if (tab.value === 3 && order.value?.id === id) {
      p.data = result;
      const fresh = result.sales.find((o: any) => o.id === id);
      if (fresh) order.value = fresh;
    }
  } catch {
    if (!silent) p.tell(p.t("暂时无法刷新，请稍后重试", "Could not refresh. Try again."));
  } finally { checkoutRefreshing.value = false; }
}
const method = computed(() =>
  d.value?.methods?.find((m: any) => m.id === channel.value),
);
const basePrice = computed(() =>
  months.value === 1
    ? plan.value?.monthly
    : months.value === 3
      ? plan.value?.quarterly
      : plan.value?.yearly,
);
const fee = computed(() =>
  method.value
    ? Math.round((basePrice.value * method.value.bps) / 10000) +
      method.value.fixedFen
    : 0,
);
function buy() {
  p.run(async () => {
    const item = await p.api("order", {
      requestId: crypto.randomUUID(),
      planId: plan.value.id,
      months: months.value,
      channel: method.value
        ? method.value.kind.startsWith("usdt.") ? "USDT" : method.value.kind === "alipay"
          ? "ALIPAY"
          : "WECHAT"
        : channel.value,
      epayId: method.value?.id,
    });
    page.value = 1;
    await load();
    await show(item);
    if (item.channel !== "USDT" && item.epayId && item.payUrl && item.state === "PENDING")
      window.location.assign(item.payUrl);
  });
}
async function toggleQr(item: any) {
  if (subQr.value[item.id]) {
    delete subQr.value[item.id];
    return;
  }
  subQr.value[item.id] = await QRCode.toDataURL(item.url, {
    width: 220,
    margin: 2,
  });
}
function importLink(app: string, url: string) {
  const u = encodeURIComponent(url);
  if (app === "clashmi") return clashImportLink(url);
  if (app === "karing")
    return `karing://install-config?url=${u}&name=OLVU&isp-name=OLVU&isp-url=${encodeURIComponent("https://ios3.cn/account")}&isp-faq=${encodeURIComponent("https://ios3.cn/ios")}`;
  return `hiddify://import/${url}#OLVU`;
}
function pauseDevice(item: any) {
  if (
    !item.paused &&
    !confirm(
      p.t(
        "下一次节点同步时撤销这台设备的授权，继续？",
        "Revoke access at the next gateway sync?",
      ),
    )
  )
    return;
  p.run(async () => {
    await p.api("device/pause", { deviceId: item.id, paused: !item.paused });
    await load();
    p.tell(
      p.t("授权已更新，等待节点同步", "Updated. Waiting for gateway sync."),
    );
  });
}
function device(op: string, deviceId?: number) {
  if (op !== "add" && !confirm("旧密钥与链接将失效，是否继续？")) return;
  p.run(async () => {
    await p.api("device/" + op, { name: name.value, deviceId });
    name.value = "";
    await load();
    p.tell("设备已更新");
  });
}
function submit() {
  p.run(async () => {
    await p.api("invite/withdraw", {
      fen: Math.round(Number(amount.value) * 100),
      account: dest.value,
      requestId: crypto.randomUUID(),
    });
    dest.value = "";
    amount.value = "";
    await load();
    p.tell("已提交提现申请");
  });
}
</script>
<template>
  <main class="wrap dashboard" v-if="d">
    <aside>
      <p class="kicker">MY OLVU</p>
      <button
        v-for="(v, i) in tabs"
        :key="i"
        :class="{ selected: i === tab }"
        @click="go(i)"
      >
        {{ v[p.en ? 1 : 0] }}
      </button>
    </aside>
    <section class="min-w-0 space-y-5">
      <div class="heading">
        <h2>{{ tabs[tab][p.en ? 1 : 0] }}</h2>
        <span class="quiet">{{ d.user.email }}</span>
      </div>
      <Tickets v-if="tab === 5" />
      <template v-if="tab === 0">
        <div class="connect-panel">
          <div class="power-mark" aria-hidden="true">⏻</div>
          <div class="flex-1">
            <p class="kicker">OLVU　/　WINDOWS</p>
            <h3>{{ p.t("在电脑上连接", "Connect on Windows") }}</h3>
            <p class="quiet">
              {{
                p.t(
                  "在客户端登录后点击连接。网页可暂停设备授权。",
                  "Use the desktop app to connect. Pause device access on the web.",
                )
              }}
            </p>
          </div>
          <NuxtLink class="btn" to="/#download"
            >{{ p.t("获取客户端", "Get the app") }} ↗</NuxtLink
          >
          <button class="btn subtle" @click="go(2)">
            {{ p.t("设备开关", "Device access") }}
          </button>
        </div>
        <article class="box">
          <h3>{{ p.t("新手三步", "Getting started") }}</h3>
          <ol class="list-decimal pl-6 space-y-2">
            <li>{{ p.t("选择套餐并完成付款", "Choose a plan and pay") }}</li>
            <li>
              {{
                p.t(
                  "在设备管理添加 Windows、Android 或 iPhone 设备",
                  "Add your Windows, Android or iPhone device",
                )
              }}
            </li>
            <li>
              {{
                p.t(
                  "下载客户端，或用 Shadowrocket / Clash Mi / Karing / Hiddify 一键导入订阅",
                  "Download the client, or import with Shadowrocket, Clash Mi, Karing or Hiddify",
                )
              }}
            </li>
          </ol>
        </article>
        <article class="box feature">
          <small>MEMBERSHIP</small>
          <h2 class="mt-2">
            {{ a?.title || p.t("尚未订阅", "No subscription") }}
          </h2>
          <template v-if="a"
            ><p>
              {{
                active
                  ? p.t("使用中", "Active")
                  : p.t("暂停、到期或配额已用完", "Inactive or quota exhausted")
              }}
              · {{ date(a.until) }} {{ p.t("到期", "expires") }}
            </p>
            <div class="bar"><i :style="{ width: pct + '%' }" /></div>
            <p>
              {{ gb(a.used) }} / {{ gb(a.quota) }}　{{ p.t("剩余", "Left") }}
              {{ gb(String(Math.max(0, Number(a.quota) - Number(a.used)))) }}
            </p></template
          >
          <button class="btn mt-6" @click="go(1)">
            {{ p.t("购买或续费", "Choose or renew") }} ↗
          </button>
        </article>
        <div class="duo">
          <button class="box text-left" @click="go(2)">
            <h3>
              {{ p.t("已绑定设备", "Devices") }}　{{ a?.devices.length || 0 }} /
              {{ a?.slots || 0 }}
            </h3>
            <p class="quiet">
              {{ onlineCount }}
              {{
                p.t("台近期在线 · 管理订阅", "recently online · Manage links")
              }}
              →
            </p>
          </button>
          <button class="box text-left" @click="go(4)">
            <h3>
              {{ p.t("可提现", "Available") }}　{{ money(d.wallet.available) }}
            </h3>
            <p class="quiet">
              {{ p.t("邀请好友享 30% 返佣", "Earn 30% on direct referrals") }} →
            </p>
          </button>
        </div>
      </template>
      <template v-if="tab === 1"
        ><article id="checkout" v-if="plan" class="box">
          <h3>
            {{ plan.title }} · {{ months }} {{ p.t("个月", "months") }} ·
            {{
              money(
                months === 1
                  ? plan.monthly
                  : months === 3
                    ? plan.quarterly
                    : plan.yearly,
              )
            }}
          </h3>
          <p
            class="quiet"
            v-if="!d.nodes.some((n: any) => n.tier <= plan.tier)"
          >
            当前套餐暂无在线节点，请先联系客服确认可用时间。
          </p>
          <label v-if="channel"
            >{{ p.t("支付方式", "Payment")
            }}<select v-model="channel">
              <option v-for="m in d.methods" :key="m.id" :value="m.id">
                {{ m.label }}
              </option>
              <option v-for="ch in d.channels" :key="ch" :value="ch">
                {{ status(ch) }}
              </option>
            </select></label
          >
          <p class="quiet" v-else>
            {{ p.t("支付尚未开启，请联系客服", "Payments are not available.") }}
          </p>
          <p v-if="method">
            手续费 {{ money(fee) }} · 应付 <b>{{ money(basePrice + fee) }}</b>
          </p>
          <button class="btn mt-4" :disabled="!channel || p.busy" @click="buy">
            {{ p.t("确认下单", "Place order") }}
          </button>
        </article>
        <Plans
          :plans="d.plans"
          :selected="plan?.id"
          :cycle="months"
          @cycle="months = $event"
          @choose="choose"
      /></template>
      <template v-if="tab === 2"
        ><form class="box" @submit.prevent="device('add')">
          <h3>
            {{ a?.devices.length || 0 }} / {{ a?.slots || 0 }}
            {{ p.t("台设备", "devices") }}
          </h3>
          <label
            >{{ p.t("设备名称", "Device name")
            }}<input
              v-model="name"
              placeholder="iPhone"
              maxlength="40"
              required
          /></label>
          <button class="btn mt-4" :disabled="!active || p.busy">
            {{ p.t("添加设备", "Add device") }}
          </button>
          <p class="quiet mt-4">
            {{
              p.t(
                "每台设备单独导入。订阅链接包含密钥，切勿分享。",
                "Keep your device URL private.",
              )
            }}
          </p>
        </form>
        <div v-for="item in a?.devices" :key="item.id" class="box">
          <div class="heading">
            <h3>{{ item.name }}</h3>
            <button
              role="switch"
              :aria-checked="!item.paused"
              :disabled="p.busy"
              class="device-toggle"
              @click="pauseDevice(item)"
            >
              <i />{{
                item.paused
                  ? p.t("授权已暂停", "Access paused")
                  : p.t("已授权", "Access enabled")
              }}
            </button>
          </div>
          <p class="quiet">
            {{
              p.t(
                "授权切换将在节点下次同步时生效。请在客户端连接或断开。",
                "Access changes take effect on next sync. Use the client to connect or disconnect.",
              )
            }}
          </p>
          <p class="quiet">
            {{ p.t("最近活跃", "Last active") }} · {{ date(item.seen) }}
          </p>
          <div class="actions">
            <button v-if="!item.paused" class="btn" @click="p.copy(item.url)">
              {{ p.t("复制 Mihomo 订阅", "Copy Mihomo URL") }}</button
            ><button
              v-if="!item.paused"
              class="btn subtle"
              @click="p.copy(clashSubscription(item.url))"
            >{{ p.t("复制 Clash Mi 订阅", "Copy Clash Mi YAML URL") }}</button
            ><button
              v-if="!item.paused"
              class="btn subtle"
              @click="p.copy(shadowrocketSubscription(item.url))"
            >
              {{
                p.t("复制 Shadowrocket 订阅", "Copy Shadowrocket URL")
              }}</button
>
            <button
              v-if="!item.paused"
              class="btn subtle"
              @click="toggleQr(item)"
            >
              {{
                subQr[item.id]
                  ? p.t("隐藏二维码", "Hide QR")
                  : p.t("订阅二维码", "Subscription QR")
              }}
            </button>
            <a
              v-if="!item.paused"
              class="btn subtle"
              :href="shadowrocketImportLink(item.url)"
              >Shadowrocket {{ p.t("一键导入", "Import") }}</a
            >
            <a
              v-if="!item.paused"
              class="btn subtle"
              :href="importLink('clashmi', item.url)"
              >Clash Mi {{ p.t("一键导入", "Import") }}</a
            >
            <a
              v-if="!item.paused"
              class="btn subtle"
              :href="importLink('karing', item.url)"
              >Karing {{ p.t("一键导入", "Import") }}</a
            >
            <a
              v-if="!item.paused"
              class="btn subtle"
              :href="importLink('hiddify', item.url)"
              >Hiddify {{ p.t("一键导入", "Import") }}</a
            >
            <button @click="device('rotate', item.id)">
              {{ p.t("重置", "Rotate") }}</button
            ><button class="danger" @click="device('remove', item.id)">
              {{ p.t("移除", "Remove") }}
            </button>
          </div>
          <div v-if="subQr[item.id]" class="mt-4">
            <img
              :src="subQr[item.id]"
              alt="OLVU subscription QR"
              width="220"
              height="220"
            />
            <p class="quiet">
              {{
                p.t(
                  "此二维码适用于通用 Mihomo 订阅；Clash Mi 建议使用专用导入按钮或复制专用链接。请勿分享二维码。",
                  "This is the general Mihomo subscription. For Clash Mi, use its dedicated import or copy button. Keep this QR private.",
                )
              }}
            </p>
          </div>
        </div>
      </template>
      <template v-if="tab === 3">
        <div class="box" v-if="order">
          <h3>
            {{ order.title }} · {{ money(order.totalFen) }} ·
            {{ status(order.state) }}
          </h3>
          <p class="quiet">{{ order.id }}</p>
          <template v-if="order.state === 'PENDING' && order.payUrl">
            <div v-if="order.channel === 'USDT'" class="my-4">
              <p>{{ order.cryptoAmount }} USDT · {{ order.remoteId?.startsWith("be:usdt.bep20:") ? "BEP20 (BSC)" : "TRC20" }}</p>
              <button class="btn my-3" @click="show(order)">{{ p.t("打开 USDT 收银台", "Open USDT checkout") }}</button>
            </div>
            <a v-else class="btn my-4" :href="order.payUrl"
              >{{ status(order.channel) }} ↗</a
            >
            <p class="quiet">
              {{ p.t("付款截止", "Pay before") }} {{ date(order.deadline) }}
            </p></template
          >
          <button class="btn subtle mt-3" @click="refreshCheckout(false)">
            {{ p.t("刷新订单", "Refresh") }}
          </button>
        </div>
        <UsdtCheckout
          v-if="checkoutOpen && order && order.channel === 'USDT'"
          :order="order"
          :qr="qr"
          :refreshing="checkoutRefreshing"
          @close="checkoutOpen = false"
          @refresh="refreshCheckout"
        />
        <p v-if="!d.sales.length" class="box">暂无订单</p>
        <button
          class="row w-full text-left"
          v-for="s in d.sales"
          :key="s.id"
          @click="show(s)"
        >
          <span
            >{{ s.title }} · {{ s.months }} 月<small>{{
              date(s.created)
            }}</small></span
          ><b>{{ money(s.totalFen) }}</b
          ><span>{{ status(s.state) }} →</span>
        </button></template
      >
      <template v-if="tab === 4"
        ><article class="box feature">
          <h3>{{ p.t("一级邀请返佣", "Direct referral") }} · 30%</h3>
          <p>
            {{ d.user.code }}　·　{{ d.invited }}
            {{ p.t("位好友", "referrals") }}
          </p>
          <button class="btn mt-4" @click="p.copy(d.user.link)">
            {{ p.t("复制邀请链接", "Copy invitation") }}
          </button>
        </article>
        <form class="box" @submit.prevent="submit">
          <h3>
            {{ p.t("可提现", "Available") }}
            {{ money(d.wallet.available) }}　·　{{ p.t("待结算", "Pending") }}
            {{ money(d.wallet.pending) }}
          </h3>
          <p class="quiet">
            付款 7 天后结算，最低提现 ¥10。申请提交后冻结对应金额。
          </p>
          <div class="duo">
            <label
              >提现金额（元）<input
                v-model="amount"
                type="number"
                min="10"
                step="0.01"
                required
            /></label>
            <label
              >收款方式及账号<input
                v-model="dest"
                required
                minlength="5"
                maxlength="200"
            /></label>
          </div>
          <button class="btn mt-4" :disabled="p.busy">
            {{ p.t("申请提现", "Withdraw") }}
          </button>
        </form>
        <div class="box">
          <h3>提现记录</h3>
          <div class="line" v-for="x in d.payouts" :key="x.id">
            {{ date(x.created) }} · {{ money(x.fen) }} · {{ status(x.state) }}
            {{ x.note }}
          </div>
          <h3 class="mt-6">佣金明细</h3>
          <div class="line" v-for="x in d.earnings" :key="x.saleId">
            {{ x.saleId }} · {{ money(x.fen) }} ·
            {{ x.reversed ? "已冲销" : "结算于 " + date(x.availableAt) }}
          </div>
          <h3 class="mt-6">直接邀请</h3>
          <div class="line" v-for="x in d.referrals" :key="x.joined">
            {{ x.email }} · {{ date(x.joined) }}
          </div>
        </div>
      </template>
      <div class="actions" v-if="tab >= 3">
        <button :disabled="page === 1" @click="go(tab, page - 1)">←</button
        >{{ page
        }}<button
          :disabled="
            tab === 3
              ? d.sales.length < 20
              : Math.max(
                  d.earnings.length,
                  d.referrals.length,
                  d.payouts.length,
                ) < 20
          "
          @click="go(tab, page + 1)"
        >
          →
        </button>
      </div>
    </section>
  </main>
  <main v-else class="wrap py-16">正在载入…</main>
</template>
