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
];
const tab = ref(route.query.tab === "orders" ? 3 : 0),
  page = ref(1);
const d = computed(() => p.data),
  a = computed(() => d.value?.access);
const name = ref(""),
  plan = ref<any>(),
  months = ref(1),
  channel = ref(""),
  order = ref<any>(),
  qr = ref(""),
  amount = ref(""),
  dest = ref(""),
  node = ref("");
const paying = ref(false),
  payError = ref(""),
  request = ref("");
const charge = computed(() =>
  !plan.value
    ? 0
    : months.value === 1
      ? plan.value.monthly
      : months.value === 3
        ? plan.value.quarterly
        : plan.value.yearly,
);
const liveAccess = computed(() =>
  a.value && new Date(a.value.until).getTime() > Date.now() ? a.value : null,
);
const exceeds = computed(
  () =>
    liveAccess.value &&
    plan.value &&
    liveAccess.value.devices.length > plan.value.slots,
);
const changed = computed(
  () =>
    liveAccess.value &&
    plan.value &&
    (liveAccess.value.title !== plan.value.title ||
      liveAccess.value.tier !== plan.value.tier ||
      liveAccess.value.slots !== plan.value.slots),
);
watch(
  [plan, months, channel],
  () => {
    payError.value = "";
    request.value = "";
  },
  { flush: "sync" },
);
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
async function load() {
  p.data = await p.api("user?page=" + page.value);
}
function go(i: number, n = 1) {
  if (paying.value) return;
  tab.value = i;
  page.value = n;
  order.value = null;
  plan.value = null;
  p.run(load);
}
onMounted(() =>
  p.init(async () => {
    await load();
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
  if (paying.value) return;
  plan.value = item;
  months.value = m;
  if (!d.value.channels.includes(channel.value))
    channel.value = d.value.channels[0] || "";
  nextTick(() => window.scrollTo({ top: 0, behavior: "smooth" }));
}
async function show(o: any) {
  tab.value = 3;
  order.value = o;
  qr.value = "";
  if (o.channel === "USDT" && o.payUrl)
    qr.value = await QRCode.toDataURL(o.payUrl, { width: 208, margin: 2 });
}
async function buy() {
  if (paying.value || !plan.value || !channel.value || exceeds.value) return;
  const selected = plan.value;
  paying.value = true;
  payError.value = "";
  try {
    request.value ||= crypto.randomUUID();
    const item = await p.api("order", {
      requestId: request.value,
      planId: selected.id,
      months: months.value,
      channel: channel.value,
      expectedFen: charge.value,
      expectedTitle: selected.title,
      expectedGib: selected.gib,
      expectedSlots: selected.slots,
      expectedTier: selected.tier,
    });
    if (item.state !== "PAID") {
      payError.value =
        "订单暂未开通，请查看订单记录，勿重复下单。订单号 " + item.id;
      return;
    }
    page.value = 1;
    await show(item);
    p.tell("模拟付款成功 · " + item.title + " · " + money(item.totalFen));
    try {
      await load();
    } catch {
      p.tell("订单已支付，刷新页面查看套餐。", true);
    }
  } catch (err: any) {
    payError.value = err.message || "模拟付款失败，请检查 Docker 服务。";
  } finally {
    paying.value = false;
  }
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
      <template v-if="tab === 0">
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
        ><article v-if="plan" class="box" data-testid="checkout">
          <div class="flex gap-3 items-center justify-between flex-wrap">
            <h3>
              {{ plan.title }} · {{ months }} {{ p.t("个月", "months") }} ·
              {{ money(charge) }}
            </h3>
            <span class="badge">{{
              changed ? "模拟换购" : liveAccess ? "模拟续费" : "模拟开通"
            }}</span>
          </div>
          <p class="mt-2">
            本次增加 {{ plan.gib * months }} GiB · {{ plan.slots }} 台设备 · L{{
              plan.tier
            }}
          </p>
          <p class="quiet mt-2" v-if="changed">
            当前套餐「{{ liveAccess.title }}」。模拟付款后立即切换到「{{
              plan.title
            }}」，原有效期和剩余流量累加，设备上限和节点等级按新套餐生效。
          </p>
          <p v-if="exceeds" class="danger mt-2">
            已有 {{ liveAccess.devices.length }} 台设备，新套餐最多
            {{ plan.slots }} 台。请先到设备管理移除多余设备。
          </p>
          <p v-if="a?.suspended" class="danger mt-2">
            订阅已暂停，请先由管理员恢复。
          </p>
          <label v-if="channel"
            >{{ p.t("支付方式", "Payment")
            }}<select v-model="channel" :disabled="paying">
              <option v-for="ch in d.channels" :key="ch" :value="ch">
                {{ status(ch) }}
              </option>
            </select></label
          >
          <p class="quiet" v-else>
            {{ p.t("支付尚未开启，请联系客服", "Payments are not available.") }}
          </p>
          <button
            class="btn mt-4"
            :disabled="
              !channel || paying || p.busy || !!exceeds || a?.suspended
            "
            @click="buy"
          >
            {{
              paying
                ? "正在处理…"
                : p.t("模拟付款并开通", "Simulate payment") +
                  " · " +
                  plan.title +
                  " " +
                  money(charge)
            }}
          </button>
          <p v-if="payError" role="alert" class="mt-4 danger">{{ payError }}</p>
        </article>
        <Plans
          :plans="d.plans"
          :selected-id="plan?.id"
          :locked="paying"
          checkout
          v-model:cycle="months"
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
          <label
            >{{ p.t("WireGuard 节点", "WireGuard gateway")
            }}<select v-model="node">
              <option value="">{{ p.t("自动选择", "Automatic") }}</option>
              <option v-for="n in eligible" :key="n.id" :value="n.id">
                {{ n.name }}
              </option>
            </select></label
          >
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
          <h3>{{ item.name }}</h3>
          <p class="quiet">
            {{ p.t("最近活跃", "Last active") }} · {{ date(item.seen) }}
          </p>
          <div class="actions">
            <button class="btn" @click="p.copy(item.url)">
              {{ p.t("复制 Mihomo 订阅", "Copy Mihomo URL") }}</button
            ><a class="btn subtle" :href="item.url + '?format=wg&node=' + node"
              >WireGuard（需真实节点）</a
            >
            <button @click="device('rotate', item.id)">
              {{ p.t("重置", "Rotate") }}</button
            ><button class="danger" @click="device('remove', item.id)">
              {{ p.t("移除", "Remove") }}
            </button>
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
