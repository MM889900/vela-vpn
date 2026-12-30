<script setup lang="ts">
import { usePortal, date, money, status, gb } from "~/stores/portal";
import QRCode from "qrcode";
const p = usePortal(),
  a = ref<any>(),
  page = ref(1),
  q = ref(""),
  i = ref(0),
  edit = ref<any>(),
  sensitive = ref(""),
  qrUser = ref<any>(),
  qrImg = ref("");
const warnings = computed(
  () =>
    a.value?.nodes.filter(
      (v: any) =>
        v.live &&
        ((v.seen && !v.online) || (v.online && v.cores && v.load1 >= v.cores)),
    ) || [],
);
const sections = [
  "数据看板",
  "用户与订阅",
  "套餐管理",
  "订单管理",
  "邀请佣金",
  "提现审核",
  "节点管理",
  "系统设置",
  "操作日志",
  "客服工单",
  "支付管理",
  "邮件设置",
  "财务统计",
];
const labels: Record<string, string> = {
  title: "套餐名称",
  summary: "说明",
  monthly: "月价（分）",
  quarterly: "季价（分）",
  yearly: "年价（分）",
  slots: "设备数",
  gib: "每月折算 GiB",
  tier: "节点等级",
  live: "启用",
  name: "节点名称",
  host: "公网主机名或 IPv4",
  port: "UDP 端口",
  publicKey: "WireGuard 公钥",
  brand: "站点名称",
  logo: "Logo 路径（例如 /images/logo.png）",
  support: "客服联系方式",
  banner: "公告",
  usdt: "NOWPayments USDT",
  alipay: "Stripe 支付宝",
  wechat: "Stripe 微信支付",
  usdFen: "每美元折合人民币分",
};
const fields = computed(() =>
  i.value === 2
    ? [
        "title",
        "summary",
        "monthly",
        "quarterly",
        "yearly",
        "gib",
        "slots",
        "tier",
        "live",
      ]
    : i.value === 6
      ? ["name", "host", "port", "publicKey", "tier", "live"]
      : [
          "brand",
          "logo",
          "support",
          "banner",
          "usdFen",
          "usdt",
          "alipay",
          "wechat",
        ],
);
const version = ref(0);
async function load() {
  version.value++;
  a.value = await p.api(
    "admin?page=" + page.value + "&search=" + encodeURIComponent(q.value),
  );
  if (i.value === 7) edit.value = { ...a.value.settings, id: undefined };
}
function go(n: number, num = 1) {
  i.value = n;
  edit.value = null;
  page.value = num;
  sensitive.value = "";
  p.run(load);
}
onMounted(() =>
  p.init(async () => {
    p.data = await p.api("user");
    if (p.data.user.role !== "ADMIN") {
      await navigateTo("/account");
      return;
    }
    await load();
  }),
);
function action(op: string, body: any, warn = "") {
  if (warn && !confirm(warn)) return;
  p.run(async () => {
    const r = await p.api("admin/" + op, body);
    sensitive.value = r.secret
      ? "节点密钥，仅本次显示，请立即保存　" + r.secret
      : r.account
        ? "收款信息　" + r.account
        : "";
    edit.value = null;
    await load();
    p.tell("操作成功");
  });
}
const daysLeft=(u:any)=>u.access?Math.ceil((new Date(u.access.until).getTime()-Date.now())/86400000):null;
async function showQr(u:any){qrUser.value=u;qrImg.value="";const d=u.access?.devices?.[0];if(d)qrImg.value=await QRCode.toDataURL(d.link,{width:320,margin:2});}
function startEdit(v: any) {
  edit.value = { ...v };
  window.scrollTo({ top: 0, behavior: "smooth" });
}
function create() {
  edit.value =
    i.value === 2
      ? {
          title: "",
          summary: "",
          monthly: 1900,
          quarterly: 5200,
          yearly: 18000,
          gib: 60,
          tier: 1,
          slots: 2,
          live: true,
        }
      : {
          name: "",
          host: "",
          port: 51820,
          publicKey: "",
          tier: 1,
          live: false,
        };
}
const trialHours = ref(24);
const trialGib = ref(2);
function startTrial(u: any) {
  const hours = trialHours.value, gib = trialGib.value;
  if (!Number.isInteger(hours) || hours < 1 || hours > 168 ||
      !Number.isInteger(gib) || gib < 1 || gib > 20)
    return p.tell("请填写整数，时长 1–168 小时，流量 1–20 GiB", true);
  action("trial", { id: u.id, hours, gib },
    `确认给 ${u.email} 免费开通 ${hours} 小时、${gib} GiB、1 台设备的 L1 试用？每个账号限一次。`);
}
function grant(id: string) {
  const index = prompt(
    "输入套餐序号。将覆盖原订阅、清零流量并移除全部设备。\n" +
      a.value.plans
        .map((v: any, j: number) => j + 1 + " " + v.title)
        .join("\n"),
  );
  if (!index) return;
  const plan = a.value.plans[Number(index) - 1];
  if (!plan) return;
  const days = Number(prompt("开通天数", "30"));
  if (days)
    action("grant", { id, planId: plan.id, days }, "确认覆盖现有订阅？");
}
function transfer(op: string, id: string) {
  const reference = prompt(
    op === "refund"
      ? "仅在渠道已完成退款后填写退款流水号。已开通订单将冻结订阅，需复核其他订单。"
      : "已实际打款后填写唯一流水号",
  );
  if (reference)
    action(op, { id, reference, state: "PAID" }, "确认流水号与金额均已核对？");
}
const gridDark = ref(false);
const filterBy = ref("全部");
const sortBy = ref("最新注册");
const selected = ref<string[]>([]);
const expanded = ref("");
const sampled = ref(Date.now());
const gridRows = computed(() =>
  ((a.value?.users ?? []) as any[]).map((u: any) => {
    const sub = u.access;
    const used = Number(sub?.used ?? 0);
    const quota = Number(sub?.quota ?? 0);
    const remaining = Math.max(0, quota - used);
    const expiry = sub ? Date.parse(sub.until) : Infinity;
    const days = Math.ceil((expiry - sampled.value) / 86400000);
    const seen = sub?.devices?.[0]?.seen;
    const recent = !!seen && Date.parse(seen) >= sampled.value - 180000;
    const state = u.banned
      ? "已封禁"
      : !sub
        ? "无订阅"
        : sub.suspended
          ? "已暂停"
          : days <= 0
            ? "已到期"
            : !remaining
              ? "已用尽"
              : "正常";
    return {
      u,
      used,
      remaining,
      expiry,
      days,
      seen,
      recent,
      state,
      percent: quota ? Math.min(100, (100 * used) / quota) : 0,
      low: !!sub && remaining <= quota * 0.1,
      soon: days > 0 && days <= 7,
    };
  }),
);
type GridRow = (typeof gridRows.value)[number];
const gridStats = computed(() => {
  const rows: GridRow[] = gridRows.value;
  return {
    users: rows.length,
    subs: rows.filter((r) => r.u.access).length,
    low: rows.filter((r) => r.low).length,
    soon: rows.filter((r) => r.soon).length,
    expired: rows.filter((r) => r.days <= 0).length,
    used: rows.reduce((n, r) => n + r.used, 0),
  };
});
const visibleRows = computed(() => {
  const rows: GridRow[] = gridRows.value;
  const f = filterBy.value;
  const result = rows.filter(
    (r) =>
      f === "全部" ||
      f === r.state ||
      (f === "近期活跃" && r.recent) ||
      (f === "流量不足" && r.low) ||
      (f === "7天内到期" && r.soon),
  );
  if (sortBy.value === "到期优先") result.sort((x, y) => x.expiry - y.expiry);
  if (sortBy.value === "活跃优先")
    result.sort((x, y) => Number(y.recent) - Number(x.recent));
  if (sortBy.value === "剩余最少")
    result.sort(
      (x, y) =>
        Number(!!y.u.access) - Number(!!x.u.access) ||
        x.remaining - y.remaining,
    );
  return result;
});
const selectable = computed(() =>
  visibleRows.value.filter((r) => r.u.access && !r.u.banned).map((r) => r.u.id),
);
watch([a, filterBy], () => {
  selected.value = [];
  expanded.value = "";
  trialHours.value = 24;
  trialGib.value = 2;
  sampled.value = Date.now();
});
function bulkSuspend(suspended: boolean) {
  const targets = visibleRows.value.filter(
    ({ u }) =>
      selected.value.includes(u.id) &&
      u.access &&
      !u.banned &&
      u.access.suspended !== suspended,
  );
  if (!targets.length) {
    p.tell("没有需要变更的订阅");
    return;
  }
  if (
    !confirm(
      "确认" + (suspended ? "暂停" : "恢复") + targets.length + " 个订阅？",
    )
  )
    return;
  p.run(async () => {
    let done = 0;
    try {
      for (const { u } of targets) {
        await p.api("admin/suspend", { id: u.id, suspended });
        done++;
      }
    } catch {
      await load();
      p.tell(
        "批量操作中断，已确认 " +
          done +
          " / " +
          targets.length +
          "，请核对刷新后的状态",
        true,
      );
      return;
    }
    await load();
    p.tell("已更新 " + done + " 个订阅");
  });
}
</script>
<template>
  <main
    class="wrap dashboard"
    :style="i === 1 ? { maxWidth: '1680px' } : undefined"
    v-if="a"
  >
    <aside>
      <p class="kicker">超级管理员</p>
      <button
        v-for="(v, j) in sections"
        :key="j"
        :class="{ selected: j === i }"
        @click="go(j)"
      >
        {{ v }}
      </button>
    </aside>
    <section class="min-w-0 space-y-5">
      <div class="heading">
        <h2>{{ sections[i] }}</h2>
        <button class="btn small" @click="go(i, page)">刷新</button>
      </div>
      <form
        v-if="[1, 3, 4, 5].includes(i)"
        class="flex items-center gap-3"
        @submit.prevent="go(i)"
      >
        <input
          v-model="q"
          :placeholder="i === 1 ? '搜索用户邮箱' : '搜索邮箱或订单号'"
        /><button class="btn small shrink-0">查找</button>
      </form>
      <div v-if="sensitive" class="box break-all">
        {{ sensitive }}
        <button class="btn small" @click="sensitive = ''">隐藏</button>
      </div>
      <Operations v-if="i >= 10" :key="i + '@' + version" :tab="i" /><Tickets
        v-if="i === 9"
        staff
      />
      <template v-if="i === 0">
        <article class="fleet">
          <div>
            <p class="kicker">GATEWAYS　/　节点网络</p>
            <h2>
              {{ a.nodes.filter((n: any) => n.online).length }}
              <span>/ {{ a.nodes.length }} 个节点在线</span>
            </h2>
            <p>
              近三分钟活跃 {{ a.stats.recentUsers }} 人 ·
              {{ a.stats.recentDevices }} 台设备
            </p>
          </div>
          <button class="btn lime" @click="go(6)">管理节点 ↗</button>
        </article>
        <div class="duo">
          <button class="box text-left" @click="go(9)">
            待处理工单 <b>{{ a.stats.openTickets }}</b>　→
          </button>
          <button class="box text-left" @click="go(5)">
            待审核提现 <b>{{ a.stats.pendingPayouts }}</b>　→
          </button>
        </div>
        <div v-if="warnings.length" class="box text-amber-900" role="status">
          <h3>节点提醒</h3>
          <p v-for="v of warnings" :key="v.id">
            {{ v.name }} ·
            {{
              v.online ? "一分钟平均负载达到或超过核心数" : "超过 90 秒未同步"
            }}
          </p>
        </div>
      </template>
      <div class="metric" v-if="i === 0">
        <article
          v-for="(v, k) in {
            注册用户: a.stats.members,
            有效订阅: a.stats.active,
            累计订单: a.stats.total,
            已结算收入: money(a.stats.paid),
          }"
          :key="k"
          class="box"
        >
          <p class="quiet">{{ k }}</p>
          <h2>{{ v }}</h2>
        </article>
      </div>
      <section v-if="i === 1" class="members" :class="{ night: gridDark }">
        <div class="controls">
          <strong>本页 {{ gridStats.users }} 人</strong
          ><span>有订阅 {{ gridStats.subs }}</span
          ><span>剩余 ≤10% · {{ gridStats.low }}</span
          ><span>7天内到期 {{ gridStats.soon }}</span
          ><span>已到期 {{ gridStats.expired }}</span
          ><span>已用 {{ gb(String(gridStats.used)) }}</span>
          <button class="theme" @click="gridDark = !gridDark">
            {{ gridDark ? "浅色" : "深色" }}表格
          </button>
        </div>
        <div class="controls">
          本页筛选
          <select v-model="filterBy" aria-label="本页筛选">
            <option
              v-for="f in [
                '全部',
                '正常',
                '无订阅',
                '已封禁',
                '已暂停',
                '已到期',
                '已用尽',
                '近期活跃',
                '流量不足',
                '7天内到期',
              ]"
              :key="f"
            >
              {{ f }}
            </option>
          </select>
          <select v-model="sortBy" aria-label="本页排序">
            <option
              v-for="f in ['最新注册', '到期优先', '活跃优先', '剩余最少']"
              :key="f"
            >
              {{ f }}
            </option>
          </select>
          <span>已选 {{ selected.length }}</span>
          <button
            :disabled="p.busy || !selected.length"
            @click="bulkSuspend(true)"
          >
            批量暂停
          </button>
          <button
            :disabled="p.busy || !selected.length"
            @click="bulkSuspend(false)"
          >
            批量恢复
          </button>
        </div>
        <div class="scroll">
          <table>
            <thead>
              <tr>
                <th>
                  <input
                    type="checkbox"
                    aria-label="全选本页可操作订阅"
                    :disabled="!selectable.length || p.busy"
                    :checked="
                      !!selected.length && selected.length === selectable.length
                    "
                    :indeterminate="
                      !!selected.length && selected.length < selectable.length
                    "
                    @change="
                      selected =
                        selected.length === selectable.length
                          ? []
                          : selectable.slice()
                    "
                  />
                </th>
                <th
                  v-for="h in [
                    '操作',
                    '启用',
                    '活跃',
                    '用户',
                    '套餐 / 等级',
                    '流量 · 已用 / 总量',
                    '剩余',
                    '到期',
                  ]"
                  :key="h"
                >
                  {{ h }}
                </th>
              </tr>
            </thead>
            <tbody>
              <template
                v-for="{
                  u,
                  state,
                  seen,
                  recent,
                  percent,
                  remaining,
                  low,
                  days,
                  soon,
                } in visibleRows"
                :key="u.id"
              >
                <tr>
                  <td>
                    <input
                      type="checkbox"
                      :aria-label="'选择 ' + u.email"
                      v-model="selected"
                      :value="u.id"
                      :disabled="!u.access || u.banned || p.busy"
                    />
                  </td>
                  <td>
                    <button
                      :aria-expanded="expanded === u.id"
                      @click="expanded = expanded === u.id ? '' : u.id"
                    >
                      {{ expanded === u.id ? "收起" : "管理" }}
                    </button>
                  </td>
                  <td>
                    <button
                      v-if="u.access"
                      class="toggle"
                      role="switch"
                      :aria-label="u.email + ' 订阅开关'"
                      :aria-checked="!u.access.suspended"
                      :disabled="p.busy || u.banned"
                      @click="
                        action(
                          'suspend',
                          { id: u.id, suspended: !u.access.suspended },
                          '确认' +
                            (u.access.suspended ? '恢复' : '暂停') +
                            u.email +
                            ' 的订阅？',
                        )
                      "
                    ></button
                    ><span v-else>—</span>
                  </td>
                  <td
                    :title="seen ? date(seen) : '暂无活动记录'"
                    :class="{ ok: recent }"
                  >
                    {{ recent ? "近期活跃" : seen ? "未活跃" : "—" }}
                  </td>
                  <td>
                    <strong>{{ u.email }}</strong
                    ><small
                      ><b
                        :class="
                          state === '正常'
                            ? 'ok'
                            : state === '无订阅'
                              ? ''
                              : 'bad'
                        "
                        >{{ state }}</b
                      >
                      · {{ u.verified ? "已验证" : "未验证" }} ·
                      {{
                        u.role === "ADMIN"
                          ? "超级管理员"
                          : u.role === "SUPPORT"
                            ? "客服管理员"
                            : "用户"
                      }}</small
                    >
                  </td>
                  <template v-if="u.access"
                    ><td>
                      {{ u.access.title
                      }}<small>等级 {{ u.access.tier }}</small>
                    </td>
                    <td>
                      {{ gb(u.access.used) }} / {{ gb(u.access.quota)
                      }}<progress
                        :value="percent"
                        max="100"
                        :class="{ low }"
                      ></progress>
                    </td>
                    <td>
                      <b :class="!remaining ? 'bad' : low ? 'warn' : 'ok'">{{
                        gb(String(remaining))
                      }}</b>
                    </td>
                    <td>
                      <b :class="days <= 0 ? 'bad' : soon ? 'warn' : 'ok'">{{
                        days <= 0 ? "已到期" : days + " 天后"
                      }}</b
                      ><small>{{ date(u.access.until) }}</small>
                    </td></template
                  >
                  <template v-else><td v-for="n in 4" :key="n">—</td></template>
                </tr>
                <tr v-if="expanded === u.id">
                  <td colspan="9">
                    <small
                      >{{ u.id }} · 注册 {{ date(u.joined) }} · 最近活跃
                      {{ seen ? date(seen) : "暂无记录" }}</small
                    >
                    <div v-if="u.role === 'MEMBER' && !u.banned && !u.access && !u.trialUsedAt" class="actions trial">
                      <label>试用时长（小时）<input type="number" min="1" max="168" v-model.number="trialHours" /></label>
                      <label>流量（GiB）<input type="number" min="1" max="20" v-model.number="trialGib" /></label>
                      <span>L1 · 1 台设备</span>
                      <button :disabled="p.busy" @click="startTrial(u)">一键开通试用</button>
                    </div>
                    <div class="actions">
                      <button
                        v-if="u.role !== 'ADMIN' && u.verified && !u.banned"
                        @click="
                          action(
                            'staff',
                            {
                              id: u.id,
                              role: u.role === 'SUPPORT' ? 'MEMBER' : 'SUPPORT',
                            },
                            '变更客服权限会使该账号退出。客服可查看和回复全部工单，确认继续？',
                          )
                        "
                      >
                        {{
                          u.role === "SUPPORT"
                            ? "移除客服权限"
                            : "设为客服管理员"
                        }}
                      </button>
                      <button
                        v-if="u.role === 'MEMBER'"
                        @click="
                          action(
                            'ban',
                            { id: u.id, banned: !u.banned },
                            '确认变更账号状态并撤销会话？',
                          )
                        "
                      >
                        {{ u.banned ? "解封" : "封禁" }}</button><button
                        @click="grant(u.id)"
                      >
                        调整套餐
                      </button><button v-if="u.access?.devices?.length" @click="showQr(u)">订阅二维码</button>
                      <template v-if="u.access"
                        ><button
                          @click="
                            action(
                              'rotate',
                              { id: u.id },
                              '所有设备密钥将失效，确认？',
                            )
                          "
                        >
                          重置订阅
                        </button></template
                      >
                    </div>
                  </td>
                </tr>
              </template>
              <tr v-if="!visibleRows.length">
                <td colspan="9">本页没有符合条件的用户</td>
              </tr>
            </tbody>
          </table>
        </div>
        <footer>
          近期活跃指刷新前 3 分钟内有未暂停的设备上报。开关仅控制订阅暂停状态。
        </footer>
      </section>
      <template v-if="[2, 6, 7].includes(i)">
        <button class="btn" v-if="i === 2" @click="create">＋ 新增套餐</button>
        <ProtocolManager
          v-if="i === 6 && !edit"
          :nodes="a.nodes"
          @update="Object.assign(a, $event)"
        />
        <NodeInstaller
          v-if="i === 6 && !edit"
          :invites="a.invites"
          @manual="create"
          @update="Object.assign(a, $event)"
        />
        <p v-if="i === 7" class="quiet">
          服务器密钥 · NOWPayments {{ a.ready.usdt ? "已配置" : "未配置" }} /
          Stripe
          {{
            a.ready.stripe ? "已配置" : "未配置"
          }}。只在服务器环境变量中维护密钥。
        </p>
        <form
          v-if="edit"
          class="box"
          @submit.prevent="
            action(i === 7 ? 'settings' : i === 2 ? 'plan' : 'node', edit)
          "
        >
          <div class="grid sm:grid-cols-2 gap-x-5">
            <template v-for="f in fields" :key="f">
              <OlvuRegionField
                v-if="i === 6 && f === 'name'"
                v-model="edit.name" />
              <label v-else>
                <input
                  v-if="typeof edit[f] === 'boolean'"
                  type="checkbox"
                  v-model="edit[f]"
                />{{ labels[f] }}
                <input
                  v-if="
                    [
                      'monthly',
                      'quarterly',
                      'yearly',
                      'slots',
                      'gib',
                      'tier',
                      'port',
                      'usdFen',
                    ].includes(f)
                  "
                  v-model.number="edit[f]"
                  type="number"
                  min="1"
                  required
                />
                <input
                  v-else-if="typeof edit[f] !== 'boolean'"
                  v-model="edit[f]"
                  :required="
                    !['support', 'summary', 'banner', 'logo'].includes(f)
                  "
                /> </label
            ></template>
          </div>
          <div class="actions">
            <button class="btn" :disabled="p.busy">保存</button
            ><button type="button" v-if="i !== 7" @click="edit = null">
              取消
            </button>
          </div>
        </form>
        <div
          class="row"
          v-for="v in i === 2 ? a.plans : i === 6 ? a.nodes : []"
          :key="v.id"
        >
          <div>
            <b>{{ v.title || v.name }}</b> ·
            {{
              !v.live
                ? "已停用"
                : i === 2
                  ? "已启用"
                  : v.online
                    ? "在线"
                    : v.seen
                      ? "离线"
                      : "等待首次同步"
            }}
            · L{{ v.tier
            }}<small>{{
              i === 2
                ? money(v.monthly) + " / 月 · " + v.gib + " GiB"
                : v.host +
                  ":" +
                  v.port +
                  " · 最近同步 " +
                  date(v.seen) +
                  (v.cores
                    ? " · 1 分钟负载 " + v.load1 + " / " + v.cores + " 核"
                    : " · 暂无负载数据")
            }}</small>
            <small v-if="i === 6"
              >Agent {{ v.agentVersion || "—" }} · 近期握手
              {{ v.online ? v.activePeers : "—" }} 台 · 累计上报
              {{ (Number(v.totalBytes) / 1073741824).toFixed(3) }} GiB</small
            >
            <small v-if="i === 6 && v.online"
              >CPU {{ v.cpuPct ?? "—" }}% · 内存 {{ v.memoryPct ?? "—" }}% ·
              磁盘 {{ v.diskPct ?? "—" }}%</small
            >
          </div>
          <div class="actions">
            <button @click="startEdit(v)">编辑</button
            ><button
              v-if="i === 6"
              @click="
                action('node-key', { id: v.id }, '旧节点密钥将失效，确认？')
              "
            >
              轮换密钥</button
            ><button
              class="danger"
              @click="
                action(
                  i === 2 ? 'archive' : 'delete-node',
                  { id: v.id },
                  '确认移除？',
                )
              "
            >
              移除
            </button>
          </div>
        </div>
      </template>
      <template v-if="i === 3"
        ><div class="row" v-for="o in a.orders" :key="o.id">
          <div>
            {{ o.member.email }} · {{ o.title }} · {{ money(o.totalFen) }} ·
            {{ o.epayId ? "EPay · " : "" }}{{ status(o.channel) }} ·
            {{ status(o.state)
            }}<small
              >{{ o.id }} / {{ date(o.created) }} /
              {{ o.receipt?.transactionId }}</small
            >
          </div>
          <button
            v-if="o.state === 'PENDING'"
            @click="action('cancel', { id: o.id }, '确认取消订单？')"
          >
            取消</button
          ><button
            v-if="['PAID', 'REVIEW'].includes(o.state)"
            @click="transfer('refund', o.id)"
          >
            登记已退款
          </button><button
            v-if="!['PAID', 'REVIEW'].includes(o.state)"
            class="danger"
            @click="action('delete-order', { id: o.id }, '确认删除该订单？不可恢复')"
          >
            删除
          </button>
        </div></template
      >
      <template v-if="i === 4"
        ><p class="quiet">固定一级 30% · 结算等待 7 天</p>
        <div class="row" v-for="r in a.rewards" :key="r.saleId">
          <span
            >{{ r.owner.email }}<small>{{ r.saleId }}</small></span
          >{{ money(r.fen) }} ·
          {{ r.reversed ? "已冲销" : date(r.availableAt) }}
        </div></template
      >
      <template v-if="i === 5"
        ><div class="box" v-for="w in a.payouts" :key="w.id">
          {{ w.member.email }} · {{ money(w.fen) }} · {{ status(w.state) }}
          <p class="quiet">
            {{ w.id }} · {{ date(w.created) }} {{ w.reference }}
          </p>
          <div class="actions">
            <button
              v-if="w.state === 'REQUESTED'"
              @click="
                action('payout', { id: w.id, state: 'APPROVED' }, '审核通过？')
              "
            >
              通过</button
            ><template v-if="w.state === 'APPROVED'"
              ><button @click="action('reveal', { id: w.id })">
                查看收款信息</button
              ><button @click="transfer('payout', w.id)">
                登记已打款
              </button></template
            ><button
              class="danger"
              v-if="['REQUESTED', 'APPROVED'].includes(w.state)"
              @click="
                action(
                  'payout',
                  { id: w.id, state: 'REJECTED' },
                  '确认拒绝并解冻？',
                )
              "
            >
              拒绝
            </button>
          </div>
        </div></template
      >
      <template v-if="i === 8"
        ><button class="danger" @click="action('clear-logs', {}, '确认清空全部操作日志？不可恢复')">清空全部日志</button
        ><div class="row" v-for="l in a.logs" :key="l.id">
          <span
            >{{ l.actor?.email || "系统" }} · {{ l.action
            }}<small>{{ l.target }}</small></span
          >{{ date(l.at)
          }}<button class="danger" @click="action('delete-log', { id: l.id })">删除</button>
        </div></template
      >
      <div class="actions" v-if="[1, 3, 4, 5, 8].includes(i)">
        <button :disabled="page === 1" @click="go(i, page - 1)">←</button
        >{{ page }}<button @click="go(i, page + 1)">→</button>
      </div>
      <div v-if="qrUser" style="position:fixed;inset:0;background:rgba(0,0,0,.55);display:flex;align-items:center;justify-content:center;z-index:50" @click.self="qrUser=null">
        <div class="box" style="max-width:420px;width:92%;text-align:center">
          <div style="display:flex;justify-content:space-between;align-items:center"><b>{{ qrUser.email }} — 订阅信息</b><button @click="qrUser=null">✕</button></div>
          <img v-if="qrImg" :src="qrImg" style="width:320px;max-width:100%;margin:16px auto" />
          <div v-for="d in qrUser.access.devices" :key="d.id" style="text-align:left;margin-top:10px">
            <small>{{ d.name }}{{ d.paused?' · 已暂停':'' }}</small>
            <div style="display:flex;gap:8px"><input :value="d.link" readonly style="flex:1;font-size:12px" /><button class="btn small" @click="p.copy(d.link)">复制</button></div>
          </div>
          <p class="quiet" style="margin-top:10px">订阅链接含密钥，不要外发</p>
        </div>
      </div>
    </section>
  </main>
  <main class="wrap py-16" v-else>正在验证管理权限…</main>
</template>

<style scoped>
.members {
  --bg: #fff;
  --head: #f4f7fc;
  --line: #e3e8f1;
  --muted: #607087;
  --blue: #235acd;
  --green: #087952;
  --orange: #a45500;
  --red: #ba3044;
  background: var(--bg);
  color: #192942;
  border: 1px solid var(--line);
  border-radius: 14px;
  overflow: hidden;
  font-size: 13px;
}
.members.night {
  --bg: #22242a;
  --head: #2e3037;
  --line: #393d47;
  --muted: #adb7ca;
  --blue: #84b7ff;
  --green: #8fdc9f;
  --orange: #ffc56a;
  --red: #ff9191;
  color: #f3f6fd;
  color-scheme: dark;
}
.controls {
  display: flex;
  align-items: center;
  gap: 10px 16px;
  flex-wrap: wrap;
  padding: 12px 16px;
  border-bottom: 1px solid var(--line);
}
.members button,
.members select {
  width: auto;
  background: var(--bg);
  border: 1px solid var(--line);
  border-radius: 6px;
  color: var(--blue);
  padding: 5px 9px;
  font-size: 13px;
  cursor: pointer;
}
.members button:hover:enabled {
  border-color: var(--blue);
}
.members button:disabled {
  opacity: 0.5;
  cursor: default;
}
.theme {
  margin-left: auto;
}
.scroll {
  overflow: auto;
}
.members table {
  width: 100%;
  white-space: nowrap;
  border-collapse: collapse;
  font-size: 12px;
  color: inherit;
}
.members th,
.members td {
  padding: 10px 9px;
  text-align: left;
  border-bottom: 1px solid var(--line);
}
.members th,
.members tr:hover {
  background: var(--head);
}
.members input {
  width: 15px;
  height: 15px;
  padding: 0;
  vertical-align: middle;
  accent-color: #246bdf;
}
.members small {
  display: block;
  color: var(--muted);
  font-size: 11px;
  margin-top: 4px;
}
.members footer {
  padding: 12px 16px;
  color: var(--muted);
  font-size: 12px;
}
.members button.toggle {
  display: block;
  width: 34px;
  height: 20px;
  border: 0;
  border-radius: 12px;
  padding: 3px;
  background: #777f90;
}
.toggle:after {
  content: "";
  display: block;
  border-radius: 50%;
  background: white;
  width: 14px;
  height: 14px;
}
.members button.toggle[aria-checked="true"] {
  background: #246bdf;
}
.toggle[aria-checked="true"]:after {
  transform: translateX(14px);
}
.members progress {
  display: block;
  width: 100%;
  height: 6px;
  accent-color: #377cf3;
  margin-top: 5px;
}
.members progress.low {
  accent-color: var(--orange);
}
.ok {
  color: var(--green);
}
.bad {
  color: var(--red);
}
.warn {
  color: var(--orange);
}
.members .actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  margin-top: 10px;
}
.members .trial { align-items: center; }
.members .trial input { width: 76px; height: 32px; padding: 4px 6px; border: 1px solid var(--line); border-radius: 6px; color: inherit; background: var(--bg); }
.members .trial button { color: white; background: #245adb; }
</style>
