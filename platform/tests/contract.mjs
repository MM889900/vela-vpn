import { spawn } from "node:child_process";
import { randomUUID, createHash, createHmac, randomBytes } from "node:crypto";
import assert from "node:assert/strict";
import { setTimeout as wait } from "node:timers/promises";
import { PrismaClient } from "@prisma/client";
const db = new PrismaClient();
const url = new URL(process.env.DATABASE_URL);
assert.ok(
  /^\/check_/.test(url.pathname) &&
    ["127.0.0.1", "localhost"].includes(url.hostname),
  "仅限本机 check_ 测试库",
);
const site = "http://127.0.0.1:3019",
  ep = site + "/api/",
  pass = "MyTestPass12345";
const app = spawn(
  process.execPath,
  ["--import", "./tests/gateways.mjs", ".output/server/index.mjs"],
  {
    env: {
      ...process.env,
      SITE_URL: site,
      NITRO_HOST: "127.0.0.1",
      NITRO_PORT: "3019",
      DEV_MAIL: "true",
      STRIPE_SECRET_KEY: "local",
      STRIPE_WEBHOOK_SECRET: "local-sig",
      NOW_API_KEY: "local",
      NOW_IPN_SECRET: "local-sig",
    },
  },
);
let logs = "";
app.stdout.on("data", (b) => (logs += b));
app.stderr.on("data", (b) => process.stderr.write(b));
const jar = {};
async function call(path, data, login = "", expected = 200, headers = {}) {
  const r = await fetch(ep + path, {
    method: data ? "POST" : "GET",
    headers: {
      Origin: site,
      "Content-Type": "application/json",
      Cookie: jar[login] || "",
      ...headers,
    },
    body: data ? JSON.stringify(data) : undefined,
  });
  const text = await r.text();
  assert.equal(
    r.status,
    expected,
    path + " " + r.status + " " + (r.ok ? "" : text.slice(0, 280)),
  );
  if (r.headers.getSetCookie().length)
    jar[login] = r.headers
      .getSetCookie()
      .map((x) => x.split(";")[0])
      .join("; ");
  return r.headers.get("content-type")?.includes("application/json")
    ? JSON.parse(text)
    : text;
}
const addr = () => randomBytes(6).toString("hex") + "@example.invalid";
async function register(email, invite) {
  await call("auth/register", { email, password: pass, invite });
  const code = logs
    .split(email + " ")
    .at(-1)
    .split("\n")[0]
    .split("#")[1];
  assert.ok(code, "mail missing");
  await call("auth/verify", { code });
  await call("auth/verify", { code }, "", 400);
  await call("auth/login", { email, password: pass }, email);
  return call("user", null, email);
}
function signed(path, r) {
  const t = Math.floor(Date.now() / 1000),
    raw = JSON.stringify(r);
  const sig = (a, data) =>
    createHmac(a, "local-sig").update(data).digest("hex");
  return path === "stripe"
    ? { "stripe-signature": "t=" + t + ",v1=" + sig("sha256", t + "." + raw) }
    : {
        "x-nowpayments-sig": sig(
          "sha512",
          JSON.stringify(r, Object.keys(r).sort()),
        ),
      };
}
async function pay(s, wrong = false) {
  const kind = s.channel === "USDT" ? "now" : "stripe";
  const r =
    kind === "now"
      ? {
          payment_id: s.id,
          order_id: s.id,
          payment_status: "finished",
          pay_amount: 8.4,
          actually_paid: wrong ? 8.3 : 8.4,
          pay_currency: "usdttrc20",
          price_currency: "usd",
          price_amount: s.quoteCents / 100,
        }
      : {
          id: "evt_" + s.id,
          type: "checkout.session.completed",
          data: {
            object: {
              id: "cs_" + s.id,
              mode: "payment",
              payment_intent: "pi_" + s.id,
              payment_status: "paid",
              metadata: { sale: s.id },
              client_reference_id: s.id,
              currency: "cny",
              amount_total: wrong ? 1 : s.totalFen,
              payment_method_types: [
                s.channel === "WECHAT" ? "wechat_pay" : "alipay",
              ],
            },
          },
        };
  const send = () =>
    call("payment/" + kind, r, "", wrong ? 409 : 200, signed(kind, r));
  await Promise.all([send(), send(), send()]);
}
try {
  for (let i = 0; i < 70 && !logs.includes("Listening"); i++) await wait(100);
  await call("user", null, "", 401);
  await call(
    "auth/login",
    { email: process.env.ADMIN_EMAIL, password: process.env.ADMIN_PASSWORD },
    "admin",
  );
  const cfg = (await call("admin", null, "admin")).settings;
  delete cfg.id;
  await call(
    "admin/settings",
    { ...cfg, alipay: true, usdt: true, wechat: true },
    "admin",
  );
  const first = addr(),
    buyer = addr(),
    u = await register(first),
    v = await register(buyer, u.user.code);
  await call("admin", null, buyer, 403);
  await call("auth/logout", {}, buyer, 403, { Origin: "https://bad.invalid" });
  await call(
    "auth/register",
    {
      email: first.replace("@", "+alias@"),
      password: pass,
      invite: u.user.code,
    },
    "",
    400,
  );
  const t = await call("tickets/create", { text: "不能上线" }, buyer);
  await call("tickets/queue", null, buyer, 403);
  assert.equal((await call("tickets/mine", null, first)).length, 0);
  await call(
    "admin/staff",
    {
      id:
        u.user.id ||
        (await db.member.findUnique({ where: { email: first } })).id,
      role: "SUPPORT",
    },
    "admin",
  );
  await call("user", null, first, 401);
  await call("auth/login", { email: first, password: pass }, first);
  assert.equal((await call("tickets/queue", null, first))[0].id, t.id);
  await call("admin", null, first, 403);
  await call("admin/node-invite", {}, first, 403);
  await call("tickets/reply", { id: t.id, reply: "收到" }, first);
  await call("tickets/reply", { id: t.id, reply: "第二次" }, first, 409);
  assert.equal((await call("tickets/mine", null, buyer))[0].reply, "收到");
  await call(
    "admin/staff",
    {
      id: (await db.member.findUnique({ where: { email: first } })).id,
      role: "MEMBER",
    },
    "admin",
  );
  await call("auth/login", { email: first, password: pass }, first);
  await call("tickets/queue", null, first, 403);
  console.log("PASS 客服授权隔离、会话撤销、用户工单隔离和回复防重");
  const old = jar[buyer];
  await call("auth/refresh", {}, buyer);
  await call("auth/refresh", {}, buyer, 401, { Cookie: old });
  console.log("PASS 注册、验证单次使用、登录、刷新轮换、权限和来源校验");
  const plan = v.plans[1];
  const ask = {
    planId: plan.id,
    channel: "USDT",
    months: 1,
    requestId: randomUUID(),
  };
  const sale = await call("order", ask, buyer);
  assert.equal((await call("order", ask, buyer)).id, sale.id);
  await call("payment/now", {}, "", 401);
  await pay(sale, true);
  await call("admin/plan", { ...plan, gib: 1, monthly: 555 }, "admin");
  await pay(sale);
  assert.equal(
    (await call("user", null, buyer)).access.quota,
    String(plan.gib * 1073741824),
  );
  await call("admin/plan", plan, "admin");
  for (const ch of ["WECHAT", "ALIPAY"]) {
    const other = await call(
      "order",
      { ...ask, channel: ch, requestId: randomUUID() },
      buyer,
    );
    await pay(other, true);
    await pay(other);
  }
  const b = await call("user", null, buyer);
  assert.equal(b.access.quota, String(3 * plan.gib * 1073741824));
  assert.equal(
    (await call("user", null, first)).wallet.pending,
    3 * Math.floor(plan.monthly * 0.3),
  );
  console.log(
    "PASS 三渠道重复并发签名回调、金额校验、订单快照、续费、30% 计佣",
  );
  const g = await call(
    "admin/node",
    {
      host: "node.invalid",
      name: "Test",
      publicKey: randomBytes(32).toString("base64"),
      port: 51820,
      tier: 1,
      live: true,
    },
    "admin",
  );
  const auth = { Authorization: "Bearer " + g.secret };
  const meta = { platform: "ANDROID", model: "Test Phone", clientVersion: "3.0.0-test" };
  await call("device/add", { name: "phone", meta }, buyer);
  const ping = { batch: randomUUID(), samples: [] };
  const peer = (await call("sync", ping, "", 200, auth)).peers[0];
  const device = (await call("user", null, buyer)).access.devices[0];
  const path = device.url.split("/api/")[1];
  assert.match(await call(path + "?format=wg"), /PrivateKey/);
  assert.equal(JSON.parse(await call(path)).proxies[0].type, "wireguard");
  const detail = { nodeId: g.id, deviceId: device.id };
  const profile = await call("desktop/profile", { ...detail, meta }, buyer);
  assert.equal(profile.proxy, undefined);
  const transport = { vlessPort:24443, ssPort:24444, serverName:"example.invalid",
    realityKey:"A".repeat(43), shortId:"abcdef0123456789" };
  const rc = await call("sync",{batch:randomUUID(),transport,samples:[]},"",200,auth);
  const modern = await call("desktop/profile",detail,buyer);
  assert.equal(modern.proxy.uuid,rc.peers[0].uuid);
  assert.equal(modern.proxy.password,rc.peers[0].password);
  assert.equal(modern.proxy.serverPassword,rc.serverPassword);
  assert.equal(modern.proxy.ssPort,24444);
  assert.equal(modern.proxy.vlessPort,24443);
  assert.equal(modern.revision,profile.revision);
  assert.ok(!JSON.stringify(await call("desktop",null,buyer)).includes(rc.serverPassword));
  const installScript=await call("node-installer");
  for(const file of ["managed.sh","multiprotocol.py","enable-proxy.sh","agent.py","setup.sh","enroll.py"]) assert.ok(installScript.includes("> "+file));
  const config={wg:true,wgPort:51820,vless:true,vlessPort:24443,ss:true,ssPort:24444};
  const managed={config,revision:"",wgReady:true,error:"",bytes:{wg:"0",ss:"0",vless:"0"}};
  const managedPing={batch:randomUUID(),managed,transport,samples:[]};
  await call("sync",managedPing,"",200,auth);
  const update={id:g.id,config:{...config,ss:false},revision:""};
  await call("admin/protocols",update,first,403);
  await call("admin/protocols",{...update,config:{...config,ssPort:24443}},"admin",400);
  await call("admin/protocols",update,"admin");
  await call("admin/protocols",update,"admin",409);
  const desired=(await call("sync",managedPing,"",200,auth)).policy;
  assert.equal(desired.ss,false);
  assert.equal(desired.revision.length,64);
  const info=(await call("admin/nodes",null,"admin")).nodes.find(n=>n.id===g.id);
  assert.equal(info.manager.desired.ss,false);
  assert.equal(info.manager.actual.config.ss,true);
  assert.equal(info.transport,undefined);
  console.log("PASS protocol permissions, conflict handling and sync");
  await call("sync",{batch:randomUUID(),samples:[]},"",200,auth);
  assert.equal((await call("desktop/profile",detail,buyer)).proxy, undefined);
  const inventory = await call("device/list", null, buyer);
  assert.equal(inventory.deviceManagement, 1);
  assert.equal(inventory.devices.length, 1);
  const original = inventory.devices[0];
  assert.equal(original.platform, "ANDROID");
  assert.equal(original.model, "Test Phone");
  assert.equal(original.clientVersion, meta.clientVersion);
  assert.ok(original.created && original.lastClientAt);
  for (const secret of ["url","nonce","tokenHash","privateKey","publicKey"])
    assert.ok(!Object.hasOwn(original, secret));
  const stored = await db.device.findUniqueOrThrow({ where: { id: device.id } });
  await call("device/rename", { deviceId: device.id, label: " My phone " }, buyer);
  const renamed = (await call("device/list", null, buyer)).devices[0];
  assert.equal(renamed.name, "phone");
  assert.equal(renamed.displayName, "My phone");
  const persisted = await db.device.findUniqueOrThrow({ where: { id: device.id } });
  for (const key of ["nonce","tokenHash","publicKey","name","memberId"]) assert.equal(persisted[key],stored[key]);
  assert.equal((await call("user", null, buyer)).access.devices[0].url, device.url);
  await call("device/rename", {deviceId:device.id,label:" ".repeat(10)}, buyer, 400);
  await call("desktop/profile", {...detail,meta:{...meta,platform:"UNKNOWN"}}, buyer, 400);
  const outsider = await db.member.findUniqueOrThrow({where:{email:first}});
  await db.access.create({data:{memberId:outsider.id,title:"Test",until:new Date(Date.now()+3600000),quota:1000000n,tier:1,slots:1}});
  try {
    assert.equal((await call("device/list",null,first)).devices.length,0);
    await call("device/rename",{deviceId:device.id,label:"stolen"},first,404);
    await call("device/remove",{deviceId:device.id},first,404);
    const old = await call("device/add",{name:"legacy-device"},first);
    assert.equal((await call("device/list",null,first)).devices[0].platform,null);
    await call("device/add",{name:"another"},first,400);
    await call("device/pause",{deviceId:old.deviceId,paused:true},first);
    await call("device/add",{name:"another"},first,400);
    await call("device/remove",{deviceId:old.deviceId},first);
    assert.equal((await call("device/list",null,first)).devices.length,0);
    assert.equal((await call("device/list",null,buyer)).devices[0].label,"My phone");
  } finally {
    await db.access.delete({where:{memberId:outsider.id}});
  }
  assert.equal(profile.host, "node.invalid");
  assert.equal(profile.privateKey.length, 44);
  assert.equal(
    (await call("desktop", null, buyer)).devices[0].revision,
    profile.revision,
  );
  await call("desktop/profile", detail, first, 403);
  await call("device/pause", { deviceId: device.id, paused: true }, buyer);
  await call("desktop/profile", detail, buyer, 403);
  await call(path, null, "", 403);
  assert.equal(
    (
      await call(
        "sync",
        { batch: randomUUID(), samples: [], load1: 1.4, cores: 2 },
        "",
        200,
        auth,
      )
    ).peers.length,
    0,
  );
  assert.equal(
    (await call("admin/nodes", null, "admin")).nodes.find((x) => x.id === g.id)
      .cores,
    2,
  );
  await call("device/pause", { deviceId: device.id, paused: false }, buyer);
  assert.equal(
    (await call("sync", { batch: randomUUID(), samples: [] }, "", 200, auth))
      .peers.length,
    1,
  );
  console.log("PASS Windows 配置、暂停及恢复授权、节点负载");
  const batch = {
    batch: randomUUID(),
    memoryPct: 32,
    diskPct: 14,
    cpuPct: 37,
    agentVersion: "2.0.0",
    samples: [{ key: peer.key, bytes: "12345", online: true }],
  };
  await call("sync", batch, "", 200, auth);
  await call("sync", batch, "", 200, auth);
  const health = (await call("admin/nodes", null, "admin")).nodes.find(
    (x) => x.id === g.id,
  );
  assert.equal(health.totalBytes, "12345");
  assert.equal(health.activePeers, 1);
  assert.equal(health.cpuPct, 37);
  assert.equal((await call("user", null, buyer)).access.used, "12345");
  await call("device/rotate", { deviceId: device.id }, buyer);
  await call(path, null, "", 403);
  const newPeer = (
    await call("sync", { ...ping, batch: randomUUID() }, "", 200, auth)
  ).peers[0];
  assert.notEqual(peer.key, newPeer.key);
  console.log("PASS 订阅、节点同步、流量去重、撤销旧密钥");
  const member = await db.member.findUniqueOrThrow({ where: { email: first } });
  await db.reward.updateMany({
    where: { ownerId: member.id },
    data: { availableAt: new Date(0) },
  });
  const withdraw = {
    fen: 2000,
    account: "test-only-account",
    requestId: randomUUID(),
  };
  const w = await call("invite/withdraw", withdraw, first);
  await call(
    "invite/withdraw",
    { ...withdraw, requestId: randomUUID() },
    first,
    400,
  );
  await call("admin/payout", { id: w.id, state: "APPROVED" }, "admin");
  assert.equal(
    (await call("admin/reveal", { id: w.id }, "admin")).account,
    withdraw.account,
  );
  await call(
    "admin/payout",
    { id: w.id, state: "PAID", reference: randomUUID() },
    "admin",
  );
  await call("admin/payout", { id: w.id, state: "REJECTED" }, "admin", 400);
  console.log("PASS 余额冻结、审核、收款资料解密、打款防重复");
  const sub = addr();
  await register(sub, v.user.code);
  const third = await call("order", { ...ask, requestId: randomUUID() }, sub);
  await pay(third);
  assert.equal((await call("user", null, first)).wallet.pending, 0);
  assert.equal(
    (await call("user", null, buyer)).wallet.pending,
    Math.floor(plan.monthly * 0.3),
  );
  await call("auth/forgot", { email: sub });
  const code = logs
    .split(sub + " ")
    .at(-1)
    .split("\n")[0]
    .split("#")[1];
  await call("auth/reset", { code, password: pass + "new" });
  await call("user", null, sub, 401);
  await call("auth/login", { email: sub, password: pass + "new" }, sub);
  const accessMember = await db.member.findUniqueOrThrow({
    where: { email: buyer },
  });
  await db.access.update({
    where: { memberId: accessMember.id },
    data: { until: new Date(0) },
  });
  const peers = (
    await call("sync", { batch: randomUUID(), samples: [] }, "", 200, auth)
  ).peers;
  assert.ok(!peers.some((x) => x.key === newPeer.key));
  console.log(
    "PASS 拒绝同邮箱别名自邀、仅一级返佣、密码重置撤销会话、到期移除节点设备",
  );
  await call("admin/operations", null, buyer, 403);
  for (const kind of ["alipay", "wxpay"]) {
    const key = randomBytes(16).toString("hex");
    const cfg = {
      kind,
      pid: "12345",
      key,
      live: true,
      gateway: "https://merchant.example.test/",
      rank: 1,
      bps: 125,
      fixedFen: 7,
      label: "test",
    };
    const { id } = await call("admin/epay-save", cfg, "admin");
    const payload = {
      ...ask,
      channel: kind === "alipay" ? "ALIPAY" : "WECHAT",
      epayId: id,
      requestId: randomUUID(),
    };
    const s = await call("order", payload, sub);
    const link = new URL(s.payUrl);
    assert.equal(link.pathname, "/submit.php");
    assert.equal(
      s.totalFen,
      plan.monthly + Math.round(plan.monthly * 0.0125) + 7,
    );
    function signed(v) {
      const q = Object.keys(v)
        .sort()
        .map((k) => k + "=" + v[k])
        .join("&");
      return createHash("md5")
        .update(q + key)
        .digest("hex");
    }
    const { sign, sign_type, ...fields } = Object.fromEntries(
      link.searchParams,
    );
    assert.equal(sign, signed(fields));
    const revised = await call(
      "admin/epay-save",
      { ...cfg, id, key: randomBytes(16).toString("hex") },
      "admin",
    );
    const notify = async (money, expected, bad = false, post = false) => {
      const v = {
        type: kind,
        pid: cfg.pid,
        out_trade_no: s.id,
        trade_no: "txn_" + s.id,
        money,
        trade_status: "TRADE_SUCCESS",
      };
      const q = new URLSearchParams({
        ...v,
        sign_type: "MD5",
        sign: bad ? "bad" : signed(v),
      });
      const r = await fetch(
        ep + "payment/epay" + (post ? "" : "?" + q),
        post ? { method: "POST", body: q } : {},
      );
      assert.equal(r.status, expected);
      if (expected === 200) assert.equal(await r.text(), "success");
    };
    await notify(fields.money, 401, true);
    await notify("0.01", 409);
    await Promise.all([
      notify(fields.money, 200),
      notify(fields.money, 200, false, true),
    ]);
    assert.equal(
      (await db.sale.findUnique({ where: { id: s.id } })).state,
      "PAID",
    );
    assert.equal(
      (await db.reward.findUnique({ where: { saleId: s.id } })).fen,
      Math.floor(plan.monthly * 0.3),
    );
    await call("admin/epay-remove", revised, "admin");
  }
  const opts = await call("admin/operations", null, "admin");
  assert.ok(opts.total.fees > 0);
  assert.equal(opts.channels.length, 0);
  console.log(
    "PASS EPay alipay/wxpay GET+POST, signature, amount, fee, rotation, concurrent settlement, commission and finance",
  );
  if (process.env.VELA_TEST_CERT) {
    const cfg = {
      host: "smtp.vela.test",
      port: 465,
      username: "tester",
      password: "test-mail-only",
      sender: "test@vela.test",
      live: true,
    };
    await call("admin/mail-save", cfg, "admin");
    const stored = await db.mailServer.findUniqueOrThrow({ where: { id: 1 } });
    assert.notEqual(stored.secret, cfg.password);
    assert.ok(
      !JSON.stringify(await call("admin/operations", null, "admin")).includes(
        stored.secret,
      ),
    );
    await call("admin/mail-test", {}, "admin");
    await db.mailServer.delete({ where: { id: 1 } });
    console.log("PASS TLS SMTP auth and delivery, encrypted secret, redaction");
  }
  await call("admin/delete-node", { id: g.id }, "admin");
  await call("admin/settings", cfg, "admin");
} finally {
  app.kill();
  await db.$disconnect();
}
