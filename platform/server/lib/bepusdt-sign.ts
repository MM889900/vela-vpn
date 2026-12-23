import { createHash } from "node:crypto";
export function bepusdtSign(fields: Record<string, string | number | boolean | null | undefined>, key: string) {
  const canonical = Object.keys(fields).filter(k => k !== "signature" && fields[k] != null && fields[k] !== "").sort()
    .map(k => k + "=" + String(fields[k])).join("&");
  return createHash("md5").update(canonical + key, "utf8").digest("hex");
}
