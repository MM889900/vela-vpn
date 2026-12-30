import { Prisma, type Epay, type Sale } from "@prisma/client";
import { z } from "zod";
import { audit, db, equal, fail, id, openAccount, seal, site, tx } from "./core";
import { bepusdtSign, confirmedBeOrder } from "./bepusdt-sign";
const root = "http://bepusdt:8080";
const chains = z.enum(["usdt.trc20", "usdt.bep20"]);
type Chain = z.infer<typeof chains>;
export const beKinds = ["usdt.trc20", "usdt.bep20"];
export const isBe = (kind: string) => beKinds.includes(kind);
export const beEnabled = () => process.env.OLVU_BEPUSDT_ENABLED === "true";
const addressOk = (chain: string, address: string) => chain === "usdt.trc20" ? /^T[1-9A-HJ-NP-Za-km-z]{33}$/.test(address) : /^0x[a-fA-F0-9]{40}$/.test(address);
const tradeOk = (v: string) => /^[A-Za-z0-9_-]{8,96}$/.test(v);
const credentials = z.object({ username: z.string().regex(/^[A-Za-z0-9._-]{1,64}$/), password: z.string().min(8).max(128), secure: z.string().regex(/^\/[a-zA-Z0-9_-]{6,64}$/) });
type Cred = z.infer<typeof credentials>;
let session: { cookie: string; token: string; until: number } | undefined;
let loginPending: Promise<NonNullable<typeof session>> | undefined;
async function request(path: string, init: RequestInit = {}) {
  if (!beEnabled()) fail("内置 USDT 服务未部署", 503);
  try { return await fetch(root + path, { ...init, redirect: "manual", signal: AbortSignal.timeout(12000) }); }
  catch { fail("内置 USDT 网关不可达", 503); }
}
async function login(c: Cred) {
  const res = await request(c.secure);
  const cookie = (res.headers.get("set-cookie") || "").match(/(?:^|,\s*)(session=[^;,\s]+)/)?.[1];
  if (res.status !== 302 || !cookie) fail("网关安全入口无效", 502);
  const response = await request("/api/auth/login", { method: "POST", headers: { cookie, "content-type": "application/json" }, body: JSON.stringify({ username: c.username, password: c.password }) });
  const j: any = await response.json();
  if (!response.ok || j.code !== 200 || typeof j.data?.token !== "string") fail("网关管理员认证失败", 502);
  return { cookie, token: j.data.token as string, until: Date.now() + 20 * 3600_000 };
}
async function getSession() {
  if (session && session.until > Date.now()) return session;
  if (!loginPending) loginPending = (async () => {
    const row = await db.bepusdtAdmin.findUnique({ where: { id: 1 } });
    if (!row) fail("请先初始化 USDT 网关", 503);
    session = await login(credentials.parse(JSON.parse(openAccount(row.secret, "bepusdt-admin"))));
    return session;
  })().finally(() => { loginPending = undefined; });
  return loginPending;
}
async function admin(path: string, body: unknown, retry = true): Promise<any> {
  const auth = await getSession();
  const res = await request(path, { method: "POST", headers: { cookie: auth.cookie, Authorization: auth.token, "content-type": "application/json" }, body: JSON.stringify(body) });
  if (res.status === 403 && retry) { session = undefined; return admin(path, body, false); }
  const j: any = await res.json();
  if ((j.code === 403 || j.code === 401) && retry) { session = undefined; return admin(path, body, false); }
  if (!res.ok || j.code !== 200) fail("USDT 网关操作失败", 502);
  return j;
}
async function config(key: string) { return (await admin("/api/conf/get", { key })).data?.value; }
const listBody = { page: 1, size: 100, sort: "desc" };
async function wallets(chain: Chain) { return (await admin("/api/wallet/list", { ...listBody, trade_type: chain })).data || []; }
async function apiKey() { return z.string().regex(/^[a-fA-F0-9]{32}$/).parse(await config("api_auth_token")); }
let setupPending: Promise<void> | undefined;
async function setup(input: unknown) {
  if (setupPending) return setupPending;
  setupPending = (async () => {
    const saved = await db.bepusdtAdmin.findUnique({ where: { id: 1 } });
    if (saved) fail("网关已经初始化，请直接刷新", 409);
    const provided = z.object({ username: z.string().optional(), password: z.string().optional(), secure: z.string().optional() }).parse(input);
    let c: Cred;
    if (provided.username || provided.password || provided.secure) c = credentials.parse(provided);
    else {
      const page = await request("/");
      const html = await page.text();
      function field(name: string) { return html.match(new RegExp('id="' + name + '">([^<]+)</div>'))?.[1]?.trim(); }
      c = credentials.parse({ username: field("username"), password: field("password"), secure: field("secure") });
    }
    const auth = await login(c);
    await db.bepusdtAdmin.create({ data: { id: 1, secret: seal(JSON.stringify(c), "bepusdt-admin") } });
    session = auth;
    // 固定金额精确匹配，绝不启用地址独占模式。
    await admin("/api/conf/set", { key: "payment_match_mode", value: "classic" });
    await admin("/api/conf/set", { key: "block_offset_confirm", value: "1" });
  })().finally(() => { setupPending = undefined; });
  return setupPending;
}
export async function beOperations(actor: string, op: string, input: unknown) {
  if (op === "setup") { await setup(input); await audit(db, actor, "bepusdt_setup", "USDT"); return { ok: true }; }
  if (op === "status") {
    const configured = !!(await db.bepusdtAdmin.findUnique({ where: { id: 1 } }));
    const profiles = await db.epay.findMany({ where: { kind: { in: beKinds }, archived: false }, omit: { secret: true } });
    if (!beEnabled() || !configured) return { available: beEnabled(), configured, profiles, wallets: [], orders: [] };
    const [tron, bsc, orders, rates] = await Promise.all([wallets("usdt.trc20"), wallets("usdt.bep20"), admin("/api/order/list", { page: 1, size: 30, sort: "desc" }), admin("/api/rate/list", { page: 1, size: 1, sort: "desc", fiat: "CNY", crypto: "USDT" })]);
    return { available: true, configured, profiles, rate: rates.data?.[0]?.rate || null, rateUpdated: rates.data?.[0]?.created_at || null, wallets: [...tron, ...bsc], orders: (orders.data || []).filter((o: any) => isBe(o.trade_type)).map((o: any) => ({ id: o.id, order_id: o.order_id, trade_id: o.trade_id, trade_type: o.trade_type, amount: o.amount, money: o.money, status: o.status, ref_hash: o.ref_hash, notify_state: o.notify_state })) };
  }
  if (op === "wallet-add") {
    const p = z.object({ chain: chains, address: z.string().trim().max(64) }).parse(input);
    if (!addressOk(p.chain, p.address)) fail("收款地址与网络不匹配");
    await admin("/api/wallet/add", { address: p.address, trade_type: p.chain, name: "OLVU" });
  } else if (op === "wallet-toggle") {
    const p = z.object({ id: z.number().int().positive(), live: z.boolean() }).parse(input);
    if (!p.live) {
      const walletList = [...await wallets("usdt.trc20"), ...await wallets("usdt.bep20")];
      const w = walletList.find((x: any) => x.id === p.id);
      if (!w) fail("收款地址不存在", 404);
      const pending = await db.sale.count({ where: { payUrl: w.address, state: "PENDING", epay: { kind: w.trade_type } } });
      if (pending) fail("此地址尚有待付款订单，订单结束后再停用");
    }
    await admin("/api/wallet/mod", { id: p.id, status: p.live ? 1 : 0 });
  } else if (op === "method") {
    const p = z.object({ chain: chains, live: z.boolean() }).parse(input);
    let key: string | undefined;
    if (p.live) {
      if (!(await wallets(p.chain)).some((w: any) => w.status === 1)) fail("请先启用该网络的收款地址");
      if (await config("payment_match_mode") !== "classic") fail("网关必须使用精确匹配模式");
      if (await config("block_offset_confirm") !== "1") await admin("/api/conf/set", { key: "block_offset_confirm", value: "1" });
      const rate = (await admin("/api/rate/list", { page:1, size:1, sort:"desc", fiat:"CNY", crypto:"USDT" })).data?.[0]?.rate;
      if (!rate || !new Prisma.Decimal(rate).gt(0)) fail("请先同步 USDT 汇率");
      key = await apiKey();
    }
    await tx(async t => {
      await t.$queryRaw`SELECT id FROM BepusdtAdmin WHERE id=1 FOR UPDATE`;
      await t.epay.updateMany({ where: { kind: p.chain, archived: false }, data: { live: false, archived: true } });
      if (p.live && key) await t.epay.create({ data: { label: p.chain === "usdt.trc20" ? "USDT · TRC20" : "USDT · BEP20", kind: p.chain, gateway: root, pid: "bepusdt", secret: seal(key, "epay"), live: true, rank: 20, bps: 0, fixedFen: 0 } });
    });
  } else if (op === "provider-key") {
    const p = z.object({ provider: z.enum(["trongrid", "coingecko"]), key: z.string().trim().max(500).regex(/^[a-zA-Z0-9_,.-]*$/) }).parse(input);
    await admin("/api/conf/set", { key: p.provider === "trongrid" ? "rpc_endpoint_tron_grid_api_key" : "rate_sync_coingecko_api_key", value: p.key });
  } else if (op === "sync-rate") {
    await admin("/api/rate/sync", {});
  } else if (op === "retry") {
    const p = z.object({ id: z.number().int().positive() }).parse(input);
    await admin("/api/order/manual_notify", { id: p.id });
  } else fail("未知 USDT 操作", 404);
  await audit(db, actor, "bepusdt_" + op, "USDT");
  return { ok: true };
}
export async function beInvoice(s: Sale, profile: Epay) {
  const chain = chains.parse(profile.kind);
  if (s.totalFen <= 0) fail("订单金额无效");
  const fields = { order_id: s.id, amount: s.totalFen / 100, fiat: "CNY", trade_type: chain, name: "OLVU-" + s.months + "M", notify_url: site() + "/api/payment/bepusdt", redirect_url: site() + "/account?tab=orders", timeout: 1800 };
  const response = await request("/api/v1/order/create-transaction", { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify({ ...fields, signature: bepusdtSign(fields, openAccount(profile.secret, "epay")) }) });
  const j: any = await response.json(), r = j.data;
  if (!response.ok || j.status_code !== 200 || !r || r.order_id !== s.id || r.fiat !== "CNY" || r.trade_type !== chain || Number(r.status) !== 1 || !tradeOk(r.trade_id) || !addressOk(chain, r.token) || !new Prisma.Decimal(r.amount).mul(100).eq(s.totalFen) || !new Prisma.Decimal(r.actual_amount).gt(0)) fail("USDT 订单返回不匹配", 502);
  return { remoteId: "be:" + chain + ":" + r.trade_id, cryptoAmount: new Prisma.Decimal(r.actual_amount), payUrl: r.token as string, deadline: new Date(Date.now() + Math.min(1800, z.number().int().positive().parse(r.expiration_time)) * 1000) };
}
export async function beVerify(raw: string) {
  const r = z.object({ trade_id: z.string().refine(tradeOk), order_id: id, amount: z.number(), actual_amount: z.string(), token: z.string(), block_transaction_id: z.string(), signature: z.string().regex(/^[a-fA-F0-9]{32}$/), status: z.number().int() }).strict().parse(JSON.parse(raw));
  const sale = await db.sale.findUnique({ where: { id: r.order_id }, include: { epay: true } });
  if (!sale?.epay || !isBe(sale.epay.kind) || sale.channel !== "USDT" || !equal(bepusdtSign(r, openAccount(sale.epay.secret, "epay")), r.signature.toLowerCase())) fail("USDT 签名无效", 401);
  if (r.status !== 2) return null;
  const chain = chains.parse(sale.epay.kind);
  const remote = "be:" + chain + ":" + r.trade_id;
  if (!sale.remoteId) fail("渠道编号尚在同步", 503);
  const hash = r.block_transaction_id.toLowerCase().replace(/^0x/, "");
  if (sale.remoteId !== remote || !/^[a-f0-9]{64}$/.test(hash) || !sale.cryptoAmount?.eq(r.actual_amount) || sale.payUrl !== r.token || !new Prisma.Decimal(r.amount).mul(100).eq(sale.totalFen)) fail("USDT 交易信息不匹配", 409);
  const orders = (await admin("/api/order/list", { ...listBody, trade_id: r.trade_id })).data || [];
  const o = orders.find((x: any) => x.trade_id === r.trade_id);
  if (!confirmedBeOrder(o, { saleId: sale.id, tradeId: r.trade_id, chain, hash, token: r.token, fen: sale.totalFen, amount: r.actual_amount })) fail("网关链上确认信息不匹配", 409);
  const confirmedAt = typeof o.confirmed_at === "string" && /T.*(?:Z|[+-]\d{2}:\d{2})$/i.test(o.confirmed_at) ? new Date(o.confirmed_at) : null;
  const verifiedPaidAt = confirmedAt && Number.isFinite(+confirmedAt) ? confirmedAt : undefined;
  return { saleId: sale.id, epayId: sale.epayId, remote, trade: "be:" + chain + ":" + hash, verifiedPaidAt, valid: (s: Sale) => s.channel === "USDT" && s.epayId === sale.epayId && s.totalFen === sale.totalFen && !!s.cryptoAmount?.eq(r.actual_amount) && s.payUrl === r.token };
}
