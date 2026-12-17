import { randomBytes } from "node:crypto";
import { readFileSync, writeFileSync } from "node:fs";
const [site = "http://127.0.0.1:3000", email] = process.argv.slice(2);
if (
  !email ||
  !/^[-a-z0-9+_.]+@[a-z0-9.-]+$/i.test(email) ||
  !/^https:\/\/[a-z0-9.-]+$|^http:\/\/127\.0\.0\.1:3000$/i.test(site)
)
  throw Error("node tools/init.mjs https://your-domain admin@your-domain");
const secret = () => randomBytes(32).toString("hex");
const password = secret();
const env = readFileSync(".env.example", "utf8")
  .replace("http://127.0.0.1:3000", site)
  .replace("ADMIN_EMAIL=", "ADMIN_EMAIL=" + email)
  .replace("ADMIN_PASSWORD=", "ADMIN_PASSWORD=" + secret())
  .replace("MASTER_KEY=", "MASTER_KEY=" + secret())
  .replace("MYSQL_PASSWORD=", "MYSQL_PASSWORD=" + password)
  .replace("MYSQL_ROOT_PASSWORD=", "MYSQL_ROOT_PASSWORD=" + secret())
  .replace("CHANGE_ME", password)
  .replace("DEV_MAIL=false", "DEV_MAIL=" + site.startsWith("http:"));
writeFileSync(".env", env, { flag: "wx", mode: 0o600 });
console.log("已生成 .env，请保管管理员凭据并填写邮件和支付配置。");
