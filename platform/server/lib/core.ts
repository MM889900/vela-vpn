import { PrismaClient, Prisma } from "@prisma/client";
import {
  createHash,
  createHmac,
  randomBytes,
  timingSafeEqual,
  createCipheriv,
  createDecipheriv,
} from "node:crypto";
import { getHeader, type H3Event } from "h3";
import { z } from "zod";
export const db = new PrismaClient();
export type Tx = Prisma.TransactionClient;
export const now = () => new Date();
export const later = (seconds: number) => new Date(Date.now() + seconds * 1000);
export const token = (bytes = 32) => randomBytes(bytes).toString("hex");
export const hash = (value: string) =>
  createHash("sha256").update(value).digest("hex");
export function fail(message: string, statusCode = 400): never {
  throw createError({
    statusCode,
    statusMessage: "Request rejected",
    data: { message },
  });
}
export function required(name: string) {
  const v = process.env[name];
  if (!v) fail("服务尚未配置 " + name, 503);
  return v;
}
export function site() {
  const url = new URL(required("SITE_URL"));
  if (
    url.protocol !== "https:" &&
    !["localhost", "127.0.0.1"].includes(url.hostname)
  )
    fail("站点需要 HTTPS", 503);
  return url.origin;
}
export function derive(purpose: string) {
  const k = required("MASTER_KEY");
  if (!/^[a-f0-9]{64}$/i.test(k))
    fail("MASTER_KEY 必须为 32 字节随机十六进制密钥", 503);
  return createHmac("sha256", Buffer.from(k, "hex")).update(purpose).digest();
}
export function equal(a: string, b: string) {
  return (
    a.length > 0 &&
    Buffer.byteLength(a) === Buffer.byteLength(b) &&
    timingSafeEqual(Buffer.from(a), Buffer.from(b))
  );
}
export function seal(s: string, purpose = "payout") {
  const iv = randomBytes(12),
    c = createCipheriv("aes-256-gcm", derive(purpose), iv);
  return Buffer.concat([
    iv,
    c.update(s, "utf8"),
    c.final(),
    c.getAuthTag(),
  ]).toString("base64");
}
export function openAccount(s: string, purpose = "payout") {
  const b = Buffer.from(s, "base64"),
    d = createDecipheriv("aes-256-gcm", derive(purpose), b.subarray(0, 12));
  d.setAuthTag(b.subarray(-16));
  return Buffer.concat([d.update(b.subarray(12, -16)), d.final()]).toString();
}
export const id = z.string().cuid();
export const fen = z.number().int().min(1).max(100000000);
export const settings = () =>
  db.settings.findUniqueOrThrow({ where: { id: 1 } });
export const audit = (
  tx: Tx,
  actorId: string | null,
  action: string,
  target: string,
) => tx.audit.create({ data: { actorId, action, target } });
export const lockMember = (tx: Tx, member: string) =>
  tx.$queryRaw(Prisma.sql`SELECT id FROM Member WHERE id=${member} FOR UPDATE`);
export async function tx<T>(fn: (t: Tx) => Promise<T>) {
  for (let i = 0; ; i++) {
    try {
      return await db.$transaction(fn, {
        isolationLevel: "ReadCommitted",
        timeout: 15000,
      });
    } catch (err: any) {
      if (err.code !== "P2034" || i >= 2) throw err;
    }
  }
}
export async function limit(e: H3Event, scope: string, max: number, span = 60) {
  const ip =
    (process.env.TRUST_EDGE === "true" ? getHeader(e, "x-real-ip") : null) ||
    e.node.req.socket.remoteAddress ||
    "local";
  const bucket = hash(
    ip + "|" + scope + "|" + Math.floor(Date.now() / 1000 / span),
  );
  await db.$executeRaw`INSERT INTO Throttle (bucket,hits,until) VALUES (${bucket},1,${later(span + 1)}) ON DUPLICATE KEY UPDATE hits=hits+1`;
  if ((await db.throttle.findUniqueOrThrow({ where: { bucket } })).hits > max)
    fail("请求频繁，请稍后再试", 429);
}
export function addMonths(date: Date, n: number) {
  const next = new Date(date);
  next.setUTCDate(1);
  next.setUTCMonth(next.getUTCMonth() + n);
  const end = new Date(next);
  end.setUTCMonth(end.getUTCMonth() + 1, 0);
  next.setUTCDate(Math.min(date.getUTCDate(), end.getUTCDate()));
  return next;
}
export async function cleanup() {
  await Promise.all([
    db.sale.updateMany({
      where: { deadline: { lt: now() }, state: "PENDING" },
      data: { state: "EXPIRED" },
    }),
    db.gatewayInvite.deleteMany({ where: { expiresAt: { lt: now() } } }),
    db.throttle.deleteMany({ where: { until: { lt: now() } } }),
    db.mailLink.deleteMany({ where: { until: { lt: now() } } }),
    db.login.deleteMany({ where: { until: { lt: now() } } }),
    db.report.deleteMany({ where: { created: { lt: later(-7 * 86400) } } }),
  ]);
}
