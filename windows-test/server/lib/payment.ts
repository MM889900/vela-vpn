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
  expectedFen: z.number().int().positive(),
  expectedGib: z.number().int().positive(),
  expectedTitle: z.string().min(1),
  expectedSlots: z.number().int().positive(),
  expectedTier: z.number().int().positive(),
  months: z.union([z.literal(1), z.literal(3), z.literal(12)]),
  channel,
  requestId: z.string().uuid(),
});
export function providerReady(k: string) {
  return k === "USDT"
    ? !!(process.env.NOW_API_KEY && process.env.NOW_IPN_SECRET)
    : !!(process.env.STRIPE_SECRET_KEY && process.env.STRIPE_WEBHOOK_SECRET);
}
export async function purchase(m: Member, input: unknown) {
  const {
      expectedFen,
      expectedGib,
      expectedTitle,
      expectedSlots,
      expectedTier,
      ...p
    } = order.parse(input),
    cfg = await settings();
  if (
    !(p.channel === "USDT"
      ? cfg.usdt
      : p.channel === "WECHAT"
        ? cfg.wechat
        : cfg.alipay) ||
    !providerReady(p.channel)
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
        old.channel !== p.channel
      )
        fail("请求编号已被使用", 409);
      return { record: old, fresh: false };
    }
    const plan = await t.plan.findFirst({
      where: { id: p.planId, live: true, archived: false },
    });
    if (!plan) fail("套餐已下架");
    const active = await t.access.findUnique({ where: { memberId: m.id } });
    // 只在独立本机体验库内允许同一账号即时换购。超出设备数时不删除任何设备。
    if (active?.suspended) fail("订阅已暂停，请管理员先恢复。");
    if (
      active &&
      active.until > now() &&
      (await t.device.count({ where: { memberId: m.id } })) > plan.slots
    )
      fail("设备数量超过所选套餐的上限，请先调整设备。");
    const totalFen =
      p.months === 1
        ? plan.monthly
        : p.months === 3
          ? plan.quarterly
          : plan.yearly;
    if (
      totalFen !== expectedFen ||
      plan.gib !== expectedGib ||
      plan.title !== expectedTitle ||
      plan.slots !== expectedSlots ||
      plan.tier !== expectedTier
    )
      fail("套餐价格或权益已更新，请刷新后重新选择。", 409);
    const record = await t.sale.create({
      data: {
        ...p,
        memberId: m.id,
        totalFen,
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
    return { record, fresh: true };
  });
  if (!sale.fresh) return sale.record;
  // 本机测试包只向固定回环地址发送带签名的模拟通知，不创建外部支付单。
  const s = sale.record;
  if (
    site() !== "http://127.0.0.1:3188" ||
    process.env.VELA_TEST !== "local-only" ||
    new URL(required("DATABASE_URL")).pathname !== "/vela_demo"
  )
    fail("仅供本机测试", 403);
  const usdt = s.channel === "USDT";
  const amount = s.quoteCents / 100;
  await db.sale.update({
    where: { id: s.id },
    data: usdt
      ? { remoteId: "np:" + s.id, cryptoAmount: new Prisma.Decimal(amount) }
      : { remoteId: "st:cs_" + s.id },
  });
  const payload = usdt
    ? {
        payment_status: "finished",
        payment_id: s.id,
        order_id: s.id,
        pay_currency: "usdttrc20",
        price_currency: "usd",
        price_amount: amount,
        pay_amount: amount,
        actually_paid: amount,
      }
    : {
        id: "evt_" + s.id,
        type: "checkout.session.completed",
        data: {
          object: {
            payment_status: "paid",
            mode: "payment",
            id: "cs_" + s.id,
            payment_intent: "pi_" + s.id,
            client_reference_id: s.id,
            metadata: { sale: s.id },
            amount_total: s.totalFen,
            currency: "cny",
            payment_method_types: [
              s.channel === "WECHAT" ? "wechat_pay" : "alipay",
            ],
          },
        },
      };
  const raw = JSON.stringify(payload);
  const timestamp = Math.floor(Date.now() / 1000);
  const headers: Record<string, string> = {
    "content-type": "application/json",
  };
  if (usdt)
    headers["x-nowpayments-sig"] = createHmac(
      "sha512",
      required("NOW_IPN_SECRET"),
    )
      .update(JSON.stringify(sorted(payload)))
      .digest("hex");
  else
    headers["stripe-signature"] =
      "t=" +
      timestamp +
      ",v1=" +
      createHmac("sha256", required("STRIPE_WEBHOOK_SECRET"))
        .update(timestamp + "." + raw)
        .digest("hex");
  const ack = await fetch(
    "http://127.0.0.1:3188/api/payment/" + (usdt ? "now" : "stripe"),
    { method: "POST", headers, body: raw, signal: AbortSignal.timeout(15000) },
  );
  if (!ack.ok) fail("模拟付款未完成，请查看测试日志", 503);
  return db.sale.findUniqueOrThrow({ where: { id: s.id } });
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
    const review =
      s.state !== "PENDING" ||
      s.deadline < now() ||
      user.banned ||
      old?.suspended ||
      (active &&
        (await t.device.count({ where: { memberId: s.memberId } })) > s.slots);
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
    const fen = Math.floor((s.totalFen * s.rateBps) / 10000);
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
