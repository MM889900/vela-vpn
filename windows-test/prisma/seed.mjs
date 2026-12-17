import { PrismaClient } from "@prisma/client";
import { randomBytes, scryptSync } from "node:crypto";
const db = new PrismaClient();
const email = process.env.ADMIN_EMAIL?.trim().toLowerCase(),
  pass = process.env.ADMIN_PASSWORD;
try {
  if (
    !email ||
    !email.includes("@") ||
    !pass ||
    pass.length < 16 ||
    pass.length > 120
  )
    throw Error("请设置管理员邮箱和 16–120 位密码");
  const salt = randomBytes(16).toString("hex");
  const digest =
    salt +
    ":" +
    scryptSync(pass, salt, 64, { N: 32768, maxmem: 67108864 }).toString("hex");
  await db.$transaction(async (t) => {
    await t.settings.upsert({
      where: { id: 1 },
      create: { id: 1 },
      update: {},
    });
    const admin = await t.member.upsert({
      where: { email },
      update: {},
      create: {
        email,
        digest,
        role: "ADMIN",
        verified: new Date(),
        inviteCode: randomBytes(9).toString("hex"),
      },
    });
    if (admin.role !== "ADMIN") throw Error("该邮箱已注册为普通用户");
    if ((await t.plan.count()) === 0)
      await t.plan.createMany({
        data: [
          {
            title: "轻航",
            summary: "日常浏览与差旅",
            monthly: 1900,
            quarterly: 5200,
            yearly: 18000,
            gib: 60,
            slots: 2,
            tier: 1,
          },
          {
            title: "远航",
            summary: "跨设备办公与影音",
            monthly: 3200,
            quarterly: 8800,
            yearly: 30000,
            gib: 150,
            slots: 4,
            tier: 2,
          },
          {
            title: "领航",
            summary: "大流量与多设备",
            monthly: 5900,
            quarterly: 16200,
            yearly: 56000,
            gib: 350,
            slots: 8,
            tier: 3,
          },
        ],
      });
  });
  console.log("初始化完成。已有管理员密码保持不变。");
} finally {
  await db.$disconnect();
}
