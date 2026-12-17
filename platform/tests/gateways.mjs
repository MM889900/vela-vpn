// 仅在独立的本机集成测试进程中拦截外部收款请求。
import assert from "node:assert/strict";
if (
  !new URL(process.env.DATABASE_URL).pathname.startsWith("/check_") ||
  process.env.SITE_URL !== "http://127.0.0.1:3019"
)
  throw Error("test only");
const original = globalThis.fetch;
globalThis.fetch = async (url, options) => {
  if (String(url) === "https://api.stripe.com/v1/checkout/sessions") {
    const p = options.body;
    assert.equal(p.get("line_items[0][price_data][currency]"), "cny");
    return Response.json({
      id: "cs_" + p.get("client_reference_id"),
      url: "https://checkout.stripe.com/c/pay/test",
    });
  }
  if (String(url) === "https://api.nowpayments.io/v1/payment") {
    const data = JSON.parse(options.body);
    assert.equal(data.pay_currency, "usdttrc20");
    return Response.json({
      payment_id: data.order_id,
      pay_address: "T" + "a".repeat(33),
      pay_currency: "usdttrc20",
      pay_amount: "8.4",
    });
  }
  return original(url, options);
};
