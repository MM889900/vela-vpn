<script setup lang="ts">
import { usePortal, date, money, status, gb } from "~/stores/portal";
const p = usePortal(),
  a = ref<any>(),
  page = ref(1),
  q = ref(""),
  i = ref(0),
  edit = ref<any>(),
  sensitive = ref("");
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
</script>
<template>
  <main class="wrap dashboard" v-if="a">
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
        <input v-model="q" placeholder="搜索邮箱或订单号" /><button
          class="btn small shrink-0"
        >
          查找
        </button>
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
            待处理工单 <b>{{ a.stats.openTickets }}</b
            >　→
          </button>
          <button class="box text-left" @click="go(5)">
            待审核提现 <b>{{ a.stats.pendingPayouts }}</b
            >　→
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
      <template v-if="i === 1"
        ><article v-for="u in a.users" :key="u.id" class="box">
          <b>{{ u.email }}</b> ·
          {{
            u.role === "ADMIN"
              ? "超级管理员"
              : u.role === "SUPPORT"
                ? "客服管理员"
                : "用户"
          }}
          ·
          {{ u.banned ? "已封禁" : u.verified ? "已验证" : "未验证" }}
          <p class="quiet">{{ u.id }} / {{ date(u.joined) }}</p>
          <p v-if="u.access">
            {{ u.access.title }} · {{ gb(u.access.used) }} /
            {{ gb(u.access.quota) }} · {{ date(u.access.until) }} 到期
          </p>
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
              {{ u.role === "SUPPORT" ? "移除客服权限" : "设为客服管理员" }}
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
              {{ u.banned ? "解封" : "封禁" }}</button
            ><button @click="grant(u.id)">调整套餐</button>
            <template v-if="u.access"
              ><button
                @click="
                  action('rotate', { id: u.id }, '所有设备密钥将失效，确认？')
                "
              >
                重置订阅</button
              ><button
                @click="
                  action('suspend', {
                    id: u.id,
                    suspended: !u.access.suspended,
                  })
                "
              >
                {{ u.access.suspended ? "恢复" : "暂停" }}
              </button></template
            >
          </div>
        </article></template
      >
      <template v-if="[2, 6, 7].includes(i)">
        <button class="btn" v-if="i === 2" @click="create">＋ 新增套餐</button>
        <ProtocolManager v-if="i === 6 && !edit" :nodes="a.nodes" @update="Object.assign(a, $event)" />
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
              <OlvuRegionField v-if="i===6 && f==='name'" v-model="edit.name" />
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
              />
            </label></template>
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
        ><div class="row" v-for="l in a.logs" :key="l.id">
          <span
            >{{ l.actor?.email || "系统" }} · {{ l.action
            }}<small>{{ l.target }}</small></span
          >{{ date(l.at) }}
        </div></template
      >
      <div class="actions" v-if="[1, 3, 4, 5, 8].includes(i)">
        <button :disabled="page === 1" @click="go(i, page - 1)">←</button
        >{{ page }}<button @click="go(i, page + 1)">→</button>
      </div>
    </section>
  </main>
  <main class="wrap py-16" v-else>正在验证管理权限…</main>
</template>
