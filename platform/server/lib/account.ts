import QRCode from "qrcode";
import { beEnabled, beKinds } from "./bepusdt";
import { z } from "zod";
import type { Member } from "@prisma/client";
import {
  db,
  tx,
  now,
  site,
  lockMember,
  audit,
  fail,
  fen,
  seal,
  type Tx,
} from "./core";
import { link, online, transportReady } from "./network";
import { providerReady } from "./payment";
export async function catalog() {
  const [settings, plans, nodes] = await Promise.all([
    db.settings.findUniqueOrThrow({ where: { id: 1 } }),
    db.plan.findMany({
      where: { live: true, archived: false },
      orderBy: { monthly: "asc" },
    }),
    db.gateway.findMany({ where: online() }),
  ]);
  const channels = ["USDT", "ALIPAY", "WECHAT"].filter(
    (k) =>
      (providerReady(k) || (k === "USDT" && beEnabled())) &&
      (k === "USDT"
        ? settings.usdt || beEnabled()
        : k === "ALIPAY"
          ? settings.alipay
          : settings.wechat),
  );
  const methods = await db.epay.findMany({
    where: { live: true, archived: false, kind: { in: beEnabled() ? ["alipay", "wxpay", ...beKinds] : ["alipay", "wxpay"] } },
    select: { id: true, label: true, kind: true, bps: true, fixedFen: true },
    orderBy: [{ rank: "asc" }, { id: "asc" }],
  });
  return { settings, channels, plans, nodes: nodes.filter(transportReady).map((n) => ({ name: n.name, tier: n.tier, id: n.id })), methods };
}
export async function balance(t: Tx, memberId: string) {
  const cutoff = now();
  const [earned, locked, spent] = await Promise.all([
    t.reward.aggregate({
      where: {
        ownerId: memberId,
        reversed: false,
        availableAt: { lte: cutoff },
      },
      _sum: { fen: true },
    }),
    t.reward.aggregate({
      where: {
        ownerId: memberId,
        reversed: false,
        availableAt: { gt: cutoff },
      },
      _sum: { fen: true },
    }),
    t.payout.aggregate({
      where: { memberId, state: { not: "REJECTED" } },
      _sum: { fen: true },
    }),
  ]);
  return {
    available: (earned._sum.fen || 0) - (spent._sum.fen || 0),
    pending: locked._sum.fen || 0,
  };
}
export async function withdraw(m: Member, body: unknown) {
  const data = z
    .object({
      fen: fen.min(1000),
      account: z.string().trim().min(5).max(200),
      requestId: z.string().uuid(),
    })
    .parse(body);
  return tx(async (t) => {
    await lockMember(t, m.id);
    const old = await t.payout.findUnique({
      where: {
        memberId_requestId: { memberId: m.id, requestId: data.requestId },
      },
    });
    if (old) return { id: old.id };
    if ((await balance(t, m.id)).available < data.fen) fail("可提现金额不足");
    const result = await t.payout.create({
      data: { ...data, memberId: m.id, account: seal(data.account) },
    });
    await audit(t, m.id, "withdraw", result.id);
    return { id: result.id };
  });
}
export async function account(m: Member, page: number) {
  const memberId = m.id,
    opts = { take: 20, skip: 20 * (page - 1) };
  const [
    access,
    sales,
    earnings,
    payouts,
    wallet,
    invited,
    referrals,
    publicData,
  ] = await Promise.all([
    db.access.findUnique({ where: { memberId }, include: { devices: true } }),
    db.sale.findMany({
      where: { memberId },
      orderBy: { created: "desc" },
      ...opts,
    }),
    db.reward.findMany({
      where: { ownerId: memberId },
      orderBy: { availableAt: "desc" },
      ...opts,
    }),
    db.payout.findMany({
      where: { memberId },
      omit: { account: true },
      orderBy: { created: "desc" },
      ...opts,
    }),
    balance(db, memberId),
    db.member.count({ where: { sponsorId: memberId } }),
    db.member.findMany({
      where: { sponsorId: memberId },
      select: { joined: true, email: true },
      orderBy: { joined: "desc" },
      ...opts,
    }),
    catalog(),
  ]);
  return {
    ...publicData,
    user: {
      email: m.email,
      role: m.role,
      code: m.inviteCode,
      link: site() + "/auth?mode=register&invite=" + m.inviteCode,
    },
    access: access && {
      ...access,
      devices: access.devices.map((d) => ({
        id: d.id,
        name: d.name,
        paused: d.paused,
        seen: d.seen,
        url: link(d),
      })),
    },
    sales,
    earnings,
    payouts,
    wallet,
    invited,
    referrals: referrals.map((x) => ({
      joined: x.joined,
      email: x.email.slice(0, 1) + "***",
    })),
  };
}

export async function checkout(id: string) {
  const sale = await db.sale.findUnique({ where: { id } });
  if (!sale || sale.channel !== "USDT") fail("订单不存在", 404);
  return { title: sale.title, months: sale.months, totalFen: sale.totalFen, state: sale.state, deadline: sale.deadline, cryptoAmount: sale.cryptoAmount, payUrl: sale.payUrl, qr: sale.payUrl ? await QRCode.toDataURL(sale.payUrl, { width: 640, margin: 2 }) : "" };
}
