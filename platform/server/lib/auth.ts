import { scrypt } from "node:crypto";
import { SignJWT, jwtVerify } from "jose";
import { getCookie, setCookie, deleteCookie, type H3Event } from "h3";
import type { Member, Purpose } from "@prisma/client";
import { z } from "zod";
import nodemailer from "nodemailer";
import {
  db,
  tx,
  token,
  hash,
  equal,
  fail,
  site,
  derive,
  later,
  now,
  required,
  audit,
  lockMember,
  limit,
} from "./core";
const email = z.string().trim().email().max(220).toLowerCase();
const password = z.string().min(10).max(120);
// 对常见邮箱别名做直接自邀检查。其他邮箱仍需运营侧复核。
function identity(address: string) {
  const at = address.lastIndexOf("@");
  const domain = address
    .slice(at + 1)
    .replace(/^googlemail[.]com$/, "gmail.com");
  let local = address.slice(0, at).split("+")[0]!;
  if (domain === "gmail.com") local = local.replaceAll(".", "");
  return local + "@" + domain;
}
const creds = z.object({ email, password });
const options = () => ({
  httpOnly: true,
  secure: site().startsWith("https:"),
  sameSite: "lax" as const,
  path: "/",
});
const refreshOpts = () => ({ ...options(), path: "/api/auth" });
function digest(pass: string, salt = token(16)): Promise<string> {
  return new Promise((resolve, reject) =>
    scrypt(pass, salt, 64, { N: 32768, maxmem: 67108864 }, (e, k) =>
      e ? reject(e) : resolve(salt + ":" + k.toString("hex")),
    ),
  );
}
async function cookies(
  e: H3Event,
  memberId: string,
  sid: string,
  refresh: string,
  until: Date,
) {
  const jwt = await new SignJWT({ sid })
    .setProtectedHeader({ alg: "HS256" })
    .setIssuer(site())
    .setAudience("vela")
    .setSubject(memberId)
    .setIssuedAt()
    .setExpirationTime("15m")
    .sign(derive("jwt"));
  setCookie(e, "vela", jwt, { ...options(), maxAge: 900 });
  setCookie(e, "vela_refresh", refresh, { ...refreshOpts(), expires: until });
  return { ok: true };
}
export async function principal(e: H3Event) {
  const data = await jwtVerify(getCookie(e, "vela") || "", derive("jwt"), {
    algorithms: ["HS256"],
    issuer: site(),
    audience: "vela",
  }).catch(() => fail("请重新登录", 401));
  if (typeof data.payload.sid !== "string") fail("会话无效", 401);
  const s = await db.login.findUnique({
    where: { id: data.payload.sid },
    include: { member: true },
  });
  if (
    !s ||
    s.revoked ||
    s.until <= now() ||
    s.memberId !== data.payload.sub ||
    s.member.banned ||
    !s.member.verified
  )
    fail("登录已失效", 401);
  return s.member;
}
async function send(m: Member, purpose: Purpose) {
  const code = token(),
    link =
      site() +
      "/auth?mode=" +
      (purpose === "VERIFY" ? "verify" : "reset") +
      "#" +
      code;
  await tx(async (t) => {
    await lockMember(t, m.id);
    await t.mailLink.deleteMany({ where: { memberId: m.id, purpose } });
    await t.mailLink.create({
      data: { memberId: m.id, purpose, hash: hash(code), until: later(1800) },
    });
  });
  if (
    process.env.DEV_MAIL === "true" &&
    /^http:\/\/(localhost|127\.0\.0\.1)(:|$)/.test(site())
  ) {
    console.log("[LOCAL MAIL]", m.email, link);
    return;
  }
  const subject = purpose === "VERIFY" ? "验证你的邮箱" : "重置密码";
  await nodemailer
    .createTransport(required("SMTP_URL"))
    .sendMail({
      from: required("MAIL_FROM"),
      to: m.email,
      subject,
      text: subject + "，链接 30 分钟有效。若非本人操作请忽略。\n" + link,
    });
}
export async function auth(e: H3Event, action: string, input: unknown) {
  const generic = {
    ok: true,
    message: "若地址符合条件，邮件将在几分钟内送达。",
  };
  if (action === "logout" || action === "refresh") {
    const old = getCookie(e, "vela_refresh") || "";
    if (action === "logout") {
      await db.login.updateMany({
        where: { refreshHash: hash(old) },
        data: { revoked: true },
      });
      deleteCookie(e, "vela", options());
      deleteCookie(e, "vela_refresh", refreshOpts());
      return { ok: true };
    }
    const s = await db.login.findUnique({
      where: { refreshHash: hash(old) },
      include: { member: true },
    });
    if (!s || s.revoked || s.until <= now() || s.member.banned)
      fail("请重新登录", 401);
    // 条件更新确保旧刷新令牌只能成功使用一次。
    const fresh = token();
    const updated = await db.login.updateMany({
      where: { id: s.id, refreshHash: hash(old), revoked: false },
      data: { refreshHash: hash(fresh) },
    });
    if (!updated.count) fail("会话已更新", 401);
    return cookies(e, s.memberId, s.id, fresh, s.until);
  }
  if (action === "verify" || action === "reset") {
    const { code, password: pass } = z
      .object({ code: z.string().length(64), password: password.optional() })
      .parse(input);
    const purpose = action === "verify" ? "VERIFY" : "RESET";
    const next =
      purpose === "RESET" ? await digest(password.parse(pass)) : undefined;
    return tx(async (t) => {
      const where = { hash: hash(code) };
      const link = await t.mailLink.findUnique({ where });
      if (!link || link.purpose !== purpose || link.until <= now())
        fail("链接已过期或无效");
      await lockMember(t, link.memberId);
      if (
        !(
          await t.mailLink.deleteMany({
            where: { ...where, until: { gt: now() } },
          })
        ).count
      )
        fail("链接已使用");
      await t.member.update({
        where: { id: link.memberId },
        data: next ? { digest: next } : { verified: now() },
      });
      if (next)
        await t.login.updateMany({
          where: { memberId: link.memberId },
          data: { revoked: true },
        });
      await audit(t, link.memberId, action, link.memberId);
      return { ok: true };
    });
  }
  const address = z.object({ email }).parse(input).email;
  await limit(e, "mail:" + hash(address), 8, 600);
  const m = await db.member.findUnique({ where: { email: address } });
  if (action === "register") {
    const p = creds
      .extend({ invite: z.string().trim().max(32).optional() })
      .parse(input);
    if (m) return generic;
    const parent = p.invite
      ? await db.member.findUnique({ where: { inviteCode: p.invite } })
      : null;
    if (
      p.invite &&
      (!parent ||
        parent.banned ||
        !parent.verified ||
        identity(parent.email) === identity(address))
    )
      fail("邀请码不可用");
    const user = await db.member.create({
      data: {
        email: address,
        digest: await digest(p.password),
        inviteCode: token(9),
        sponsorId: parent?.id,
      },
    });
    await send(user, "VERIFY");
    return generic;
  }
  if (action === "forgot" || action === "resend") {
    if (m && !m.banned && (action === "forgot" ? m.verified : !m.verified))
      await send(m, action === "forgot" ? "RESET" : "VERIFY");
    return generic;
  }
  if (action === "login") {
    const pass = creds.parse(input).password;
    const candidate = await digest(pass, m?.digest.split(":")[0]);
    if (!m || !equal(candidate, m.digest) || m.banned)
      fail("邮箱或密码错误，或账号已停用", 403);
    if (!m.verified) fail("请先验证邮箱，可选择重新发送");
    const fresh = token();
    const login = await tx(async (t) => {
      await lockMember(t, m.id);
      const current = await t.member.findUniqueOrThrow({ where: { id: m.id } });
      if (current.banned || current.digest !== candidate)
        fail("账号已更新，请重试", 403);
      await audit(t, m.id, "login", m.id);
      return t.login.create({
        data: {
          memberId: m.id,
          refreshHash: hash(fresh),
          until: later(30 * 86400),
        },
      });
    });
    return cookies(e, m.id, login.id, fresh, login.until);
  }
  fail("无此操作", 404);
}
