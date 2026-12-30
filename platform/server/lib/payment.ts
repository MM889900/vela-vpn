import { beEnabled, isBe, beInvoice, beVerify } from "./bepusdt";
import { epayInvoice, verifyEpay } from "./epay";
import { createHmac } from "node:crypto";
import { getHeader, type H3Event } from "h3";
import { Prisma, type Member, type Sale } from "@prisma/client";
import { z } from "zod";
import {
  db,
  tx,
  id,
  settings,
  now,
  later,
  lockMember,
  site,
  fail,
  required,
  equal,
  addMonths,
  audit,
} from "./core";
const channel = z.enum(["USDT", "ALIPAY", "WECHAT"]);
const order = z.object({
  planId: id,
  months: z.union([z.literal(1), z.literal(3), z.literal(12)]),
  channel,
  epayId: id.optional(),
  requestId: z.string().uuid(),
});
export function providerReady(k: string) {
  return k === "USDT"
    ? !!(process.env.NOW_API_KEY && process.env.NOW_IPN_SECRET)
    : !!(process.env.STRIPE_SECRET_KEY && process.env.STRIPE_WEBHOOK_SECRET);
}
export async function purchase(m: Member, input: unknown) {
  const p = order.parse(input),
    cfg = await settings();
  if (p.channel === "USDT" && !p.epayId && beEnabled()) {
    const be = await db.epay.findFirst({ where: { live: true, archived: false, kind: "usdt.bep20" }, orderBy: [{ rank: "asc" }, { id: "asc" }] });
    if (be) p.epayId = be.id;
  }
  if (
    !p.epayId &&
    (!(p.channel === "USDT"
      ? cfg.usdt
      : p.channel === "WECHAT"
        ? cfg.wechat
        : cfg.alipay) ||
      !providerReady(p.channel))
  )
    fail("此渠道未启用");
  const sale = await tx(async (t) => {
    await lockMember(t, m.id);
    const old = await t.sale.findUnique({
      where: { memberId_requestId: { memberId: m.id, requestId: p.requestId } },
    });
    if (old) {
      if (
        old.planId !== p.planId ||
        old.months !== p.months ||
        old.channel !== p.channel ||
        old.epayId !== (p.epayId ?? null)
      )
        fail("请求编号已被使用", 409);
      return { record: old, fresh: false };
    }
    const plan = await t.plan.findFirst({
      where: { id: p.planId, live: true, archived: false },
    });
    if (!plan) fail("套餐已下架");
    const active = await t.access.findUnique({ where: { memberId: m.id } });
    if (
      active &&
      active.until > now() &&
      (active.tier !== plan.tier ||
        active.slots !== plan.slots ||
        active.title !== plan.title)
    )
      fail("有效期内仅支持续订相同权益，请到期后切换");
    const baseFen =
      p.months === 1
        ? plan.monthly
        : p.months === 3
          ? plan.quarterly
          : plan.yearly;
    const ep = p.epayId
      ? await t.epay.findFirst({
          where: { id: p.epayId, live: true, archived: false },
        })
      : null;
    if (
      p.epayId &&
      (!ep || (isBe(ep.kind) ? (!beEnabled() || p.channel !== "USDT") : p.channel !== (ep.kind === "wxpay" ? "WECHAT" : "ALIPAY")))
    )
      fail("支付方式已更新，请刷新页面");
    const feeFen = ep
      ? Math.round((baseFen * ep.bps) / 10000) + ep.fixedFen
      : 0;
    const totalFen = baseFen + feeFen;
    const record = await t.sale.create({
      data: {
        ...p,
        memberId: m.id,
        totalFen,
        feeFen,
        title: plan.title,
        tier: plan.tier,
        slots: plan.slots,
        quota: BigInt(plan.gib) * BigInt(p.months) * BigInt(1073741824),
        rateBps: 3000,
        sponsorId: m.sponsorId,
        usdFen: cfg.usdFen,
        quoteCents: Math.ceil((totalFen * 100) / cfg.usdFen),
        deadline: later(3600),
      },
    });
    if (ep && !isBe(ep.kind)) {
      const result = await t.sale.update({
        where: { id: record.id },
        data: epayInvoice(record, ep),
      });
      return { record: result, fresh: false };
    }
    return { record, fresh: true };
  });
  if (!sale.fresh) return sale.record;
  // 网络请求在事务外执行。超时后保留订单，不在未知状态下重复请求收款。
  try {
    const profile = sale.record.epayId ? await db.epay.findUniqueOrThrow({ where: { id: sale.record.epayId } }) : null;
    const data = profile && isBe(profile.kind) ? await beInvoice(sale.record, profile) : await invoice(sale.record);
    return await db.sale.update({ where: { id: sale.record.id }, data });
  } catch {
    await audit(db, m.id, "invoice_error", sale.record.id);
    fail("渠道创建收款单失败，请检查最低金额、商户设置或稍后重试", 502);
  }
}
async function invoice(s: Sale) {
  const root = site();
  if (s.channel === "USDT") {
    const res = await fetch("https://api.nowpayments.io/v1/payment", {
      method: "POST",
      signal: AbortSignal.timeout(15000),
      headers: {
        "x-api-key": required("NOW_API_KEY"),
        "content-type": "application/json",
      },
      body: JSON.stringify({
        price_amount: s.quoteCents / 100,
        price_currency: "usd",
        pay_currency: "usdttrc20",
        order_id: s.id,
        ipn_callback_url: root + "/api/payment/now",
        order_description: s.title,
      }),
    });
    if (!res.ok) throw Error("gateway");
    const r = (await res.json()) as any;
    if (
      !r.payment_id ||
      !/^T[1-9A-HJ-NP-Za-km-z]{33}$/.test(r.pay_address) ||
      r.pay_currency !== "usdttrc20" ||
      !(Number(r.pay_amount) > 0)
    )
      throw Error("quote");
    return {
      remoteId: "np:" + r.payment_id,
      cryptoAmount: new Prisma.Decimal(r.pay_amount),
      payUrl: r.pay_address as string,
    };
  }
  const form = new URLSearchParams({
    mode: "payment",
    client_reference_id: s.id,
    "metadata[sale]": s.id,
    "line_items[0][price_data][currency]": "cny",
    "line_items[0][price_data][unit_amount]": String(s.totalFen),
    "line_items[0][price_data][product_data][name]":
      s.title + " · " + s.months + " 个月",
    "line_items[0][quantity]": "1",
    "payment_method_types[0]": s.channel === "ALIPAY" ? "alipay" : "wechat_pay",
    success_url: root + "/account?tab=orders",
    cancel_url: root + "/account?tab=orders",
    expires_at: String(Math.floor(+s.deadline / 1000)),
  });
  if (s.channel === "WECHAT")
    form.set("payment_method_options[wechat_pay][client]", "web");
  const res = await fetch("https://api.stripe.com/v1/checkout/sessions", {
    method: "POST",
    signal: AbortSignal.timeout(15000),
    headers: {
      Authorization: "Bearer " + required("STRIPE_SECRET_KEY"),
      "Idempotency-Key": s.id,
    },
    body: form,
  });
  if (!res.ok) throw Error("stripe");
  const r = (await res.json()) as any;
  if (!r.id || !String(r.url).startsWith("https://checkout.stripe.com/"))
    throw Error("invalid checkout");
  return { remoteId: "st:" + r.id, payUrl: r.url as string };
}
function sorted(v: any): any {
  if (Array.isArray(v)) return v.map(sorted);
  if (v && typeof v === "object")
    return Object.fromEntries(
      Object.keys(v)
        .sort()
        .map((k) => [k, sorted(v[k])]),
    );
  return v;
}
function signedStripe(e: H3Event, raw: string) {
  const parts = (getHeader(e, "stripe-signature") || "")
    .split(",")
    .map((x) => x.trim());
  const t = parts.find((x) => x.startsWith("t="))?.slice(2);
  if (!t || !/^\d+$/.test(t) || Math.abs(Date.now() / 1000 - Number(t)) > 300)
    fail("无效时间", 401);
  const sig = createHmac("sha256", required("STRIPE_WEBHOOK_SECRET"))
    .update(t + "." + raw)
    .digest("hex");
  if (!parts.some((x) => x.startsWith("v1=") && equal(x.slice(3), sig)))
    fail("签名不匹配", 401);
  return JSON.parse(raw);
}
export async function callback(e: H3Event, kind: string, raw: string) {
  if (kind === "bepusdt") {
    const v = await beVerify(raw);
    if (v) await settle(v.saleId, v.remote, v.trade, v.trade, v.valid, v.verifiedPaidAt);
    return "success";
  }
  if (kind === "epay") {
    const v = await verifyEpay(raw);
    await settle(
      v.saleId,
      v.remote,
      v.trade,
      v.trade,
      (s) => s.totalFen === v.fen && s.epayId === v.epayId,
    );
    return "success";
  }
  if (kind === "now") {
    const r = JSON.parse(raw);
    const sig = createHmac("sha512", required("NOW_IPN_SECRET"))
      .update(JSON.stringify(sorted(r)))
      .digest("hex");
    if (!equal(getHeader(e, "x-nowpayments-sig") || "", sig))
      fail("签名不匹配", 401);
    if (r.payment_status !== "finished") return { ok: true };
    if (!r.payment_id || !r.order_id) fail("无支付编号");
    const ref = "np:" + r.payment_id;
    return settle(
      id.parse(r.order_id),
      ref,
      ref,
      ref + ":finished",
      (s) =>
        s.channel === "USDT" &&
        r.pay_currency === "usdttrc20" &&
        r.price_currency === "usd" &&
        !!s.cryptoAmount &&
        s.cryptoAmount.eq(String(r.pay_amount)) &&
        new Prisma.Decimal(String(r.actually_paid)).gte(s.cryptoAmount) &&
        new Prisma.Decimal(String(r.price_amount)).mul(100).eq(s.quoteCents),
    );
  }
  if (kind !== "stripe") fail("未知渠道", 404);
  const event = signedStripe(e, raw);
  if (
    ![
      "checkout.session.completed",
      "checkout.session.async_payment_succeeded",
    ].includes(event.type)
  )
    return { ok: true };
  const r = event.data.object;
  if (r.payment_status !== "paid") return { ok: true };
  if (
    !r.payment_intent ||
    !r.id ||
    !event.id ||
    r.mode !== "payment" ||
    r.metadata?.sale !== r.client_reference_id
  )
    fail("支付信息不完整");
  return settle(
    id.parse(r.client_reference_id),
    "st:" + r.id,
    "st:" + r.payment_intent,
    "st:" + event.id,
    (s) =>
      s.channel !== "USDT" &&
      r.currency === "cny" &&
      r.amount_total === s.totalFen &&
      r.payment_method_types?.includes(
        s.channel === "ALIPAY" ? "alipay" : "wechat_pay",
      ),
  );
}
// 数据库行锁、订单唯一收据、渠道流水号共同保证幂等。确认、开通、返佣同事务提交。
async function settle(
  saleId: string,
  remote: string,
  trade: string,
  eventId: string,
  valid: (s: Sale) => boolean,
  verifiedPaidAt?: Date,
) {
  return tx(async (t) => {
    await t.$queryRaw`SELECT id FROM Sale WHERE id=${saleId} FOR UPDATE`;
    const s = await t.sale.findUniqueOrThrow({
      where: { id: saleId },
      include: { receipt: true },
    });
    if (!s.remoteId) fail("渠道编号尚在同步", 503);
    if (s.remoteId !== remote || !valid(s)) fail("交易信息不匹配", 409);
    if (s.receipt) {
      if (s.receipt.transactionId !== trade) fail("交易冲突", 409);
      return { ok: true };
    }
    await lockMember(t, s.memberId);
    const user = await t.member.findUniqueOrThrow({
      where: { id: s.memberId },
    });
    const old = await t.access.findUnique({ where: { memberId: s.memberId } });
    const active = old && old.until > now() ? old : null;
    await t.receipt.create({ data: { saleId, transactionId: trade, eventId } });
    // Only BEpusdt's authenticated, verified on-chain payment time can
    // distinguish a timely transfer from a callback delayed by RPC downtime.
    const timelyBe = !!verifiedPaidAt && verifiedPaidAt >= s.created &&
      verifiedPaidAt < s.deadline && verifiedPaidAt <= now();
    const review =
      (s.state !== "PENDING" && !(timelyBe && s.state === "EXPIRED")) ||
      (s.deadline < now() && !timelyBe) ||
      user.banned ||
      old?.suspended ||
      (active &&
        (active.tier !== s.tier ||
          active.slots !== s.slots ||
          active.title !== s.title));
    if (review) {
      await t.sale.update({
        where: { id: saleId },
        data: { state: "REVIEW", settled: now() },
      });
      await audit(t, null, "payment_review", saleId);
      return { ok: true };
    }
    await t.sale.update({
      where: { id: saleId },
      data: { state: "PAID", settled: now() },
    });
    const data = {
      title: s.title,
      until: addMonths(active?.until || now(), s.months),
      tier: s.tier,
      slots: s.slots,
      quota: (active?.quota || BigInt(0)) + s.quota,
      used: active
        ? active.used > active.quota
          ? active.quota
          : active.used
        : BigInt(0),
    };
    if (!active) await t.device.deleteMany({ where: { memberId: s.memberId } });
    await t.access.upsert({
      where: { memberId: s.memberId },
      create: { memberId: s.memberId, ...data },
      update: data,
    });
    const fen = Math.floor(((s.totalFen - s.feeFen) * s.rateBps) / 10000);
    if (
      fen &&
      s.sponsorId &&
      s.sponsorId !== s.memberId &&
      s.sponsorId === user.sponsorId
    ) {
      await t.reward.create({
        data: {
          saleId,
          ownerId: s.sponsorId,
          fen,
          availableAt: later(7 * 86400),
        },
      });
    }
    await audit(t, null, "payment_settled", saleId);
    return { ok: true };
  });
}
