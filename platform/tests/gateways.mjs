// 仅在独立的本机集成测试进程中拦截外部收款请求。
import assert from "node:assert/strict";
if (
  !new URL(process.env.DATABASE_URL).pathname.startsWith("/check_") ||
  process.env.SITE_URL !== "http://127.0.0.1:3019"
)
  throw Error("test only");
const original = globalThis.fetch;
globalThis.fetch = async (url, options) => {
  if (String(url) === "https://api.stripe.com/v1/checkout/sessions") {
    const p = options.body;
    assert.equal(p.get("line_items[0][price_data][currency]"), "cny");
    return Response.json({
      id: "cs_" + p.get("client_reference_id"),
      url: "https://checkout.stripe.com/c/pay/test",
    });
  }
  if (String(url) === "https://api.nowpayments.io/v1/payment") {
    const data = JSON.parse(options.body);
    assert.equal(data.pay_currency, "usdttrc20");
    return Response.json({
      payment_id: data.order_id,
      pay_address: "T" + "a".repeat(33),
      pay_currency: "usdttrc20",
      pay_amount: "8.4",
    });
  }
  return original(url, options);
};
// Exercise Nodemailer over a loopback TLS socket. Only the test process maps the reserved domain.
if (process.env.VELA_TEST_CERT) {
  const { default: tls } = await import("node:tls");
  const { default: dns } = await import("node:dns");
  const fs = await import("node:fs");
  const cert = fs.readFileSync(process.env.VELA_TEST_CERT);
  const server = tls.createServer(
    { cert, key: fs.readFileSync(process.env.VELA_TEST_CERT + ".key") },
    (sock) => {
      sock.write("220 local\r\n");
      let pending = "",
        data = false;
      sock.on("data", (buf) => {
        pending += buf.toString();
        while (pending.includes("\r\n")) {
          const j = pending.indexOf("\r\n"),
            line = pending.slice(0, j);
          pending = pending.slice(j + 2);
          if (data) {
            if (line !== ".") continue;
            data = false;
            sock.write("250 accepted\r\n");
            continue;
          }
          if (line.startsWith("EHLO"))
            sock.write("250-test\r\n250 AUTH PLAIN\r\n");
          else if (line.startsWith("AUTH PLAIN ")) {
            assert.equal(
              Buffer.from(line.slice(11), "base64").toString(),
              "\0tester\0test-mail-only",
            );
            sock.write("235 OK\r\n");
          } else if (line === "DATA") {
            data = true;
            sock.write("354 continue\r\n");
          } else sock.write("250 OK\r\n");
        }
      });
    },
  );
  await new Promise((r) => server.listen(0, "127.0.0.1", r));
  const resolve = dns.Resolver.prototype.resolve4;
  dns.Resolver.prototype.resolve4 = function (name, ...rest) {
    if (name === "smtp.vela.test")
      return queueMicrotask(() => rest.at(-1)(null, ["127.0.0.1"]));
    return resolve.call(this, name, ...rest);
  };
  const connect = tls.connect;
  tls.connect = function (opts, ...rest) {
    if (opts.port == 465 && opts.servername === "smtp.vela.test")
      opts = {
        ...opts,
        ca: cert,
        host: "127.0.0.1",
        port: server.address().port,
      };
    return connect.call(this, opts, ...rest);
  };
}
