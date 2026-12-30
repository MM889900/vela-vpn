<script setup lang="ts">
import QRCode from "qrcode";
const route = useRoute();
const id = String(route.query.id || "");
const { data: order, refresh } = await useFetch<any>("/api/checkout", { query: { id }, server: false, lazy: true });
const qr = ref(""); const now = ref(Date.now());
watchEffect(async () => { if (order.value?.payUrl) qr.value = await QRCode.toDataURL(order.value.payUrl, { width: 208, margin: 2 }); });
onMounted(() => { setInterval(() => { now.value = Date.now(); }, 1000); setInterval(() => { if (order.value?.state === "PENDING") refresh(); }, 8000); });
const seconds = computed(() => order.value ? Math.max(0, Math.ceil((new Date(order.value.deadline).getTime() - now.value) / 1000)) : 0);
const countdown = computed(() => String(Math.floor(seconds.value / 60)).padStart(2, "0") + ":" + String(seconds.value % 60).padStart(2, "0"));
const copy = (t: string) => navigator.clipboard.writeText(t);
</script>
<template>
<main class="page" v-if="order">
  <section class="card">
    <p class="kicker">OLVU · SECURE CHECKOUT</p><h1>USDT 收银台</h1>
    <div class="summary"><span>{{ order.title }} · {{ order.months }} 个月</span><b>¥{{ (order.totalFen/100).toFixed(2) }}</b></div>
    <template v-if="order.state==='PENDING' && seconds>0">
      <div class="amount"><span>实际应到账金额</span><div class="value"><img src="/checkout-icons/USDT.svg" width="34"/><strong>{{ order.cryptoAmount }} <small>USDT</small></strong></div><button @click="copy(String(order.cryptoAmount))">复制金额 ⧉</button></div>
      <div class="network"><img src="/checkout-icons/bsc.svg" width="25"/><b>BEP20 (BSC)</b><span>仅限此网络</span></div>
      <div class="countdown"><span>剩余付款时间</span><strong>{{ countdown }}</strong></div>
      <div class="qr"><img v-if="qr" :src="qr" width="208"/><p>扫描二维码或复制下方地址</p></div>
      <div class="address"><label>收款地址</label><code>{{ order.payUrl }}</code><button @click="copy(order.payUrl)">复制收款地址 ⧉</button></div>
      <aside class="warning"><strong>⚠ 手续费与到账金额</strong><p>实际到账金额必须与订单金额完全一致。网络手续费由付款人另外承担，请勿从订单金额中扣除手续费。</p></aside>
    </template>
    <div v-else class="state"><strong>{{ order.state==='PAID' ? '支付成功，套餐已自动开通' : '付款时间已结束' }}</strong></div>
    <button class="refresh" @click="refresh()">刷新支付状态</button>
  </section>
</main>
<p v-else style="text-align:center;padding:40px">收银台加载中…</p>
</template>
<style scoped>
.page{min-height:100dvh;background:#eef2f8;padding:12px;box-sizing:border-box;font-family:system-ui}.card{max-width:480px;margin:auto;background:#fff;border:1px solid #dce3ef;border-radius:22px;padding:20px;color:#16243f}.kicker{font-size:10px;font-weight:700;letter-spacing:1.5px;color:#315acc;margin:0}h1{font-size:22px;margin:3px 0 0}.summary,.network,.countdown{display:flex;justify-content:space-between;align-items:center;gap:12px}.summary{margin:16px 0 12px;color:#52617a}.amount{text-align:center;border:1px solid #dce6ff;background:#f4f7ff;padding:17px 10px;border-radius:16px}.value{display:flex;justify-content:center;align-items:center;gap:9px;margin:6px 0 10px}.value strong{font-size:38px}button{border:1px solid #cad6f5;background:#fff;border-radius:10px;padding:8px 15px;font-weight:700;color:#234bb8}.network{justify-content:flex-start;margin:14px 0 8px}.network span{margin-left:auto;color:#8a4b15;background:#fff2d8;padding:4px 8px;border-radius:6px;font-size:12px}.countdown{background:#f1f5fa;border-radius:9px;padding:8px 12px}.qr{text-align:center;margin:12px 0}.qr img{width:174px;height:174px}.address{background:#f5f7fb;border-radius:10px;padding:12px;display:grid;gap:8px}.address code{overflow-wrap:anywhere;font-size:13px}.address button{justify-self:start}.warning{margin:12px 0;color:#794414;background:#fff6df;border:1px solid #f6d99b;border-radius:12px;padding:11px 12px;font-size:13px}.refresh{width:100%;background:#234bb8;color:#fff;padding:13px}.state{text-align:center;padding:44px 15px;background:#f4f7ff;border-radius:14px;margin:16px 0}
</style>
