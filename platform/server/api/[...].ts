import { beOperations } from "../lib/bepusdt";
import { dashboard, operations } from "../lib/operations";
import { z, ZodError } from "zod";
import {
  defineEventHandler,
  getHeader,
  getQuery,
  getRouterParam,
  readRawBody,
  setHeader,
} from "h3";
import { site, fail, limit } from "../lib/core";
import { principal, auth } from "../lib/auth";
import { purchase, callback } from "../lib/payment";
import { account, catalog, withdraw, checkout } from "../lib/account";
import { helpdesk } from "../lib/helpdesk";
import { desktop, devices, sync, subscription } from "../lib/network";
import { enroll, installer } from "../lib/enrollment";
import { administer, report, nodeStatus } from "../lib/admin";
export default defineEventHandler(async (e) => {
  setHeader(e, "Cache-Control", "private, no-store");
  setHeader(e, "X-Content-Type-Options", "nosniff");
  setHeader(e, "Referrer-Policy", "no-referrer");
  try {
    const path = getRouterParam(e, "_") || "";
    const [area, action = "", extra] = path.split("/");
    if (extra !== undefined || !["GET", "POST"].includes(e.method))
      fail("无此接口", 404);
    const post = e.method === "POST";
    const enrollment = path === "enroll" || path === "enroll/check";
    const hook = area === "payment" || area === "sync" || enrollment;
    if (enrollment) await limit(e, "enroll", 30);
    await limit(
      e,
      area === "auth" ? "auth" : hook ? "service" : "api",
      area === "auth" ? 35 : hook ? 600 : 240,
    );
    if (post && !hook && getHeader(e, "origin") !== site())
      fail("请求来源不匹配", 403);
    const max = area === "sync" ? 1048576 : 65536;
    if (Number(getHeader(e, "content-length")) > max) fail("请求太大", 413);
    const raw = post ? (await readRawBody(e, "utf8")) || "{}" : "{}";
    if (Buffer.byteLength(raw) > max) fail("请求太大", 413);
    if (path === "payment/epay") {
      setHeader(e, "Content-Type", "text/plain; charset=utf-8");
      return await callback(
        e,
        action,
        post ? raw : (e.node.req.url || "").split("?")[1] || "",
      );
    }
    if (area === "payment" && post) {
      if (action === "bepusdt") setHeader(e, "Content-Type", "text/plain; charset=utf-8");
      return await callback(e, action, raw);
    }
    if (post && !getHeader(e, "content-type")?.startsWith("application/json"))
      fail("仅接受 JSON", 415);
    const body = JSON.parse(raw);
    if (!body || Array.isArray(body) || typeof body !== "object")
      fail("请求体需为对象");
    if (enrollment && post)
      return await enroll(e, body, path === "enroll/check");
    if (path === "node-installer" && !post) {
      setHeader(e, "Content-Type", "text/plain; charset=utf-8");
      return await installer();
    }
    if (path === "sync" && post) return await sync(e, body);
    if (area === "subscribe" && !post) return await subscription(e, action);
    if (area === "auth" && post) return await auth(e, action, body);
    const q = getQuery(e),
      page = z.coerce
        .number()
        .int()
        .min(1)
        .max(100000)
        .parse(q.page || 1);
    const route = async () => {
      if (!post && path === "public") return catalog();
      if (!post && path === "checkout") return checkout(String(q.id || ""));
      const m = await principal(e);
      if (area === "tickets") {
        if (post && action === "create") await limit(e, "ticket:" + m.id, 5);
        return helpdesk(m, action, post, body, page);
      }
      if (!post && path === "desktop") return desktop(m.id);
      if (post && path === "desktop/profile") return desktop(m.id, body);
      if (!post && path === "user") return account(m, page);
      if (post && path === "order") return purchase(m, body);
      if (post && path === "invite/withdraw") return withdraw(m, body);
      if (post && area === "device" && action !== "rotate-all")
        return devices(m.id, m.id, action, body);
      if (area === "admin") {
        if (m.role !== "ADMIN") fail("仅限管理员", 403);
        if (!post && action === "operations") return dashboard();
        if (action === "bepusdt-status" && !post) return beOperations(m.id, "status", {});
        if (post && action.startsWith("bepusdt-") && action !== "bepusdt-status") return beOperations(m.id, action.slice(8), body);
        if (
          post &&
          ["epay-save", "epay-remove", "mail-save", "mail-test"].includes(
            action,
          )
        ) {
          if (action === "mail-test") await limit(e, "smtp:" + m.id, 3, 600);
          return operations(m.id, m.email, action, body);
        }
        if (!post && path === "admin/nodes") return nodeStatus();
        if (!post && path === "admin")
          return report(
            page,
            z
              .string()
              .max(150)
              .parse(q.search || ""),
          );
        if (post) return administer(m.id, action, body);
      }
      fail("接口不存在", 404);
    };
    return JSON.parse(
      JSON.stringify(await route(), (_, v) =>
        typeof v === "bigint" ? v.toString() : v,
      ),
    );
  } catch (err: any) {
    if (err instanceof ZodError)
      fail("请检查字段 " + err.issues[0]?.path.join(".") + " 的格式或长度");
    if (err instanceof SyntaxError) fail("数据格式错误");
    if (err.statusCode && err.statusMessage === "Request rejected") throw err;
    if (err.code === "P2002") fail("记录已存在或已处理", 409);
    if (err.code === "P2025") fail("未找到记录", 404);
    console.error("request failed", err.code || err.name);
    fail("服务器处理失败", 500);
  }
});
