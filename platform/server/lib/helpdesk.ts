import type { Member } from "@prisma/client";
import { z } from "zod";
import { audit, db, fail, id, now, tx } from "./core";

const message = z.string().trim().min(1).max(1500);
export async function helpdesk(
  m: Member,
  action: string,
  post: boolean,
  body: unknown,
  page: number,
) {
  const staff = m.role === "SUPPORT" || m.role === "ADMIN";
  if (!post && (action === "mine" || action === "queue")) {
    const queue = action === "queue";
    if (queue && !staff) fail("仅限客服和超级管理员", 403);
    return db.ticket.findMany({
      where: queue ? {} : { memberId: m.id },
      include: queue ? { member: { select: { email: true } } } : undefined,
      orderBy: queue
        ? [{ answered: "asc" }, { created: "desc" }]
        : [{ created: "desc" }],
      take: 20,
      skip: (page - 1) * 20,
    });
  }
  if (post && action === "create") {
    const { text } = z.object({ text: message }).parse(body);
    return db.ticket.create({
      data: { memberId: m.id, text },
      select: { id: true },
    });
  }
  if (post && action === "reply" && staff) {
    const data = z.object({ id, reply: message }).parse(body);
    return tx(async (t) => {
      const updated = await t.ticket.updateMany({
        where: { id: data.id, answered: null },
        data: { reply: data.reply, answered: now() },
      });
      if (!updated.count) fail("工单不存在或已回复", 409);
      await audit(t, m.id, "ticket_reply", data.id);
      return { ok: true };
    });
  }
  fail("无权执行该操作", 403);
}
