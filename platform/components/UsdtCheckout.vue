<script setup lang="ts">
import { usePortal, date, money, status } from "~/stores/portal";
const props = defineProps<{ order: any; qr: string; refreshing?: boolean }>();
const emit = defineEmits<{ close: []; refresh: [silent: boolean] }>();
const p = usePortal(), panel = ref<HTMLDialogElement>(), now = ref(Date.now());
const bep = computed(() => String(props.order.remoteId || "").startsWith("be:usdt.bep20:"));
const network = computed(() => bep.value ? "BEP20 (BSC)" : "TRC20 (TRON)");
const seconds = computed(() => Math.max(0, Math.ceil((new Date(props.order.deadline).getTime() - now.value) / 1000)) || 0);
const countdown = computed(() => String(Math.floor(seconds.value / 60)).padStart(2, "0") + ":" + String(seconds.value % 60).padStart(2, "0"));
const canPay = computed(() => props.order.state === "PENDING" && seconds.value > 0 && !!props.order.payUrl && Number(props.order.cryptoAmount) > 0);
let timer: ReturnType<typeof setInterval> | undefined;
let poll: ReturnType<typeof setInterval> | undefined;
onMounted(() => {
  panel.value?.showModal();
  timer = setInterval(() => { now.value = Date.now(); }, 1000);
  poll = setInterval(() => {
    if (!document.hidden && props.order.state === "PENDING") emit("refresh", true);
  }, 8000);
});
onBeforeUnmount(() => { clearInterval(timer); clearInterval(poll); });
function close() { panel.value?.close(); emit("close"); }
</script>
<template>
  <dialog ref="panel" class="usdt-checkout" @cancel.prevent="close" aria-labelledby="usdt-checkout-title">
    <header class="cash-header">
      <div><p class="cash-kicker">OLVU · SECURE CHECKOUT</p><h2 id="usdt-checkout-title">{{ p.t("USDT 收银台", "USDT checkout") }}</h2></div>
      <button type="button" class="cash-close" :aria-label="p.t('关闭收银台（订单保留）','Close (keep order)')" @click="close">×</button>
    </header>
    <div class="cash-summary"><span>{{ order.title }} · {{ order.months }} {{ p.t("个月", "months") }}</span><b>{{ money(order.totalFen) }}</b></div>
    <template v-if="canPay">
      <div class="cash-amount">
        <span>{{ p.t("实际应到账金额","Exact amount to receive") }}</span>
        <div class="cash-value"><img src="/checkout-icons/USDT.svg" alt="" width="34" height="34"/><strong>{{ order.cryptoAmount }} <small>USDT</small></strong></div>
        <button type="button" class="cash-copy" @click="p.copy(String(order.cryptoAmount))">{{ p.t("复制金额","Copy amount") }} ⧉</button>
      </div>
      <div class="cash-network"><img :src="bep ? '/checkout-icons/bsc.svg' : '/checkout-icons/tron.svg'" alt="" width="25" height="25"/><b>{{ network }}</b><span>{{ p.t("仅限此网络","Only this network") }}</span></div>
      <div class="cash-countdown" :class="{urgent:seconds<120}"><span>{{ p.t("剩余付款时间","Time remaining") }}</span><strong>{{ countdown }}</strong></div>
      <div class="cash-qr"><img v-if="qr" :src="qr" alt="USDT receiving QR code" width="208" height="208" /><span v-else>{{ p.t("正在生成二维码…","Generating QR…") }}</span><p>{{ p.t("扫描二维码或复制下方地址","Scan or copy the address below") }}</p></div>
      <div class="cash-address"><label>{{ p.t("收款地址","Receiving address") }}</label><code>{{ order.payUrl }}</code><button type="button" class="cash-copy" @click="p.copy(String(order.payUrl))">{{ p.t("复制收款地址","Copy address") }} ⧉</button></div>
      <aside class="cash-warning"><strong>⚠ {{ p.t("手续费与到账金额","Fees and exact receipt") }}</strong><p>{{ p.t("实际到账金额必须与订单金额完全一致。网络手续费由付款人另外承担，请勿从订单金额中扣除手续费。","The amount received must exactly match the order. Pay network or withdrawal fees separately; do not deduct them from the order amount.") }}</p><p v-if="bep">{{ p.t("使用币安等交易所提现时，请核对最终到账金额，而不是仅核对提现输入金额。","When withdrawing from Binance or another exchange, verify the final amount received, not just the amount entered.") }}</p></aside>
      <p class="cash-muted">{{ p.t("付款截止","Pay before") }} {{ date(order.deadline) }}</p>
    </template>
    <div v-else class="cash-state" role="status">
      <strong>{{ order.state === "PENDING" ? p.t("付款时间已结束","Payment window ended") : status(order.state) }}</strong>
      <p v-if="order.state === 'PAID'">{{ p.t("支付成功，套餐已自动开通。","Payment confirmed. Your plan is active.") }}</p>
      <p v-else-if="order.state === 'REVIEW'">{{ p.t("订单需人工复核，请勿重复付款。","Order requires review. Do not pay again.") }}</p>
      <p v-else>{{ p.t("请勿继续向此订单转账，若已转账请联系客服核对。","Do not transfer to this order again. Contact support if a transfer was already made.") }}</p>
    </div>
    <footer class="cash-footer">
      <button type="button" class="btn" :disabled="refreshing" @click="emit('refresh',false)">{{ refreshing ? p.t("正在核对…","Checking…") : p.t("刷新支付状态","Refresh payment status") }}</button>
      <p class="cash-muted">{{ p.t("自动核对支付状态；关闭窗口不会取消订单。","Status is checked automatically. Closing does not cancel the order.") }}</p>
    </footer>
  </dialog>
</template>
<style scoped>
.usdt-checkout{box-sizing:border-box;width:min(94vw,480px);max-width:480px;max-height:min(92dvh,860px);padding:20px;border:1px solid #dce3ef;border-radius:22px;background:#fff;color:#16243f;overflow:auto;overscroll-behavior:contain;box-shadow:0 18px 60px #0f172a55;margin:auto;font-size:14px}
.usdt-checkout::backdrop{background:#0f1e36aa;backdrop-filter:blur(3px)}
.cash-header,.cash-summary,.cash-network,.cash-countdown{display:flex;align-items:center;justify-content:space-between;gap:12px}.cash-header h2{font-size:22px;margin:3px 0 0}.cash-kicker{font-size:10px;font-weight:700;letter-spacing:1.5px;color:#315acc;margin:0}.cash-close{width:36px;height:36px;border:0;border-radius:12px;background:#f1f5fa;font-size:25px;line-height:1;cursor:pointer}.cash-summary{margin:16px 0 12px;color:#52617a}.cash-summary b{color:#16243f}
.cash-amount{text-align:center;border:1px solid #dce6ff;background:#f4f7ff;padding:17px 10px;border-radius:16px}.cash-amount>span{color:#56647e}.cash-value{display:flex;justify-content:center;align-items:center;gap:9px;margin:6px 0 10px}.cash-value strong{font-size:38px;line-height:1.1;letter-spacing:-1px;font-variant-numeric:tabular-nums}.cash-value small{font-size:16px;letter-spacing:0}.cash-copy{border:1px solid #cad6f5;background:#fff;border-radius:10px;padding:8px 15px;font-weight:700;color:#234bb8;cursor:pointer}.cash-network{justify-content:flex-start;margin:14px 0 8px}.cash-network span{margin-left:auto;color:#8a4b15;background:#fff2d8;padding:4px 8px;border-radius:6px;font-size:12px}.cash-countdown{font-size:13px;background:#f1f5fa;border-radius:9px;padding:8px 12px}.cash-countdown strong{font-size:19px;font-variant-numeric:tabular-nums}.cash-countdown.urgent{background:#fee2e2;color:#991b1b}
.cash-qr{text-align:center;min-height:210px;margin:12px 0}.cash-qr img{display:block;width:174px;height:174px;margin:0 auto;image-rendering:pixelated}.cash-qr p{font-size:12px;color:#63718a;margin:4px 0}.cash-address{background:#f5f7fb;border-radius:10px;padding:12px;display:grid;gap:8px}.cash-address label{font-size:12px;color:#53627c}.cash-address code{font-family:ui-monospace,monospace;font-size:13px;overflow-wrap:anywhere;user-select:all}.cash-address button{justify-self:start}
.cash-warning{margin:12px 0;color:#794414;background:#fff6df;border:1px solid #f6d99b;border-radius:12px;padding:11px 12px;font-size:13px;line-height:1.5}.cash-warning p{margin:5px 0 0}.cash-muted{font-size:12px;color:#64738e;margin:8px 0}.cash-footer{text-align:center}.cash-footer .btn{width:100%}.cash-state{text-align:center;padding:44px 15px;background:#f4f7ff;border-radius:14px;margin:16px 0}.cash-state strong{font-size:24px}.cash-state p{margin:12px 0 0}
@media(max-width:480px){.usdt-checkout{padding:15px;width:calc(100vw - 24px);border-radius:17px}.cash-value strong{font-size:34px}.cash-qr img{width:158px;height:158px}.cash-qr{min-height:183px}}
</style>
