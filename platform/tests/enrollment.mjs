// Run after build, migrations and seed against a disposable local check_ database.
import assert from "node:assert/strict";
import { spawn, execFileSync, execFile } from "node:child_process";
import { createHash, randomBytes, randomUUID } from "node:crypto";
import { writeFileSync, mkdtempSync, readFileSync, rmSync } from "node:fs";
import { createServer } from "node:https";
import { request } from "node:http";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { setTimeout as wait } from "node:timers/promises";
import { PrismaClient } from "@prisma/client";
const url = new URL(process.env.DATABASE_URL);
assert.ok(
  ["localhost", "127.0.0.1"].includes(url.hostname) &&
    /^\/check_/.test(url.pathname),
);
const db = new PrismaClient(),
  dir = mkdtempSync(join(tmpdir(), "vela-check-"));
const host = "127.0.0.1",
  port = 3023,
  origin = "https://127.0.0.1:3024";
const sha = (s) => createHash("sha256").update(s).digest("hex");
const random = () => randomBytes(32).toString("hex");
let cookie = "",
  app,
  edge;
async function api(path, body, auth, admin = false) {
  const res = await fetch("http://" + host + ":" + port + "/api/" + path, {
    method: body === undefined ? "GET" : "POST",
    headers: {
      "content-type": "application/json",
      ...(admin ? { cookie, origin } : {}),
      ...(auth ? { authorization: "Bearer " + auth } : {}),
    },
    body: JSON.stringify(body),
  });
  if (path === "auth/login")
    cookie = res.headers
      .getSetCookie()
      .map((s) => s.split(";")[0])
      .join("; ");
  const data = res.headers.get("content-type")?.includes("application/json")
    ? await res.json()
    : await res.text();
  return { status: res.status, data };
}
async function admin(path, body) {
  const res = await api(path, body, null, true);
  assert.equal(
    res.status,
    200,
    path +
      " " +
      res.status +
      " " +
      (res.status === 200 ? "" : JSON.stringify(res.data)),
  );
  return res.data;
}
const input = {
  host: random().slice(0, 12) + ".example.com",
  name: "Deploy test",
  port: 51930,
  tier: 2,
};
const code = (x) => x.command.match(/'([0-9a-f]{64})' \| bash/)[1];
try {
  const cert = join(dir, "cert.pem"),
    key = join(dir, "key.pem");
  execFileSync(
    "openssl",
    [
      "req",
      "-x509",
      "-newkey",
      "rsa:2048",
      "-nodes",
      "-days",
      "1",
      "-subj",
      "/CN=127.0.0.1",
      "-addext",
      "subjectAltName=IP:127.0.0.1",
      "-keyout",
      key,
      "-out",
      cert,
    ],
    { stdio: "ignore" },
  );
  edge = createServer(
    { cert: readFileSync(cert), key: readFileSync(key) },
    (req, res) => {
      const upstream = request(
        { host, port, path: req.url, method: req.method, headers: req.headers },
        (r) => {
          res.writeHead(r.statusCode, r.headers);
          r.pipe(res);
        },
      );
      upstream.on("error", () => res.destroy());
      req.pipe(upstream);
    },
  );
  await new Promise((resolve, reject) =>
    edge.once("error", reject).listen(3024, host, resolve),
  );
  app = spawn(process.execPath, [".output/server/index.mjs"], {
    env: {
      ...process.env,
      SITE_URL: origin,
      NITRO_HOST: host,
      NITRO_PORT: String(port),
    },
    stdio: ["ignore", "ignore", "inherit"],
  });
  for (let i = 0; i < 70; i++) {
    if (await api("public").catch(() => false)) break;
    await wait(100);
  }
  await admin("auth/login", {
    email: process.env.ADMIN_EMAIL,
    password: process.env.ADMIN_PASSWORD,
  });
  assert.equal((await api("admin/nodes")).status, 401);
  const script = (await api("node-installer")).data;
  assert.equal(typeof script, "string");
  execFileSync("bash", ["-n"], { input: script });
  for (const name of ["agent.py", "setup.sh", "enroll.py"])
    assert.ok(script.includes(readFileSync("node/" + name).toString("base64")));
  const first = await admin("admin/node-invite", input);
  assert.ok(first.command.includes(sha(script)));
  execFileSync("bash", ["-n"], { input: first.command });
  // Verify the actual HTTPS download, digest and stdin transport. Stop before root setup.
  async function download(command) {
    const shell = spawn("/bin/bash", ["--noprofile", "--norc", "-s"], {
      env: { PATH: "/usr/bin:/bin", CURL_CA_BUNDLE: cert, no_proxy: host },
      stdio: ["pipe", "ignore", "inherit"],
    });
    const result = new Promise((resolve, reject) => {
      shell.once("error", reject);
      shell.once("exit", resolve);
    });
    shell.stdin.end(`bash() {
      local received
      read -r received
      [[ "$received" == '${code(first)}' && "$2" == '${origin}' && "$3" == '${input.port}' ]] || exit 2
      cmp "$1" '${join(dir, "expected")}' || exit 3
    }
    ${command}\n`);
    return result;
  }
  writeFileSync(join(dir, "expected"), script);
  assert.equal(await download(first.command), 0);
  assert.notEqual(
    await download(first.command.replace(sha(script), "0".repeat(64))),
    0,
  );
  console.log(
    "PASS local HTTPS download, integrity failure abort, stdin and arguments",
  );
  const state = JSON.stringify(await admin("admin/nodes"));
  assert(!state.includes(code(first)) && !state.includes("codeHash"));
  const second = await admin("admin/node-invite", { id: first.id });
  assert.equal((await api("enroll/check", {}, code(first))).status, 401);
  await admin("admin/node-revoke", { id: second.id });
  assert.equal((await api("enroll/check", {}, code(second))).status, 401);
  const expired = await admin("admin/node-invite", input);
  await db.gatewayInvite.update({
    where: { id: expired.id },
    data: { expiresAt: new Date(0) },
  });
  assert.equal((await api("enroll/check", {}, code(expired))).status, 401);
  console.log("PASS installer assets, digest, syntax, reissue, revoke, expiry");
  const invite = await admin("admin/node-invite", input);
  const ticket = code(invite),
    secret = random();
  const details = {
    publicKey: randomBytes(32).toString("base64"),
    port: input.port,
    secretHash: sha(secret),
  };
  assert.equal(
    (await api("enroll", { ...details, port: 1 }, ticket)).status,
    400,
  );
  assert.equal(
    (await api("enroll", { ...details, tier: 99 }, ticket)).status,
    400,
  );
  const results = await Promise.all(
    [1, 2, 3].map(() => api("enroll", details, ticket)),
  );
  assert.deepEqual(results.map((r) => r.status).sort(), [200, 401, 401]);
  const id = results.find((r) => r.status === 200).data.id;
  const node = async () =>
    (await admin("admin/nodes")).nodes.find((n) => n.id === id);
  assert.equal((await node()).online, false);
  const batch = { batch: randomUUID(), samples: [] };
  assert.equal((await api("sync", batch, ticket)).status, 401);
  assert.equal((await api("sync", batch, secret)).status, 200);
  assert.equal((await node()).online, true);
  assert(!("secretHash" in (await node())));
  await admin("admin/delete-node", { id });
  console.log(
    "PASS atomic redemption, fixed entitlement, credential separation, first sync",
  );
  const pythonInvite = await admin("admin/node-invite", input);
  // Real HTTPS, Python client and database. No system service or network interface changes.
  const child = execFile(
    "python3",
    [
      "-B",
      "-c",
      `
import sys,os,secrets,base64
from pathlib import Path
sys.path.insert(0,"node")
import enroll
os.umask(0o077)
enroll.ROOT=Path(sys.argv[1])
site=sys.argv[2]
code=sys.stdin.read().strip()
port=enroll.post(site,"/check",code,{})["port"]
enroll.enroll(site,port,code,base64.b64encode(secrets.token_bytes(32)).decode())
assert (enroll.ROOT/"env").stat().st_mode & 0o777 == 0o600
assert not (enroll.ROOT/"env.pending").exists()
`,
      dir,
      origin,
    ],
    { env: { ...process.env, SSL_CERT_FILE: cert, no_proxy: host } },
  );
  child.stdin.end(code(pythonInvite));
  await new Promise((resolve, reject) => {
    child.stderr.pipe(process.stderr);
    child.on("error", reject);
    child.on("exit", (v) =>
      v === 0 ? resolve() : reject(Error("Python registration failed")),
    );
  });
  const env = readFileSync(join(dir, "env"), "utf8");
  const client = env.match(/VELA_SECRET=([0-9a-f]{64})/)[1];
  assert.equal(
    (await api("sync", { batch: randomUUID(), samples: [] }, client)).status,
    200,
  );
  const current = (await admin("admin/nodes")).nodes.find(
    (n) => n.host === input.host,
  );
  assert(
    current.online &&
      current.tier === input.tier &&
      current.port === input.port,
  );
  await admin("admin/delete-node", { id: current.id });
  console.log(
    "PASS Python enrollment with local HTTPS, file permissions, custom port, sync",
  );
} finally {
  app?.kill();
  edge?.close();
  await db.$disconnect();
  rmSync(dir, { recursive: true, force: true });
}
