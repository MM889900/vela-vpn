<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const p = usePortal(), data = ref<any>(), error = ref(""), chain = ref("usdt.trc20"), address = ref(""), existing = ref(false), credentials = reactive({ username: "", password: "", secure: "" });
const provider = ref("trongrid"), providerKey = ref("");
const networks = [{ id: "usdt.trc20", name: "TRC20 (TRON)" }, { id: "usdt.bep20", name: "BEP20 (BSC)" }];
async function load() {
  try { data.value = await p.api("admin/bepusdt-status"); error.value = ""; }
  catch { error.value = "USDT 网关未连接，请检查内部服务或稍后刷新"; }
}
function act(op: string, body: any) {
  p.run(async () => {
    await p.api("admin/bepusdt-" + op, body);
    if (op === "wallet-add") address.value = "";
    if (op === "setup") credentials.password = "";
    if (op === "provider-key") providerKey.value = "";
    p.tell("USDT 配置已保存");
    await load();
  });
}
const active = (c: string) => data.value?.profiles.some((v: any) => v.kind === c && v.live);
onMounted(load);
</script>
<template>
  <section class="box space-y-4">
    <div class="flex flex-wrap justify-between gap-2"><h3>USDT 内置收款 · BEpusdt v1.24.4</h3><button class="btn small" @click="load">刷新</button></div>
    <p class="quiet">与 X 节点同版的开源收款网关。仅保存收款地址，无需钱包私钥；后台订单确认后自动开通套餐。默认关闭。</p>
    <p v-if="error" class="quiet">{{ error }}</p>
    <template v-if="data">
      <p v-if="!data.available" class="quiet">内部 BEpusdt 服务尚未开启。</p>
      <template v-else-if="!data.configured">
        <button class="btn" @click="act('setup', {})" :disabled="p.busy">初始化内部网关</button>
        <button class="btn subtle" @click="existing = !existing">已有网关凭据</button>
        <form v-if="existing" class="space-y-2" @submit.prevent="act('setup', credentials)">
          <label>管理员账号<input required v-model="credentials.username" /></label>
          <label>管理员密码<input required type="password" autocomplete="new-password" v-model="credentials.password" /></label>
          <label>安全入口<input required placeholder="/abc123" v-model="credentials.secure" /></label>
          <button class="btn" :disabled="p.busy">连接已有网关</button>
        </form>
      </template>
      <template v-else>
        <div class="row"><span>USDT/CNY 汇率：{{ data.rate || "尚未同步" }} <small>{{ data.rateUpdated }}</small></span><button :disabled="p.busy" @click="act('sync-rate', {})">同步汇率</button></div>
        <div v-for="n in networks" :key="n.id" class="row"><b>{{ n.name }} · {{ active(n.id) ? "已启用" : "已停用" }}</b><button :disabled="p.busy" @click="act('method', {chain:n.id,live:!active(n.id)})">{{ active(n.id) ? "停用" : "启用" }}</button></div>
        <details class="space-y-2"><summary>可选：链上查询与汇率 API 密钥</summary><form @submit.prevent="act('provider-key', {provider,key:providerKey})"><label>服务<select v-model="provider"><option value="trongrid">TronGrid</option><option value="coingecko">CoinGecko</option></select></label><label>API 密钥<input required type="password" autocomplete="new-password" v-model="providerKey" /></label><button class="btn" :disabled="p.busy">保存密钥</button></form></details>
        <h4>收款地址</h4>
        <form class="space-y-2" @submit.prevent="act('wallet-add', {chain,address})">
          <label>网络<select v-model="chain"><option v-for="n in networks" :key="n.id" :value="n.id">{{ n.name }}</option></select></label>
          <label>收款地址<input required v-model.trim="address" /></label><button class="btn" :disabled="p.busy">添加地址</button>
        </form>
        <div v-for="w in data.wallets" :key="w.id" class="row"><span class="break-all">{{ w.trade_type }} · {{ w.address }} · {{ w.status === 1 ? "启用" : "停用" }}</span><button :disabled="p.busy" @click="act('wallet-toggle', {id:w.id,live:w.status!==1})">{{ w.status === 1 ? '停用' : '启用' }}</button></div>
        <h4>最近网关订单</h4>
        <p v-if="!data.orders.length" class="quiet">暂无订单</p>
        <div v-for="o in data.orders" :key="o.id" class="row"><div class="break-all"><b>{{ o.amount }} USDT · {{ o.trade_type }}</b><small>订单 {{ o.order_id }} · {{ ({1:"待付款",2:"已确认",3:"已过期",4:"已取消",5:"确认中",6:"失败"} as any)[o.status] }}</small><small v-if="o.ref_hash">交易 {{ o.ref_hash }}</small></div><button v-if="o.status === 2" :disabled="p.busy" @click="act('retry', {id:o.id})">重发确认通知</button></div>
      </template>
    </template>
  </section>
</template>
