import { createHash } from "node:crypto";
import type { Epay, Sale } from "@prisma/client";
import { z } from "zod";
import { db, equal, fail, openAccount, site, id } from "./core";

// EPay classic submit.php. Never trust browser return_url as a payment signal.
function sign(fields: Record<string, string>, profile: Epay) {
  const canonical = Object.keys(fields)
    .filter((k) => k !== "sign" && k !== "sign_type" && fields[k] !== "")
    .sort()
    .map((k) => k + "=" + fields[k])
    .join("&");
  return createHash("md5")
    .update(canonical + openAccount(profile.secret, "epay"), "utf8")
    .digest("hex");
}
export function epayInvoice(s: Sale, profile: Epay) {
  const fields = {
    pid: profile.pid,
    type: profile.kind,
    out_trade_no: s.id,
    name: "Vela-" + s.months + "M",
    money: (s.totalFen / 100).toFixed(2),
    notify_url: site() + "/api/payment/epay",
    return_url: site() + "/account?tab=orders",
  };
  const qs = new URLSearchParams({
    ...fields,
    sign_type: "MD5",
    sign: sign(fields, profile),
  });
  return { remoteId: "ep:" + s.id, payUrl: profile.gateway + "?" + qs };
}
export async function verifyEpay(raw: string) {
  if (raw.length > 8192) fail("通知过长");
  const fields: Record<string, string> = Object.create(null);
  for (const [k, v] of new URLSearchParams(raw)) {
    if (!/^[a-zA-Z0-9_]+$/.test(k) || k in fields || /[&\x00-\x1f]/.test(v))
      fail("通知格式错误");
    fields[k] = v;
  }
  const saleId = id.parse(fields.out_trade_no);
  const sale = await db.sale.findUnique({
    where: { id: saleId },
    include: { epay: true },
  });
  const ep = sale?.epay;
  if (
    !ep ||
    !["alipay", "wxpay"].includes(ep.kind) ||
    sale?.id !== saleId ||
    fields.sign_type !== "MD5" ||
    !equal(sign(fields, ep), (fields.sign || "").toLowerCase())
  )
    fail("签名无效", 401);
  if (
    fields.pid !== ep.pid ||
    fields.type !== ep.kind ||
    fields.trade_status !== "TRADE_SUCCESS"
  )
    fail("交易渠道或状态错误", 409);
  const trade = z
    .string()
    .regex(/^[a-zA-Z0-9_-]{1,96}$/)
    .parse(fields.trade_no);
  const [whole, cents = ""] = z
    .string()
    .regex(/^\d{1,9}(\.\d{1,2})?$/)
    .parse(fields.money)
    .split(".");
  const fen = Number(whole) * 100 + Number(cents.padEnd(2, "0"));
  return {
    saleId,
    remote: "ep:" + saleId,
    trade: "ep:" + ep.pid + ":" + trade,
    fen,
    epayId: ep.id,
  };
}
