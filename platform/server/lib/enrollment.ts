import {policy} from "./protocols";
import { z } from "zod";
import { getHeader, type H3Event } from "h3";
import {
  audit,
  db,
  fail,
  hash,
  later,
  now,
  site,
  token,
  tx,
  type Tx,
} from "./core";

// Only these fixed public installer files are bundled. No host configuration or secrets.
// The installer port argument is a legacy node-registration identity (DB unique key);
// no WireGuard service or UDP listener is installed for it.
export async function installer() {
  const assets = useStorage("assets:gateway");
  const lines = [
    "#!/bin/bash",
    "set -euo pipefail",
    'cd -- "$(dirname -- "$0")"',
  ];
  for (const name of ["setup.sh", "agent.py", "enroll.py","managed.sh","enable-proxy.sh","multiprotocol.py"]) {
    const raw = await assets.getItemRaw<Buffer>(name);
    if (!raw?.length) fail("安装包缺少 " + name, 503);
    const encoded = Buffer.from(raw).toString("base64");
    lines.push("printf '%s' '" + encoded + "' | base64 -d > " + name);
  }
  lines.push('if [[ "${1:-}" == --upgrade || $# -eq 5 ]]; then exec bash managed.sh "$@"; fi');
  lines.push('exec bash setup.sh --auto "$@"');
  return lines.join("\n") + "\n";
}

const destination = z.object({
  name: z.string().trim().min(1).max(60),
  host: z
    .string()
    .trim()
    .toLowerCase()
    .max(190)
    .refine((s) =>
      /^\d+(\.\d+){3}$/.test(s)
        ? z.ipv4().safeParse(s).success && !/^(0|127)\./.test(s)
        : /^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z][a-z0-9-]{0,62}$/.test(
            s,
          ),
    ),
  port: z.number().int().min(1).max(65535),
  tier: z.number().int().min(1).max(99),
});

export async function issue(t: Tx, body: unknown, id?: string) {
  const origin = site();
  if (!/^https:\/\/[a-zA-Z0-9.-]+(:\d+)?$/.test(origin))
    fail("请先为正式版配置可从节点访问的 HTTPS 站点");
  const data = id
    ? destination.parse(
        await t.gatewayInvite.findUniqueOrThrow({ where: { id } }),
      )
    : destination.parse(body);
  const saved=id?(await t.gatewayInvite.findUniqueOrThrow({where:{id}})).protocolPolicy:null;
  const config=id?(saved?policy.parse(JSON.parse(saved)):null):z.object({config:policy.optional()}).parse(body).config;
  const { host, port } = data;
  const tls=new URL(origin).hostname;
  if(config && !/^[a-zA-Z0-9.-]+$/.test(tls)) fail("请使用 HTTPS 域名");
  if (await t.gateway.findUnique({ where: { host_port: { host, port } } }))
    fail("这个地址和端口已注册，请检查节点列表", 409);
  const code = token(),
    expiresAt = later(900);
  const values = { protocolPolicy:config?JSON.stringify(config):null,codeHash: hash(code), expiresAt };
  if (!id)
    await t.gatewayInvite.deleteMany({
      where: { host, port, expiresAt: { lte: now() } },
    });
  const invite = id
    ? await t.gatewayInvite.update({ where: { id }, data: values })
    : await t.gatewayInvite.create({ data: { ...data, ...values } });
  // The administrator receives a pinned download digest. Never put the ticket in the URL.
  const digest = hash(await installer());
  const command = [
    "( set -eu",
    "umask 077",
    "d=$(mktemp -d)",
    "trap 'rm -rf -- \"$d\"' EXIT",
    'curl -qfsS --max-time 60 --proto "=https" -o "$d/install" ' +
      origin +
      "/api/node-installer",
    "printf '%s  %s\\n' " + digest + ' "$d/install" | sha256sum -c -',
    "printf '%s\\n' '" +
      code +
      '\' | bash "$d/install" ' +
      origin +
      " " +
      port + (config?" "+tls+" "+config.vlessPort+" "+config.ssPort:"") +
      " )",
  ].join("; ");
  return { id: invite.id, command, expiresAt, name: data.name, port };
}

const request = z
  .object({
    port: destination.shape.port,
    publicKey: z
      .string()
      .regex(/^[A-Za-z0-9+/]{43}=$/)
      .refine((v) => {
        const b = Buffer.from(v, "base64");
        return b.toString("base64") === v && b.some((x) => x !== 0);
      }),
    secretHash: z.string().regex(/^[0-9a-f]{64}$/),
  })
  .strict();

export async function enroll(e: H3Event, body: unknown, check: boolean) {
  const auth = getHeader(e, "authorization") || "";
  const denied = (): never => fail("安装码无效、已使用或已过期", 401);
  if (!/^Bearer [a-f0-9]{64}$/.test(auth)) return denied();
  const codeHash = hash(auth.slice(7));
  const pending = await db.gatewayInvite.findUnique({ where: { codeHash } });
  if (!pending || pending.expiresAt <= now()) return denied();
  if (check) return { port: pending.port };
  const data = request.parse(body);
  if (data.port !== pending.port || data.secretHash === codeHash)
    fail("节点配置不匹配");
  return tx(async (t) => {
    // A concurrent reissue, revocation or second redemption cannot pass this delete.
    const taken = await t.gatewayInvite.deleteMany({
      where: { id: pending.id, codeHash, expiresAt: { gt: now() } },
    });
    if (taken.count !== 1) return denied();
    const { host, tier, name } = pending;
    const g = await t.gateway.create({
      data: { ...data, host, tier, name, live: true,protocolPolicy:pending.protocolPolicy?JSON.stringify({...policy.parse(JSON.parse(pending.protocolPolicy)),revision:token()}):null },
    });
    await audit(t, null, "node-enrolled", g.id);
    return { id: g.id, port: g.port, publicKey: g.publicKey };
  });
}
