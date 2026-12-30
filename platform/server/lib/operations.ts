import nodemailer from "nodemailer";
import { z } from "zod";
import {
  audit,
  db,
  fail,
  id,
  openAccount,
  required,
  seal,
  site,
  tx,
} from "./core";

const channel = z.object({
  id: id.optional(),
  label: z.string().trim().min(1).max(48),
  gateway: z
    .string()
    .trim()
    .max(180)
    .regex(/^https:\/\/[a-zA-Z0-9.-]+(:\d{1,5})?(\/[\w.-]+)*\/?$/)
    .transform((s) => {
      let u: URL;
      try {
        u = new URL(s);
      } catch {
        fail("支付地址无效");
      }
      return (
        u.href.replace(/\/$/, "").replace(/\/submit\.php$/, "") + "/submit.php"
      );
    }),
  pid: z.string().regex(/^\d{1,32}$/),
  kind: z.enum(["alipay", "wxpay"]),
  key: z.string().max(160).default(""),
  live: z.boolean(),
  rank: z.number().int().min(0).max(999),
  bps: z.number().int().min(0).max(10000),
  fixedFen: z.number().int().min(0).max(1000000),
});
const mail = z.object({
  host: z
    .string()
    .trim()
    .max(190)
    .regex(/^[\w.-]+\.[a-zA-Z]{2,}$/),
  port: z.union([z.literal(465), z.literal(587)]),
  username: z.string().min(1).max(190),
  sender: z.string().email().max(190),
  password: z.string().max(512).default(""),
  live: z.boolean(),
});
export async function sendMessage(to: string, subject: string, text: string) {
  const m = await db.mailServer.findUnique({ where: { id: 1 } });
  if (m && !m.live) fail("邮件服务已停用", 503);
  const transport = m
    ? nodemailer.createTransport({
        host: m.host,
        port: m.port,
        secure: m.port === 465,
        requireTLS: true,
        connectionTimeout: 10000,
        greetingTimeout: 10000,
        socketTimeout: 15000,
        auth: { user: m.username, pass: openAccount(m.secret, "smtp") },
        tls: { minVersion: "TLSv1.2", rejectUnauthorized: true },
      })
    : nodemailer.createTransport(required("SMTP_URL"));
  try {
    await transport.sendMail({
      from: m?.sender ?? required("MAIL_FROM"),
      to,
      subject,
      text,
    });
  } catch {
    fail("邮件发送失败，请检查地址、授权码和 TLS 设置", 502);
  } finally {
    transport.close();
  }
}
export async function operations(
  actor: string,
  email: string,
  op: string,
  body: unknown,
) {
  if (op === "mail-test") {
    await sendMessage(
      email,
      "Vela SMTP 测试",
      "管理员测试邮件，来自 " + site(),
    );
    await audit(db, actor, "smtp_test", "mail");
    return { ok: true };
  }
  return tx(async (t) => {
    if (op === "mail-save") {
      const { password, ...cfg } = mail.parse(body);
      const old = await t.mailServer.findUnique({ where: { id: 1 } });
      if (
        !password &&
        (!old ||
          old.host !== cfg.host ||
          old.port !== cfg.port ||
          old.username !== cfg.username)
      )
        fail("新增或更改服务器、账号时必须重新输入授权码");
      const data = {
        ...cfg,
        secret: password ? seal(password, "smtp") : old!.secret,
      };
      await t.mailServer.upsert({
        where: { id: 1 },
        create: { id: 1, ...data },
        update: data,
      });
      await audit(t, actor, "smtp_saved", "mail");
      return { ok: true };
    }
    if (op === "epay-remove") {
      const key = z.object({ id }).parse(body).id;
      await t.epay.update({
        where: { id: key, kind: { in: ["alipay", "wxpay"] } },
        data: { live: false, archived: true },
      });
      await audit(t, actor, "epay_removed", key);
      return { ok: true };
    }
    const { id: key, key: password, ...cfg } = channel.parse(body);
    const old = key ? await t.epay.findUnique({ where: { id: key } }) : null;
    if (
      !password &&
      (!old || old.pid !== cfg.pid || old.gateway !== cfg.gateway)
    )
      fail("首次添加或更换商户时需输入新密钥");
    if (password && (password.length < 8 || /\s/.test(password)))
      fail("请检查商户密钥");
    if (
      key &&
      !(
        await t.epay.updateMany({
          where: { id: key, archived: false, kind: { in: ["alipay", "wxpay"] } },
          data: { live: false, archived: true },
        })
      ).count
    )
      fail("渠道已变更，请刷新", 409);
    const saved = await t.epay.create({
      data: { ...cfg, secret: password ? seal(password, "epay") : old!.secret },
    });
    await audit(t, actor, "epay_saved", saved.id);
    return { id: saved.id };
  });
}
export async function dashboard() {
  const d = new Date(Date.now() + 8 * 3600_000);
  const start =
    Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate()) -
    8 * 3600_000;
  async function revenue(from: number) {
    const r = await db.sale.aggregate({
      where: { state: "PAID", settled: { gte: new Date(from) } },
      _count: true,
      _sum: { totalFen: true, feeFen: true },
    });
    return {
      count: r._count,
      amount: r._sum.totalFen ?? 0,
      fees: r._sum.feeFen ?? 0,
    };
  }
  const [channels, smtp, today, month, total, rewards, paid, review] =
    await Promise.all([
      db.epay.findMany({
        where: { archived: false, kind: { in: ["alipay", "wxpay"] } },
        omit: { secret: true },
        orderBy: { rank: "asc" },
      }),
      db.mailServer.findUnique({ where: { id: 1 }, omit: { secret: true } }),
      revenue(start),
      revenue(start - (d.getUTCDate() - 1) * 86400000),
      revenue(0),
      db.reward.aggregate({ where: { reversed: false }, _sum: { fen: true } }),
      db.payout.aggregate({ where: { state: "PAID" }, _sum: { fen: true } }),
      db.sale.count({ where: { state: "REVIEW" } }),
    ]);
  return {
    channels,
    smtp,
    notify: site() + "/api/payment/epay",
    today,
    month,
    total,
    commission: rewards._sum.fen ?? 0,
    withdrawn: paid._sum.fen ?? 0,
    review,
  };
}
