import { randomBytes } from "node:crypto";
const hex = (n) => randomBytes(n).toString("hex");
console.log("COMPOSE_PROJECT_NAME=velalab" + hex(5));
for (const k of [
  "MASTER_KEY",
  "MYSQL_PASSWORD",
  "MYSQL_ROOT_PASSWORD",
  "NOW_IPN_SECRET",
  "STRIPE_WEBHOOK_SECRET",
])
  console.log(k + "=" + hex(32));
console.log("ADMIN_PASSWORD=" + hex(10));
console.log("DEMO_PASSWORD=" + hex(10));
