import {runtime,aggregate} from "./protocols";
import { createPrivateKey, createPublicKey } from "node:crypto";
import { getHeader, getQuery, setHeader, type H3Event } from "h3";
import { z } from "zod";
import type { Device, Access, Gateway } from "@prisma/client";
import {
  db,
  tx,
  now,
  later,
  hash,
  token,
  fail,
  site,
  derive,
  lockMember,
  audit,
} from "./core";
const address = (id: number) =>
  "10." +
  (96 + Math.floor((id + 1) / 65536)) +
  "." +
  (((id + 1) >> 8) & 255) +
  "." +
  ((id + 1) & 255);
function credentials(nonce: string) {
  const key = derive("device:" + nonce);
  key[0] = key[0]! & 248;
  key[31] = (key[31]! & 127) | 64;
  const privateKey = createPrivateKey({
    key: Buffer.concat([
      Buffer.from("302e020100300506032b656e04220420", "hex"),
      key,
    ]),
    type: "pkcs8",
    format: "der",
  });
  const publicKey = createPublicKey(privateKey)
    .export({ type: "spki", format: "der" })
    .subarray(-32)
    .toString("base64");
  const secret = derive("link:" + nonce).toString("hex");
  return { privateKey: key.toString("base64"), publicKey, secret };
}
const accessible = (a: Access | null) =>
  a && !a.suspended && a.until > now() && a.used < a.quota;
export function link(d: Device) {
  return site() + "/api/subscribe/" + credentials(d.nonce).secret;
}
function newDevice() {
  const nonce = token(),
    { publicKey, secret } = credentials(nonce);
  return { nonce, publicKey, tokenHash: hash(secret) };
}
// Identity name is immutable so a display-name edit cannot break existing clients.
const cleanText = (max: number) => z.string().trim().min(1).max(max).regex(/^[^\u0000-\u001f\u007f]+$/);
const reportedDevice = z.object({
  platform: z.enum(["WINDOWS", "ANDROID", "IOS", "MACOS", "LINUX"]),
  model: cleanText(100),
  clientVersion: cleanText(40),
});
export function deviceSummary(d: Device) {
  return {
    id: d.id, name: d.name, label: d.label, displayName: d.label || d.name,
    platform: d.platform, model: d.model, clientVersion: d.clientVersion,
    paused: d.paused, created: d.created, seen: d.seen, lastClientAt: d.lastClientAt,
  };
}
// Authenticated management endpoint; never returns keys or subscription URLs.
export async function deviceList(memberId: string) {
  const a = await db.access.findUnique({
    where: { memberId }, include: { devices: { orderBy: { id: "asc" } } },
  });
  return {
    deviceManagement: 1, slots: a?.slots || 0, active: Boolean(accessible(a)),
    devices: a?.devices.map(deviceSummary) || [],
  };
}
export async function devices(
  memberId: string,
  actor: string,
  action: string,
  body: unknown,
) {
  return tx(async (t) => {
    await lockMember(t, memberId);
    const access = await t.access.findUnique({ where: { memberId } });
    if (!access) fail("请先购买套餐");
    let createdId: number | undefined;
    if (action === "add") {
      const { name, meta } = z
        .object({ name: cleanText(40), meta: reportedDevice.optional() })
        .parse(body);
      if (!accessible(access)) fail("订阅不可用");
      if ((await t.device.count({ where: { memberId } })) >= access.slots)
        fail("已达到设备上限");
      const d = await t.device.create({
        data: { memberId, name, ...meta, ...newDevice() },
      });
      createdId = d.id;
      if (d.id >= 1048574) fail("地址池已满", 503);
    } else if (action === "rotate-all") {
      const rows = await t.device.findMany({ where: { memberId } });
      for (const row of rows)
        await t.device.update({
          where: { id: row.id },
          data: { ...newDevice(), seen: null },
        });
    } else {
      const { deviceId } = z
        .object({ deviceId: z.number().int().positive() })
        .parse(body);
      const where = { id: deviceId, memberId };
      if (action === "rename") {
        const { label } = z.object({ label: cleanText(40) }).parse(body);
        await t.device.update({ where, data: { label } });
      } else if (action === "pause") {
        const { paused } = z.object({ paused: z.boolean() }).parse(body);
        await t.device.update({ where, data: { paused, seen: null } });
      } else if (action === "remove") await t.device.delete({ where });
      else if (action === "rotate")
        await t.device.update({ where, data: { ...newDevice(), seen: null } });
      else fail("未知设备操作");
    }
    await audit(t, actor, "device_" + action, memberId);
    return { ok: true, deviceId: createdId };
  });
}
export const online = () => ({ live: true, seen: { gte: later(-90) } });
export async function subscription(e: H3Event, secret: string) {
  const d = await db.device.findUnique({
    where: { tokenHash: hash(secret) },
    include: { access: { include: { member: true } } },
  });
  if (!d || d.paused || d.access.member.banned || !accessible(d.access))
    fail("订阅已失效或用量已达上限", 403);
  const nodes = (await db.gateway.findMany({
    where: { ...online(), tier: { lte: d.access.tier } },
    orderBy: { name: "asc" },
  })).filter(n=> !n.protocolReport || (JSON.parse(n.protocolReport).config.wg && JSON.parse(n.protocolReport).wgReady));
  if (!nodes.length) fail("暂无可用节点", 503);
  const q = getQuery(e),
    ip = address(d.id),
    key = credentials(d.nonce).privateKey;
  setHeader(
    e,
    "subscription-userinfo",
    "upload=0; download=" +
      d.access.used +
      "; total=" +
      d.access.quota +
      "; expire=" +
      Math.floor(+d.access.until / 1000),
  );
  if (q.format === "wg") {
    const g = nodes.find((x) => x.id === q.node) || (!q.node ? nodes[0] : null);
    if (!g) fail("节点不可用");
    setHeader(
      e,
      "content-disposition",
      'attachment; filename="vela' + d.id + '.conf"',
    );
    setHeader(e, "content-type", "application/octet-stream");
    return `[Interface]
PrivateKey = ${key}
Address = ${ip}/32
DNS = 1.1.1.1
MTU = 1380

[Peer]
PublicKey = ${g.publicKey}
Endpoint = ${g.host}:${g.port}
AllowedIPs = 0.0.0.0/0, ::/0
PersistentKeepalive = 25
`;
  }
  // JSON 同时是 YAML 1.2 的子集。Mihomo 支持整份配置订阅。
  const proxies = nodes.map((g) => ({
    name: g.name + " · " + g.id.slice(-6),
    type: "wireguard",
    server: g.host,
    port: g.port,
    ip,
    "private-key": key,
    "public-key": g.publicKey,
    udp: true,
    mtu: 1380,
    "allowed-ips": ["0.0.0.0/0"],
    "remote-dns-resolve": true,
    dns: ["1.1.1.1"],
  }));
  setHeader(e, "content-type", "text/yaml; charset=utf-8");
  return JSON.stringify({
    "mixed-port": 7890,
    "allow-lan": false,
    ipv6: false,
    mode: "rule",
    proxies,
    "proxy-groups": [
      { name: "Vela", type: "select", proxies: proxies.map((p) => p.name) },
    ],
    rules: ["MATCH,Vela"],
  });
}
const percentage = z.number().min(0).max(100).optional();
const transports = z.object({
  vlessPort: z.number().int().min(0).max(65535),
  ssPort: z.number().int().min(0).max(65535),
  serverName: z.string().regex(/^[a-zA-Z0-9.-]{1,190}$/),
  realityKey: z.string().regex(/^[A-Za-z0-9_-]{43}$/),
  shortId: z.string().regex(/^[0-9a-f]{16}$/),
});
function proxyKeys(g: Gateway,d: Device){
  const scope = g.id + ":" + d.nonce;
  const h = derive("olvu-vless:" + scope).toString("hex");
  return { uuid: [h.slice(0,8),h.slice(8,12),"4"+h.slice(13,16),"8"+h.slice(17,20),h.slice(20,32)].join("-"),
    password: derive("olvu-ss:"+scope).toString("base64") };
}
const serverPassword = (g:Gateway)=>derive("olvu-ss-server:"+g.id).toString("base64");
const report = z.object({
  managed: runtime.optional(),
  transport: transports.optional(),
  memoryPct: percentage,
  diskPct: percentage,
  cpuPct: percentage,
  agentVersion: z.string().max(32).optional(),
  load1: z.number().min(0).max(1000000).optional(),
  cores: z.number().int().min(1).max(65536).optional(),
  batch: z.string().uuid(),
  samples: z
    .array(
      z.object({
        key: z.string().length(44),
        bytes: z.string().regex(/^\d{1,16}$/),
        online: z.boolean(),
      }),
    )
    .max(5000),
});
export async function sync(e: H3Event, body: unknown) {
  const bearer = getHeader(e, "authorization") || "";
  if (!bearer.startsWith("Bearer ")) fail("节点未授权", 401);
  const g = await db.gateway.findUnique({
    where: { secretHash: hash(bearer.slice(7)) },
  });
  if (!g) fail("节点密钥不正确", 401);
  const {
    managed,
    transport,
    batch,
    samples,
    load1,
    cores,
    memoryPct,
    diskPct,
    cpuPct,
    agentVersion,
  } = report.parse(body);
  if (new Set(samples.map((x) => x.key)).size !== samples.length)
    fail("重复设备记录");
  // 批号和用量同一事务落库，断线后重传不会重复扣流量。
  await tx(async (t) => {
    await t.$queryRaw`SELECT id FROM Gateway WHERE id=${g.id} FOR UPDATE`;
    const gateway = await t.gateway.findUniqueOrThrow({ where: { id: g.id } });
    if (gateway.secretHash !== g.secretHash) fail("节点凭证已失效", 401);
    let total = BigInt(0),
      activePeers = 0;
    if (
      !(await t.report.findUnique({
        where: { gatewayId_batch: { gatewayId: g.id, batch } },
      }))
    ) {
      if (samples.length) {
        const data = new Map(samples.map((x) => [x.key, x]));
        const list = await t.device.findMany({
          where: {
            publicKey: { in: [...data.keys()] },
            access: { tier: { gte: gateway.tier } },
          },
          orderBy: { memberId: "asc" },
        });
        for (const d of list) {
          const s = data.get(d.publicKey);
          if (!s) continue;
          total += BigInt(s.bytes);
          if (s.online && !d.paused && gateway.live) activePeers++;
          if (s.bytes !== "0")
            await t.access.update({
              where: { memberId: d.memberId },
              data: { used: { increment: BigInt(s.bytes) } },
            });
          if (s.online && !d.paused)
            await t.device.updateMany({
              where: { id: d.id, publicKey: s.key },
              data: { seen: now() },
            });
        }
      }
      await t.gateway.update({
        where: { id: g.id },
        data: { ...(managed ? {protocolTotals:aggregate(gateway.protocolTotals,managed)}:{}),activePeers, totalBytes: { increment: total } },
      });
      await t.report.create({ data: { gatewayId: g.id, batch } });
    }
    await t.gateway.update({
      where: { id: g.id },
      data: {
        protocolReport: managed && transport ? JSON.stringify(managed) : null,
        ...(managed && transport && managed.wgReady && gateway.protocolPolicy && JSON.parse(gateway.protocolPolicy).revision===managed.revision && JSON.parse(gateway.protocolPolicy).wgPort===managed.config.wgPort ? {port:managed.config.wgPort}:{}),
        transport: transport ? JSON.stringify(transport) : null,
        memoryPct,
        diskPct,
        cpuPct,
        agentVersion,
        seen: now(),
        load1: load1 ?? null,
        cores: cores ?? null,
      },
    });
  });
  const current = await db.gateway.findUniqueOrThrow({
    where: { id: g.id, secretHash: g.secretHash },
  });
  const desired = current.protocolPolicy ? JSON.parse(current.protocolPolicy) : null;
  // Older WG-only agents may resume authorized peers only when WG is enabled.
  const compatible = !desired || (managed && transport) || (!transport && desired.wg);
  const list = current.live && compatible
    ? await db.device.findMany({
        where: {
          paused: false,
          access: {
            tier: { gte: current.tier },
            suspended: false,
            until: { gt: now() },
            member: { banned: false },
          },
        },
        include: { access: true },
      })
    : [];
  return {
    batch,
    ...(managed && transport && current.protocolPolicy ? {policy:JSON.parse(current.protocolPolicy)}:{}),
    ...(transport ? { serverPassword: serverPassword(current) } : {}),
    peers: list
      .filter((d) => d.access.used < d.access.quota)
      .map((d) => ({ key: d.publicKey, ip: address(d.id), ...(transport ? proxyKeys(current,d) : {}) })),
  };
}

// Desktop clients receive typed values only. A remote server cannot supply shell hooks.
export async function desktop(memberId: string, body?: unknown) {
  const a = await db.access.findUnique({
    where: { memberId },
    include: { devices: true },
  });
  if (!a || !accessible(a)) fail("套餐无效、已到期或流量已用完", 403);
  const where = { ...online(), tier: { lte: a.tier } };
  if (body === undefined) {
    const nodes = await db.gateway.findMany({
      where,
      select: { id: true, name: true, host: true, port: true, publicKey: true },
      orderBy: { name: "asc" },
    });
    return {
      title: a.title,
      until: a.until.toISOString(),
      used: String(a.used),
      quota: String(a.quota),
      slots: a.slots, deviceManagement: 1,
      devices: a.devices.map((d) => ({
        ...deviceSummary(d), revision: hash(d.publicKey),
      })),
      nodes,
    };
  }
  const input = z
    .object({
      deviceId: z.number().int().positive(),
      nodeId: z.string().cuid(),
      meta: reportedDevice.optional(),
    })
    .parse(body);
  const d = a.devices.find((v) => v.id === input.deviceId && !v.paused);
  if (!d) fail("设备不存在或已暂停", 403);
  const g = await db.gateway.findFirst({
    where: { ...where, id: input.nodeId },
  });
  if (!g) fail("没有可用节点", 409);
  if (input.meta) {
    const stamp = now();
    // Metadata is informational only; cannot grant authority or replace the key.
    // Throttle repeated profile refresh writes unless metadata changed.
    if (!d.lastClientAt || +stamp - +d.lastClientAt >= 60_000 ||
        d.platform !== input.meta.platform || d.model !== input.meta.model || d.clientVersion !== input.meta.clientVersion) {
      const changed = await db.device.updateMany({
        where: { id: d.id, memberId, paused: false, publicKey: d.publicKey },
        data: { ...input.meta, lastClientAt: stamp },
      });
      if (!changed.count) fail("设备不存在或已暂停", 403);
    }
  }
  return {
    ...(g.transport ? { proxy: { ...transports.parse(JSON.parse(g.transport)), ...proxyKeys(g,d), serverPassword:serverPassword(g) } } : {}),
    address: address(d.id),
    privateKey: credentials(d.nonce).privateKey,
    publicKey: g.publicKey,
    host: g.host,
    port: g.port,
    revision: hash(d.publicKey),
  };
}
