import {policy} from "./protocols";
import { installer,issue } from "./enrollment";
import { z } from "zod";
import {
  site,
  db,
  tx,
  now,
  later,
  token,
  hash,
  lockMember,
  fail,
  id,
  fen,
  audit,
  openAccount,
} from "./core";
import { devices, link } from "./network";
import { providerReady } from "./payment";
const title = z.string().trim().min(1).max(60),
  tier = z.number().int().min(1).max(99);
const plan = z.object({
  title,
  summary: z.string().trim().max(180),
  monthly: fen,
  quarterly: fen,
  yearly: fen,
  gib: z.number().int().min(1).max(100000),
  slots: z.number().int().min(1).max(64),
  tier,
  live: z.boolean(),
});
const gateway = z.object({
  name: title,
  host: z.string().regex(/^[a-z0-9][a-z0-9.-]{0,200}$/i),
  port: z.number().int().min(1).max(65535),
  tier,
  live: z.boolean(),
  publicKey: z.string().regex(/^[A-Za-z0-9+/]{43}=$/),
});
const config = z.object({
  logo: z
    .union([
      z.literal(""),
      z
        .string()
        .max(190)
        .regex(/^\/images\/[a-zA-Z0-9_-]+\.(svg|png|webp)$/),
    ])
    .optional(),
  brand: title,
  support: z.string().max(180),
  banner: z.string().max(250),
  usdt: z.boolean(),
  alipay: z.boolean(),
  wechat: z.boolean(),
  usdFen: z.number().int().min(1).max(100000),
});
export async function nodeStatus() {
  const [nodes, invites] = await Promise.all([
    db.gateway.findMany({
      omit: { secretHash: true },
      orderBy: { name: "asc" },
    }),
    db.gatewayInvite.findMany({
      omit: { codeHash: true },
      where: { expiresAt: { gt: now() } },
      orderBy: { expiresAt: "asc" },
    }),
  ]);
  return {
    nodes: nodes.map((n) => ({
      ...n,
      transport: undefined, protocolPolicy:undefined,protocolReport:undefined,protocolTotals:undefined,
      manager:{
        desired:n.protocolPolicy?JSON.parse(n.protocolPolicy):null,
        actual:n.protocolReport?JSON.parse(n.protocolReport):null,
        totals:n.protocolTotals?JSON.parse(n.protocolTotals):null,
        ports:n.transport?((r)=>({vless:r.vlessPort,ss:r.ssPort}))(JSON.parse(n.transport)):null
      },
      online: n.live && !!n.seen && n.seen >= later(-90),
    })),
    invites,
  };
}
export async function report(page: number, search: string) {
  const range = { skip: (page - 1) * 25, take: 25 };
  const email = { contains: search };
  const [
    users,
    orders,
    plans,
    nodeData,
    rewards,
    payouts,
    logs,
    settings,
    members,
    active,
    total,
    paid,
    recentDevices,
    recentUsers,
    openTickets,
    pendingPayouts,
  ] = await Promise.all([
    db.member.findMany({
      where: { email },
      omit: { digest: true },
      include: { access: { include: { devices: { orderBy: { seen: "desc" } } } } },
      orderBy: { joined: "desc" },
      ...range,
    }),
    db.sale.findMany({
      where: { OR: [{ member: { email } }, { id: { contains: search } }] },
      include: { member: { select: { email: true } }, receipt: true },
      orderBy: { created: "desc" },
      ...range,
    }),
    db.plan.findMany({
      where: { archived: false },
      orderBy: { monthly: "asc" },
    }),
    nodeStatus(),
    db.reward.findMany({
      where: { owner: { email } },
      include: { owner: { select: { email: true } } },
      orderBy: { availableAt: "desc" },
      ...range,
    }),
    db.payout.findMany({
      where: { member: { email } },
      include: { member: { select: { email: true } } },
      omit: { account: true },
      orderBy: { created: "desc" },
      ...range,
    }),
    db.audit.findMany({
      orderBy: { at: "desc" },
      include: { actor: { select: { email: true } } },
      ...range,
    }),
    db.settings.findUniqueOrThrow({ where: { id: 1 } }),
    db.member.count(),
    db.access.count({
      where: {
        until: { gt: now() },
        suspended: false,
        member: { banned: false },
        used: { lt: db.access.fields.quota },
      },
    }),
    db.sale.count(),
    db.sale.aggregate({ where: { state: "PAID" }, _sum: { totalFen: true } }),
    db.device.count({ where: { paused: false, seen: { gte: later(-180) } } }),
    db.member.count({
      where: {
        banned: false,
        access: {
          devices: { some: { paused: false, seen: { gte: later(-180) } } },
        },
      },
    }),
    db.ticket.count({ where: { answered: null } }),
    db.payout.count({ where: { state: "REQUESTED" } }),
  ]);
  return {
    users: users.map((u:any)=>({...u,access:u.access?{...u.access,devices:u.access.devices.map((d:any)=>({id:d.id,name:d.name,paused:d.paused,seen:d.seen,link:link(d)}))}:null})),
    orders,
    plans,
    ...nodeData,
    rewards,
    payouts,
    logs,
    settings,
    stats: {
      recentDevices,
      recentUsers,
      openTickets,
      pendingPayouts,
      members,
      active,
      total,
      paid: paid._sum.totalFen || 0,
    },
    ready: { usdt: providerReady("USDT"), stripe: providerReady("ALIPAY") },
  };
}
export async function administer(actor: string, op: string, body: any) {
  const key = body?.id ? id.parse(body.id) : undefined;
  if (op === "rotate") return devices(id.parse(key), actor, "rotate-all", {});
  return tx(async (t) => {
    const target = key || "site";
    const where = { id: key };
    let result: any = { ok: true };
    switch (op) {
      case "settings": {
        const data = config.parse(body);
        if (
          (data.usdt && !providerReady("USDT")) ||
          ((data.alipay || data.wechat) && !providerReady("ALIPAY"))
        )
          fail("请先在服务器配置商户密钥");
        await t.settings.update({ where: { id: 1 }, data });
        break;
      }
      case "plan": {
        const data = plan.parse(body);
        result = key
          ? await t.plan.update({ where, data })
          : await t.plan.create({ data });
        break;
      }
      case "archive":
        await t.plan.update({
          where: { id: id.parse(key) },
          data: { archived: true, live: false },
        });
        break;
      case "node-invite":
        result = await issue(t, body, key);
        break;
      case "node-revoke":
        await t.gatewayInvite.delete({ where: { id: id.parse(key) } });
        break;
      case "agent-upgrade": {
        const n=await t.gateway.findUniqueOrThrow({where:{id:id.parse(key)}});
        if (!n.transport || !n.agentVersion?.startsWith("2.1.")) fail("仅支持 2.1 多协议节点");
        const origin=site();
        if(!/^https:\/\/[a-zA-Z0-9.-]+(:[0-9]+)?$/.test(origin)) fail("请配置 HTTPS");
        const digest=hash(await installer());
        result={command:'( set -eu; umask 077; d=$(mktemp -d); trap \'rm -rf -- "$d"\' EXIT; curl -qfsS -o "$d/install" '+origin+'/api/node-installer; echo "'+digest+'  $d/install" | sha256sum -c -; bash "$d/install" --upgrade )'};
        break;
      }
      case "protocols": {
        const nodeId=id.parse(key);
        const cfg=policy.parse(body.config);
        const node=await t.gateway.findUniqueOrThrow({where:{id:nodeId}});
        if(!node.protocolReport) fail("请先升级节点 Agent 并等待同步",409);
        const previous=node.protocolPolicy?JSON.parse(node.protocolPolicy):null;
        if((previous?.revision||"")!==body.revision) fail("配置已变化，请刷新",409);
        const duplicate=await t.gateway.findFirst({where:{host:node.host,port:cfg.wgPort,NOT:{id:nodeId}}});
        if(duplicate) fail("同主机已有该端口",409);
        const saved=await t.gateway.updateMany({where:{id:nodeId,protocolPolicy:node.protocolPolicy},data:{protocolPolicy:JSON.stringify({...cfg,revision:token()})}});
        if(!saved.count) fail("配置已变化，请刷新",409);
        break;
      }
      case "node": {
        const data = gateway.parse(body);
        if(key) {
          const old=await t.gateway.findUniqueOrThrow({where:{id:key}});
          if ((old.protocolReport||old.protocolPolicy)&&old.port!==data.port) fail("请在协议配置中修改端口");
          await t.gateway.update({where,data});
        }
        else {
          const secret = token();
          const n = await t.gateway.create({
            data: { ...data, secretHash: hash(secret) },
          });
          result = { id: n.id, secret };
        }
        break;
      }
      case "node-key": {
        const secret = token();
        await t.gateway.update({
          where: { id: id.parse(key) },
          data: { secretHash: hash(secret), seen: null },
        });
        result = { secret };
        break;
      }
      case "delete-order": {
        const o = await t.sale.findUniqueOrThrow({ where: { id: id.parse(key) } });
        if (o.state === "PAID" || o.state === "REVIEW") fail("已支付订单不可删除，请先登记退款", 409);
        await t.sale.delete({ where: { id: o.id } });
        await audit(t, actor, "delete_order", o.id);
        break;
      }
      case "delete-log":
        await t.audit.delete({ where: { id: id.parse(key) } });
        break;
      case "clear-logs": {
        const r = await t.audit.deleteMany({});
        result = { ok: true, deleted: r.count };
        break;
      }
      case "delete-node":
        await t.gateway.delete({ where: { id: id.parse(key) } });
        break;
      case "staff": {
        const user = id.parse(key);
        const role = z.enum(["SUPPORT", "MEMBER"]).parse(body.role);
        await lockMember(t, user);
        const change = await t.member.updateMany({
          where: {
            id: user,
            verified: { not: null },
            banned: false,
            role: role === "SUPPORT" ? "MEMBER" : "SUPPORT",
          },
          data: { role },
        });
        if (!change.count) fail("仅可调整已验证且未被封禁的非超级管理员", 409);
        await t.login.updateMany({
          where: { memberId: user },
          data: { revoked: true },
        });
        await audit(t, actor, "role_" + role, user);
        break;
      }
      case "ban": {
        const user = id.parse(key);
        await lockMember(t, user);
        if (
          !(
            await t.member.updateMany({
              where: { id: user, role: "MEMBER" },
              data: { banned: z.boolean().parse(body.banned) },
            })
          ).count
        )
          fail("禁止修改管理员");
        await t.login.updateMany({
          where: { memberId: user },
          data: { revoked: true },
        });
        break;
      }
      case "trial": {
        const memberId = id.parse(key);
        const hours = z.number().int().min(1).max(168).parse(body.hours);
        const gib = z.number().int().min(1).max(20).parse(body.gib);
        await lockMember(t, memberId);
        const member = await t.member.findUnique({
          where: { id: memberId },
          select: { role: true, banned: true, trialUsedAt: true,
            access: { select: { memberId: true } },
            sales: { where: { state: { in: ["PAID","PENDING","REVIEW","REFUNDED"] } },
              select: { id: true }, take: 1 },
          },
        });
        if (!member || member.banned || member.role !== "MEMBER")
          fail("仅限未封禁的普通用户");
        if (member.trialUsedAt || member.access)
          fail("该账号已有订阅记录或已试用");
        if (member.sales.length) fail("已有付费、退款或待处理订单，无法开通试用");
        await t.member.update({ where: { id: memberId }, data: { trialUsedAt: now() } });
        await t.access.create({ data: {
          memberId, title: "新人试用", isTrial: true,
          until: later(hours * 3600), quota: BigInt(gib) * BigInt(1073741824),
          tier: 1, slots: 1,
        } });
        await audit(t, actor, "trial:" + hours + "h:" + gib + "GiB", memberId);
        return result;
      }
      case "grant": {
        const memberId = id.parse(key);
        await lockMember(t, memberId);
        const p = await t.plan.findUniqueOrThrow({
          where: { id: id.parse(body.planId) },
        });
        const data = {
          title: p.title,
          isTrial: false,
          tier: p.tier,
          slots: p.slots,
          used: BigInt(0),
          quota: BigInt(p.gib) * BigInt(1073741824),
          until: later(
            86400 * z.number().int().min(1).max(3650).parse(body.days),
          ),
          suspended: false,
        };
        await t.device.deleteMany({ where: { memberId } });
        await t.access.upsert({
          where: { memberId },
          update: data,
          create: { memberId, ...data },
        });
        await audit(t, actor, "grant_plan:" + p.id + ":" + body.days, memberId);
        break;
      }
      case "suspend":
        await t.access.update({
          where: { memberId: id.parse(key) },
          data: { suspended: z.boolean().parse(body.suspended) },
        });
        break;
      case "cancel": {
        if (
          !(
            await t.sale.updateMany({
              where: { id: id.parse(key), state: "PENDING" },
              data: { state: "CANCELLED" },
            })
          ).count
        )
          fail("只可取消待付款订单");
        break;
      }
      // 渠道退款由商户实施，本操作仅在渠道退款已完成后进行账务确认。
      case "refund": {
        const saleId = id.parse(key),
          ref = title.min(4).parse(body.reference);
        await t.$queryRaw`SELECT id FROM Sale WHERE id=${saleId} FOR UPDATE`;
        const sale = await t.sale.findUniqueOrThrow({ where: { id: saleId } });
        if (!["PAID", "REVIEW"].includes(sale.state)) fail("订单状态不允许");
        await lockMember(t, sale.memberId);
        if (sale.state === "PAID") {
          if (sale.sponsorId) await lockMember(t, sale.sponsorId);
          await t.reward.updateMany({
            where: { saleId },
            data: { reversed: true },
          });
          // 多单叠加时冻结访问，由管理员根据剩余订单复核后调整，避免误扣其他订单。
          await t.access.updateMany({
            where: { memberId: sale.memberId },
            data: { suspended: true },
          });
        }
        await t.sale.update({
          where: { id: saleId },
          data: { state: "REFUNDED" },
        });
        await audit(t, actor, "refund_ref:" + ref, saleId);
        break;
      }
      case "reveal": {
        const p = await t.payout.findUniqueOrThrow({
          where: { id: id.parse(key) },
        });
        if (p.state !== "APPROVED") fail("请先审核通过");
        result = { account: openAccount(p.account) };
        break;
      }
      case "payout": {
        const action = z
          .enum(["APPROVED", "PAID", "REJECTED"])
          .parse(body.state);
        const p = await t.payout.findUniqueOrThrow({
          where: { id: id.parse(key) },
        });
        await lockMember(t, p.memberId);
        const allowed =
          action === "APPROVED"
            ? p.state === "REQUESTED"
            : action === "PAID"
              ? p.state === "APPROVED"
              : ["REQUESTED", "APPROVED"].includes(p.state);
        if (!allowed) fail("申请已处理");
        const data = {
          state: action,
          reference:
            action === "PAID" ? title.min(4).parse(body.reference) : null,
          note: z.string().max(180).optional().parse(body.note),
        };
        if (
          !(
            await t.payout.updateMany({
              where: { id: p.id, state: p.state },
              data,
            })
          ).count
        )
          fail("状态已更新");
        await audit(t, actor, "payout_" + action, p.id);
        break;
      }
      default:
        fail("未知管理操作", 404);
    }
    await audit(t, actor, op, result.id || target);
    return result;
  });
}
