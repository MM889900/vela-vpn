import {runtime,aggregate} from "./protocols";
import { clashYaml, subscriptionToken } from "./clash-subscription";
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
      const { name } = z
        .object({ name: z.string().trim().min(1).max(40) })
        .parse(body);
      if (!accessible(access)) fail("订阅不可用");
      if ((await t.device.count({ where: { memberId } })) >= access.slots)
        fail("已达到设备上限");
      const d = await t.device.create({
        data: { memberId, name, ...newDevice() },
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
      if (action === "pause") {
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
type Transport = z.infer<typeof transports>;
/** Parsed VLESS/SS transport for a node, or null when missing/invalid/disabled. */
function nodeTransport(g: Gateway): Transport | null {
  if (!g.transport) return null;
  try {
    const t = transports.parse(JSON.parse(g.transport));
    let { vlessPort, ssPort } = t;
    if (g.protocolReport) {
      const cfg = JSON.parse(g.protocolReport)?.config;
      if (cfg) {
        if (!cfg.vless) vlessPort = 0;
        if (!cfg.ss) ssPort = 0;
      }
    }
    return vlessPort || ssPort ? { ...t, vlessPort, ssPort } : null;
  } catch {
    return null;
  }
}
/** A node is usable only via its VLESS/SS transport (WireGuard removed). */
export function transportReady(g: Pick<Gateway,"transport"|"protocolReport">): boolean {
  return !!nodeTransport(g as Gateway);
}
const nodeName = (g: Gateway) => g.name + " \u00b7 " + g.id.slice(-6);
const bracketHost = (g: Gateway) =>
  g.host.includes(":") ? "[" + g.host + "]" : g.host;
export const online = () => ({ live: true, seen: { gte: later(-90) } });
export async function subscription(e: H3Event, secret: string) {
  const requested = subscriptionToken(secret);
  const d = await db.device.findUnique({
    where: { tokenHash: hash(requested.secret) },
    include: { access: { include: { member: true } } },
  });
  if (!d || d.paused || d.access.member.banned || !accessible(d.access))
    fail("订阅已失效或用量已达上限", 403);
  const nodes = (await db.gateway.findMany({
    where: { ...online(), tier: { lte: d.access.tier } },
    orderBy: { name: "asc" },
  })).filter((n) => nodeTransport(n));
  if (!nodes.length) fail("暂无可用节点", 503);
  const q = getQuery(e),
    format = requested.clash ? "clash" : q.format;
  if (format === "wg")
    fail("WireGuard 配置已下线，请更新订阅使用 VLESS / SS 节点", 410);
  if (format === "shadowrocket") {
    // VLESS/SS only (WireGuard removed).
    const vlessLines: string[] = [],
      ssLines: string[] = [];
    for (const g of nodes) {
      const host = bracketHost(g),
        name = nodeName(g),
        t = nodeTransport(g);
      if (t) {
        const { uuid, password } = proxyKeys(g, d);
        if (t.vlessPort) {
          const params = new URLSearchParams({
            encryption: "none",
            flow: "xtls-rprx-vision",
            security: "reality",
            sni: t.serverName,
            fp: "chrome",
            pbk: t.realityKey,
            sid: t.shortId,
            type: "tcp",
          });
          vlessLines.push(
            "vless://" + uuid + "@" + host + ":" + t.vlessPort + "?" +
              params.toString() + "#" + encodeURIComponent(name + " \u00b7 VLESS"),
          );
        }
        if (t.ssPort) {
          // SS2022 EIH: password is serverPassword:userPassword (SIP002 base64url userinfo).
          const userinfo = Buffer.from(
            "2022-blake3-aes-256-gcm:" + serverPassword(g) + ":" + password,
            "utf8",
          ).toString("base64url");
          ssLines.push(
            "ss://" + userinfo + "@" + host + ":" + t.ssPort + "#" +
              encodeURIComponent(name + " \u00b7 SS"),
          );
        }
      }
    }
    const lines = [...vlessLines, ...ssLines];
    if (!lines.length) fail("\u6682\u65e0\u53ef\u7528\u8282\u70b9", 503);
    setHeader(e, "content-type", "text/plain; charset=utf-8");
    setHeader(e, "cache-control", "no-store");
    return Buffer.from(lines.join("\r\n"), "utf8").toString("base64");
  }
  // Clash/Mihomo YAML: VLESS/SS only (WireGuard removed).
  type ProxyEntry = { name: string } & Record<string, unknown>;
  const vlessProxies: ProxyEntry[] = [],
    ssProxies: ProxyEntry[] = [];
  for (const g of nodes) {
    const name = nodeName(g),
      t = nodeTransport(g);
    if (t) {
      const { uuid, password } = proxyKeys(g, d);
      if (t.vlessPort)
        vlessProxies.push({
          name: name + " \u00b7 VLESS",
          type: "vless",
          server: g.host,
          port: t.vlessPort,
          uuid,
          flow: "xtls-rprx-vision",
          tls: true,
          udp: false,
          network: "tcp",
          servername: t.serverName,
          "reality-opts": {
            "public-key": t.realityKey,
            "short-id": t.shortId,
          },
          "client-fingerprint": "chrome",
        });
      if (t.ssPort)
        ssProxies.push({
          name: name + " \u00b7 SS",
          type: "ss",
          server: g.host,
          port: t.ssPort,
          cipher: "2022-blake3-aes-256-gcm",
          // SS2022 EIH: serverPassword:userPassword.
          password: serverPassword(g) + ":" + password,
          udp: true,
        });
    }
  }
  const proxies = [...vlessProxies, ...ssProxies];
  if (!proxies.length) fail("\u6682\u65e0\u53ef\u7528\u8282\u70b9", 503);
  setHeader(e, "content-type", "text/yaml; charset=utf-8");
  const config = {
    "mixed-port": 7890,
    "allow-lan": false,
    ipv6: false,
    mode: "rule",
    // IPv4-only fake-ip DNS: avoids AAAA lookups stalling on iOS networks.
    // Bootstrap resolvers must be reachable before the proxy is up, so they
    // use CN-reachable DNS; real lookups go through the proxy (respect-rules).
    dns: {
      enable: true,
      ipv6: false,
      "enhanced-mode": "fake-ip",
      "fake-ip-range": "198.18.0.1/16",
      "respect-rules": true,
      "default-nameserver": ["223.5.5.5", "119.29.29.29"],
      nameserver: [
        "https://1.1.1.1/dns-query",
        "https://8.8.8.8/dns-query",
      ],
      "proxy-server-nameserver": ["223.5.5.5", "119.29.29.29"],
    },
    proxies,
    "proxy-groups": [
      {
        name: "Vela",
        type: "select",
        proxies: ["\u81ea\u52a8\u9009\u62e9", ...proxies.map((p) => p.name)],
      },
      {
        name: "\u81ea\u52a8\u9009\u62e9",
        type: "url-test",
        proxies: proxies.map((p) => p.name),
        url: "https://www.gstatic.com/generate_204",
        interval: 300,
        tolerance: 50,
      },
    ],
    rules: ["MATCH,Vela"],
  };
  if (format === "json") return JSON.stringify(config);
  setHeader(e, "content-disposition", 'inline; filename="OLVU.yaml"');
  setHeader(e, "cache-control", "no-store");
  return clashYaml(config);
}
const percentage = z.number().min(0).max(100).optional();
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
  // Peers are only issued to VLESS/SS (transport) agents; a legacy
  // WireGuard-only agent receives none.
  const compatible = !!(managed && transport) || !!transport;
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
    const nodes = (await db.gateway.findMany({
      where,
      orderBy: { name: "asc" },
    })).filter((n) => nodeTransport(n))
      .map((n) => ({ id: n.id, name: n.name, host: n.host, port: n.port, publicKey: n.publicKey }));
    return {
      title: a.title,
      until: a.until.toISOString(),
      used: String(a.used),
      quota: String(a.quota),
      slots: a.slots,
      devices: a.devices.map((d) => ({
        id: d.id,
        name: d.name,
        paused: d.paused,
        revision: hash(d.publicKey),
      })),
      nodes,
    };
  }
  const input = z
    .object({
      deviceId: z.number().int().positive(),
      nodeId: z.string().cuid(),
    })
    .parse(body);
  const d = a.devices.find((v) => v.id === input.deviceId && !v.paused);
  if (!d) fail("设备不存在或已暂停", 403);
  const g = await db.gateway.findFirst({
    where: { ...where, id: input.nodeId },
  });
  if (!g || !nodeTransport(g)) fail("没有可用节点", 409);
  return {
    proxy: { ...transports.parse(JSON.parse(g.transport!)), ...proxyKeys(g,d), serverPassword:serverPassword(g) },
    address: address(d.id),
    privateKey: credentials(d.nonce).privateKey,
    publicKey: g.publicKey,
    host: g.host,
    port: g.port,
    revision: hash(d.publicKey),
  };
}
