<script setup lang="ts">
import QRCode from "qrcode";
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
const tab = ref(route.query.tab === "orders" ? 3 : route.query.tab === "devices" ? 2 : route.query.tab === "plans" ? 1 : 0),
  page = ref(1);
const d = computed(() => p.data),
  a = computed(() => d.value?.access);
const name = ref(""),
  renameId = ref<number | null>(null),
  renameLabel = ref(""),
  plan = ref<any>(),
  months = ref(1),
  channel = ref(""),
  order = ref<any>(),
  qr = ref(""),
  amount = ref(""),
  dest = ref(""),
  node = ref("");
const eligible = computed(
  () => d.value?.nodes.filter((n: any) => n.tier <= a.value?.tier) || [],
);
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
  if (o.channel === "USDT" && o.payUrl)
    qr.value = await QRCode.toDataURL(o.payUrl, { width: 208, margin: 2 });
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
        ? method.value.kind === "alipay"
          ? "ALIPAY"
          : "WECHAT"
        : channel.value,
      epayId: method.value?.id,
    });
    page.value = 1;
    await load();
    await show(item);
    if (item.epayId && item.payUrl && item.state === "PENDING")
      window.location.assign(item.payUrl);
  });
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
function devicePlatform(item: any) {
  return ({ WINDOWS: "Windows", ANDROID: "Android", IOS: "iOS", MACOS: "macOS", LINUX: "Linux" } as Record<string,string>)[item.platform] || p.t("旧版未上报", "Not reported");
}
function editDevice(item: any) {
  renameId.value = item.id;
  renameLabel.value = item.displayName || item.name;
}
function saveDeviceLabel(item: any) {
  if (!renameLabel.value.trim()) return;
  p.run(async () => {
    await p.api("device/rename", {deviceId: item.id, label: renameLabel.value.trim()});
    renameId.value = null;
    await load();
    p.tell(p.t("设备名称已更新", "Name updated"));
  });
}
function device(op: string, deviceId?: number) {
  if (op === "remove" && !confirm(p.t("解除绑定将撤销这台设备的授权并释放名额，节点在下次同步时断开；确定继续？","Unbind, revoke this device and free its slot at the next gateway sync?"))) return;
  if (op === "rotate" && !confirm(p.t("旧密钥与链接将失效，是否继续？","Rotate the device credentials?"))) return;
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
      <p class="kicker">MY VELA</p>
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
            <p class="kicker">VELA　/　WINDOWS</p>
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
      <template v-if="tab === 2">
        <section class="olvu-device-page">
          <div class="box olvu-device-summary">
            <div class="heading"><div>
              <p class="quiet">{{ p.t("已绑定设备", "Bound devices") }}</p>
              <h2>{{ a?.devices.length || 0 }} <span>/ {{ a?.slots || 0 }}</span></h2>
            </div><button class="olvu-action primary" @click="go(1)">{{p.t("查看升级套餐","View plans")}}</button></div>
            <div class="olvu-meter" role="progressbar" :aria-valuenow="a?.devices.length || 0" :aria-valuemax="a?.slots || 1" aria-valuemin="0">
              <div :style="{width: Math.min(100, 100*(a?.devices.length || 0)/Math.max(1,a?.slots || 0))+'%'}"></div>
            </div>
            <p class="quiet">{{ p.t("浏览器未绑定具体客户端；本机标识请在客户端查看。解除绑定后将在节点下次同步时撤销授权。","Use the app to identify the current device. Unbinding revokes access at the next gateway sync.") }}</p>
            <button class="olvu-action" :disabled="p.busy" @click="p.run(load)">{{p.t("刷新设备","Refresh devices")}}</button>
          </div>
          <div v-if="!a?.devices?.length" class="box quiet">{{p.t("暂无绑定设备。登录客户端连接时可创建本机设备。","No devices yet. Connect in the app to add one.")}}</div>
          <article v-for="item in a?.devices" :key="item.id" class="box olvu-device">
            <div class="olvu-device-head">
              <div class="olvu-device-icon" aria-hidden="true">{{item.platform === "ANDROID" || item.platform === "IOS" ? "M" : item.platform === "WINDOWS" || item.platform === "MACOS" || item.platform === "LINUX" ? "PC" : "?"}}</div>
              <div class="olvu-device-name">
                <h3>{{item.displayName || item.name}} <small>#{{item.id}}</small></h3>
                <p class="quiet">{{devicePlatform(item)}} · {{item.clientVersion || p.t("版本未上报","Version unknown")}}</p>
              </div>
              <button class="olvu-action" :disabled="p.busy" @click="editDevice(item)">{{p.t("改名","Rename")}}</button>
            </div>
            <form v-if="renameId === item.id" class="olvu-rename" @submit.prevent="saveDeviceLabel(item)">
              <input v-model="renameLabel" maxlength="40" required :aria-label="p.t('设备显示名称','Display name')" />
              <button class="olvu-action primary" :disabled="p.busy">{{p.t("保存","Save")}}</button>
              <button type="button" class="olvu-action" @click="renameId=null">{{p.t("取消","Cancel")}}</button>
            </form>
            <dl class="olvu-device-data">
              <dt>{{p.t("设备型号 / 系统","Model / OS")}}</dt><dd>{{item.model || p.t("未上报","Not reported")}}</dd>
              <dt>{{p.t("设备标识","Device identity")}}</dt><dd>{{item.name}}</dd>
              <dt>{{p.t("首次绑定","First bound")}}</dt><dd>{{date(item.created)}}</dd>
              <dt>{{p.t("最近节点活动","Last node activity")}}</dt><dd>{{date(item.seen)}}</dd>
              <dt>{{p.t("最近配置授权","Last config request")}}</dt><dd>{{date(item.lastClientAt)}}</dd>
            </dl>
            <div class="olvu-device-actions">
              <span :class="['olvu-state',item.paused?'paused':'']">{{item.paused?p.t("已暂停","Paused"):p.t("已授权","Authorized")}}</span>
              <button class="olvu-action" :disabled="p.busy" @click="pauseDevice(item)">{{item.paused?p.t("恢复","Resume"):p.t("暂停","Pause")}}</button>
              <button class="olvu-action remove" :disabled="p.busy" @click="device('remove',item.id)">{{p.t("解除绑定","Unbind")}}</button>
            </div>
            <details class="olvu-advanced">
              <summary>{{p.t("高级订阅管理","Advanced subscription")}}</summary>
              <p class="quiet">{{p.t("链接含设备凭据，切勿分享。","Keep device credentials private.")}}</p>
              <div class="actions">
                <button v-if="!item.paused" class="olvu-action" @click="p.copy(item.url)">{{p.t("复制订阅","Copy URL")}}</button>
                <a v-if="!item.paused" class="olvu-action" :href="item.url+'?format=wg&node='+node">WireGuard .conf</a>
                <button class="olvu-action" :disabled="p.busy" @click="device('rotate',item.id)">{{p.t("重置密钥","Rotate keys")}}</button>
              </div>
            </details>
          </article>
          <details class="box olvu-advanced">
            <summary>{{p.t("手动添加独立设备","Manually add a device")}}</summary>
            <form @submit.prevent="device('add')">
              <label>{{p.t("设备名称","Device name")}}<input v-model="name" maxlength="40" placeholder="iPhone" required/></label>
              <label>{{p.t("WireGuard 节点","WireGuard gateway")}}<select v-model="node"><option value="">{{p.t("自动选择","Automatic")}}</option><option v-for="n in eligible" :key="n.id" :value="n.id">{{n.name}}</option></select></label>
              <button class="olvu-action primary" :disabled="!active || p.busy || (a?.devices.length || 0) >= (a?.slots || 0)">{{p.t("添加设备","Add device")}}</button>
            </form>
          </details>
        </section>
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
              <b>{{ order.cryptoAmount }} USDT · TRC20</b
              ><img v-if="qr" :src="qr" alt="TRC20" /><button
                class="break-all"
                @click="p.copy(order.payUrl)"
              >
                {{ order.payUrl }} ⧉
              </button>
              <p>仅限 TRC20 网络。请核对地址、金额及有效期。</p>
            </div>
            <a v-else class="btn my-4" :href="order.payUrl"
              >{{ status(order.channel) }} ↗</a
            >
            <p class="quiet">
              {{ p.t("付款截止", "Pay before") }} {{ date(order.deadline) }}
            </p></template
          >
          <button class="btn subtle mt-3" @click="go(3)">
            {{ p.t("刷新订单", "Refresh") }}
          </button>
        </div>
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


<style scoped>
.olvu-device-page{--olvu-blue:#3157ce;--olvu-ink:#141619;--olvu-muted:#525d6b;color:var(--olvu-ink);display:grid;gap:12px}
.olvu-device-page .box{background:#fff;border:1px solid #e1e5ec;border-radius:16px;margin:0;padding:20px}
.olvu-device-page .quiet{color:var(--olvu-muted)}
.olvu-device-summary h2{font-size:30px;line-height:1.2;font-weight:600;margin:3px 0 12px}
.olvu-device-summary h2 span{font-size:19px;color:var(--olvu-muted);font-weight:400}
.olvu-meter{height:7px;background:#e4eafb;border-radius:8px;overflow:hidden;margin-bottom:12px}
.olvu-meter>div{height:100%;background:var(--olvu-blue);border-radius:8px}
.olvu-device-head{display:flex;align-items:center;gap:13px}
.olvu-device-icon{width:46px;height:46px;flex:none;border-radius:12px;background:#e4eafb;color:var(--olvu-blue);display:grid;place-items:center;font-size:16px;font-weight:600}
.olvu-device-name{min-width:0;flex:1}.olvu-device-name h3{font-size:17px;font-weight:600;overflow-wrap:anywhere}.olvu-device-name small{font-size:12px;color:var(--olvu-muted);font-weight:400}
.olvu-device-name p{font-size:13px;margin:3px 0}
.olvu-device-data{display:grid;grid-template-columns:minmax(95px,auto) minmax(0,1fr);gap:9px 16px;padding:15px 0;margin:12px 0;border-top:1px solid #e8ebf0;border-bottom:1px solid #e8ebf0;font-size:13px}
.olvu-device-data dt{color:var(--olvu-muted)}.olvu-device-data dd{margin:0;overflow-wrap:anywhere}
.olvu-device-actions{display:flex;gap:8px;align-items:center;justify-content:flex-end;flex-wrap:wrap}
.olvu-action{display:inline-flex;align-items:center;justify-content:center;background:#e4eafb;color:#3157ce;padding:8px 12px;border:1px solid transparent;border-radius:10px;font-size:13px;font-weight:500;cursor:pointer;text-decoration:none}
.olvu-action.primary{background:#3157ce;color:#fff}.olvu-action.remove{background:#fff;color:#b42318;border-color:#e6b8b5}
.olvu-action:disabled{opacity:.5;cursor:not-allowed}
.olvu-state{margin-right:auto;color:#16734b;font-size:13px}.olvu-state.paused{color:#626c79}
.olvu-advanced{margin-top:12px;font-size:13px;color:var(--olvu-muted)}.olvu-advanced summary{cursor:pointer}
.olvu-rename{display:flex;gap:8px;margin-top:12px;align-items:center}.olvu-rename input{flex:1;min-width:0}
@media(max-width:480px){.olvu-device-page .box{padding:14px}.olvu-device-data{gap:8px 10px}.olvu-rename{flex-wrap:wrap}.olvu-rename input{flex-basis:100%}}
</style>