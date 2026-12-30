<script setup lang="ts">
import { usePortal, money } from "~/stores/portal";
defineProps<{ tab: number }>();
const p = usePortal(),
  data = ref<any>(),
  form = ref<any>(),
  mail = ref<any>();
async function load() {
  const v = await p.api("admin/operations");
  data.value = v;
  mail.value = {
    ...(v.smtp || {
      host: "",
      username: "",
      sender: "",
      port: 465,
      live: true,
    }),
    password: "",
  };
}
function edit(c?: any) {
  form.value = {
    ...(c || {
      label: "支付宝",
      gateway: "",
      pid: "",
      kind: "alipay",
      rank: 10,
      live: false,
      bps: 0,
      fixedFen: 0,
    }),
    key: "",
  };
}
function save(path: string, body: any) {
  if (
    path === "epay-remove" &&
    !confirm("停用并归档此渠道？历史订单仍可验签。")
  )
    return;
  p.run(async () => {
    await p.api("admin/" + path, body);
    form.value = null;
    mail.value.password = "";
    p.tell(
      path === "mail-test" ? "SMTP 已接受邮件，请检查管理员邮箱" : "配置已保存",
    );
    await load();
  });
}
onMounted(() => p.init(load));
</script>
<template>
  <div v-if="data" class="space-y-4">
    <template v-if="tab === 10">
      <BepusdtAdmin />
      <div class="box">
        <p class="kicker">EPAY · 支付通知</p>
        <div class="flex items-center justify-between flex-wrap gap-3 mt-2">
          <strong class="break-all">{{ data.notify }}</strong
          ><button class="btn small" @click="p.copy(data.notify)">
            复制地址
          </button>
        </div>
        <p class="quiet mt-3">
          经典 MD5 协议 · 商户后台请配置 HTTPS 通知地址。渠道独立启用，不受
          Stripe 开关影响。
        </p>
      </div>
      <button v-if="!form" class="btn" @click="edit()">
        ＋ 新增易支付渠道
      </button>
      <form
        v-else
        class="box space-y-4"
        @submit.prevent="save('epay-save', form)"
      >
        <h3>{{ form.id ? "编辑渠道" : "新增渠道" }}</h3>
        <div class="grid sm:grid-cols-2 gap-x-5">
          <label
            >显示名称<input required v-model.trim="form.label" maxlength="48"
          /></label>
          <label
            >支付类型<select v-model="form.kind">
              <option value="alipay">支付宝 · alipay</option>
              <option value="wxpay">微信 · wxpay</option>
            </select></label
          >
          <label
            >支付网关<input
              required
              type="url"
              placeholder="https://pay.example.com/submit.php"
              v-model.trim="form.gateway"
          /></label>
          <label
            >商户 PID<input required pattern="[0-9]+" v-model.trim="form.pid"
          /></label>
          <label
            >通信密钥<input
              autocomplete="new-password"
              type="password"
              :required="!form.id"
              :placeholder="form.id ? '留空保留原密钥' : '请输入独立商户密钥'"
              v-model="form.key"
          /></label>
          <label
            >排序（小值靠前）<input
              type="number"
              min="0"
              max="999"
              required
              v-model.number="form.rank"
          /></label>
          <label
            >加收比例（基点，100 = 1%）<input
              type="number"
              required
              min="0"
              max="10000"
              v-model.number="form.bps"
          /></label>
          <label
            >固定加收（分）<input
              type="number"
              required
              min="0"
              max="1000000"
              v-model.number="form.fixedFen"
          /></label>
        </div>
        <label><input type="checkbox" v-model="form.live" /> 允许下单</label>
        <div class="actions">
          <button :disabled="p.busy" class="btn">保存渠道</button
          ><button type="button" @click="form = null">取消</button>
        </div>
      </form>
      <div class="row" v-for="c in data.channels" :key="c.id">
        <div class="min-w-0 break-all">
          <b>{{ c.label }} · {{ c.live ? "已启用" : "已停用" }}</b>
          <small
            >{{ c.kind }} · {{ c.bps / 100 }}% + {{ money(c.fixedFen) }} · PID
            {{ c.pid }}</small
          >
          <small>{{ c.gateway }}</small>
        </div>
        <div class="actions">
          <button @click="edit(c)">编辑</button>
          <button @click="save('epay-save', { ...c, live: !c.live })">
            {{ c.live ? "停用" : "启用" }}
          </button>
          <button class="danger" @click="save('epay-remove', { id: c.id })">
            归档
          </button>
        </div>
      </div>
    </template>
    <template v-if="tab === 11">
      <form class="box space-y-4" @submit.prevent="save('mail-save', mail)">
        <h3>SMTP 发信账户</h3>
        <p class="quiet">
          用于注册验证和找回密码。保存后覆盖环境变量，停用时停止发信。
        </p>
        <div class="grid sm:grid-cols-2 gap-x-5">
          <label
            >邮件服务器<input
              v-model.trim="mail.host"
              required
              placeholder="smtp.example.com"
          /></label>
          <label
            >TLS 端口<select v-model.number="mail.port">
              <option :value="465">465 · TLS</option>
              <option :value="587">587 · STARTTLS</option>
            </select></label
          >
          <label>登录账号<input required v-model.trim="mail.username" /></label>
          <label
            >发件邮箱<input required type="email" v-model.trim="mail.sender"
          /></label>
          <label
            >授权码<input
              type="password"
              autocomplete="new-password"
              :required="!data.smtp"
              placeholder="留空保留原授权码"
              v-model="mail.password"
          /></label>
        </div>
        <label
          ><input type="checkbox" v-model="mail.live" /> 开启邮件发送</label
        >
        <div class="actions">
          <button class="btn" :disabled="p.busy">保存邮件设置</button>
          <button
            type="button"
            :disabled="p.busy || data.smtp?.live === false"
            @click="save('mail-test', {})"
          >
            用已保存配置发给管理员
          </button>
        </div>
      </form>
    </template>
    <template v-if="tab === 12">
      <div class="grid gap-4 sm:grid-cols-3">
        <article
          class="box"
          v-for="v in [
            ['今日', data.today],
            ['本月', data.month],
            ['累计', data.total],
          ]"
          :key="v[0]"
        >
          <p class="quiet">{{ v[0] }}已结算</p>
          <h3 class="my-3">{{ money(v[1].amount) }}</h3>
          <small>{{ v[1].count }} 笔 · 含加收 {{ money(v[1].fees) }}</small>
        </article>
      </div>
      <div
        v-for="r in [
          ['有效佣金', money(data.commission)],
          ['已打款提现', money(data.withdrawn)],
          ['扣佣后收款', money(data.total.amount - data.commission)],
          ['待复核订单', data.review + ' 笔'],
        ]"
        :key="r[0]"
        class="row"
      >
        <span>{{ r[0] }}</span
        ><b>{{ r[1] }}</b>
      </div>
      <p class="quiet">
        按北京时间付款日统计当前已支付订单，排除已退款和待复核。加收费用指向买家收取的费用。扣佣后金额未扣支付商成本及服务器开销。提现不重复扣减。
      </p>
    </template>
  </div>
</template>
