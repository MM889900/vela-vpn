import { PrismaClient } from "@prisma/client";
import { randomBytes, scryptSync } from "node:crypto";
const db = new PrismaClient();
if (
  process.env.VELA_TEST !== "local-only" ||
  new URL(process.env.DATABASE_URL).pathname !== "/vela_demo" ||
  process.env.SITE_URL !== "http://127.0.0.1:3188"
)
  throw Error("Local demo only");
try {
  const email = "user@example.test";
  const salt = randomBytes(16).toString("hex");
  const digest =
    salt +
    ":" +
    scryptSync(process.env.DEMO_PASSWORD, salt, 64, {
      N: 32768,
      maxmem: 67108864,
    }).toString("hex");
  const parent = await db.member.findUniqueOrThrow({
    where: { email: "admin@example.test" },
  });
  const existing = await db.member.findUnique({ where: { email } });
  if (!existing)
    await db.$transaction(async (t) => {
      await t.member.create({
        data: {
          email,
          digest,
          verified: new Date(),
          inviteCode: randomBytes(9).toString("hex"),
          sponsorId: parent.id,
        },
      });
      await t.settings.update({
        where: { id: 1 },
        data: { usdt: true, alipay: true, wechat: true },
      });
    });
} finally {
  await db.$disconnect();
}
