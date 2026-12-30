import { Prisma } from "@prisma/client";
import { createHash } from "node:crypto";
export function bepusdtSign(fields: Record<string, string | number | boolean | null | undefined>, key: string) {
  const canonical = Object.keys(fields).filter(k => k !== "signature" && fields[k] != null && fields[k] !== "").sort()
    .map(k => k + "=" + String(fields[k])).join("&");
  return createHash("md5").update(canonical + key, "utf8").digest("hex");
}

export function confirmedBeOrder(o: any, expected: { saleId: string; tradeId: string; chain: string; hash: string; token: string; fen: number; amount: string }) {
  try {
    return !!o && o.trade_id === expected.tradeId && o.order_id === expected.saleId &&
      o.trade_type === expected.chain && o.fiat === "CNY" && o.crypto === "USDT" &&
      o.status === 2 && !!o.confirmed_at && Number.isInteger(o.ref_block_num) && o.ref_block_num > 0 &&
      String(o.ref_hash).toLowerCase().replace(/^0x/, "") === expected.hash &&
      o.address === expected.token && new Prisma.Decimal(o.money).mul(100).eq(expected.fen) &&
      new Prisma.Decimal(o.amount).eq(expected.amount) && o.address_locked === false;
  } catch { return false; }
}
