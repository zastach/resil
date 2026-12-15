import { isAdministrator } from '@/lib/role';
import { keyLimit } from '@/server/lib/item-studio/limits';
import { randomInt } from 'node:crypto';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import { runtimeGuard } from '@/server/lib/item-studio/runtime';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';
export const PATH = '/api/item-studio/keys';
const code = z.number().int().min(1).max(99999);
export default typedPlugin(async (server) => {
  const auth = { preHandler: [userMiddleware] };
  server.get(PATH, auth, async (req, res) => {
    const result = await db.execute(
      sql`SELECT code,label FROM resil_item_keys WHERE user_id=${req.user.id} ORDER BY label,code`,
    );
    return res.header('Cache-Control', 'no-store').send(result.rows);
  });
  server.post(PATH, auth, async (req, res) => {
    const parsed = z
      .object({ label: z.string().trim().min(1).max(64), code: code.optional() })
      .strict()
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Enter a key name' });
    if (parsed.data.code && !isAdministrator(req.user.role))
      return res.code(403).send({ error: 'Exact IDs require an administrator' });
    const outcome = await db.transaction(async (tx) => {
      const owner = await tx.execute(
        sql`SELECT user_id FROM resil_item_accounts WHERE user_id=${req.user.id} AND steam_id IS NOT NULL FOR UPDATE`,
      );
      if (!owner.rows.length) return null;
      if (!isAdministrator(req.user.role)) {
        const count = await tx.execute(
          sql`SELECT count(*) AS total FROM resil_item_keys WHERE user_id=${req.user.id}`,
        );
        if (Number(count.rows[0].total) >= keyLimit()) return null;
      }
      for (let attempt = 0; attempt < 8; attempt++) {
        const id = parsed.data.code ?? randomInt(1, 100000);
        const r = await tx.execute(
          sql`INSERT INTO resil_item_keys(code,user_id,label) VALUES(${id},${req.user.id},${parsed.data.label}) ON CONFLICT DO NOTHING RETURNING code,label`,
        );
        if (r.rows.length) {
          if (parsed.data.code)
            await tx.execute(
              sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${req.user.id},'reserve exact key',${JSON.stringify({ code: id })}::jsonb)`,
            );
          return r.rows[0];
        }
        if (parsed.data.code) break;
      }
      return null;
    });
    return outcome
      ? res.code(201).send(outcome)
      : res.code(409).send({
          error: 'Key reservation unavailable. Check your account link, reserved IDs, and key allowance.',
        });
  });
  server.delete(PATH, auth, async (req, res) => {
    const parsed = z.object({ code }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const result = await db.execute(
      sql`DELETE FROM resil_item_keys WHERE code=${parsed.data.code} AND user_id=${req.user.id} RETURNING code`,
    );
    return res.code(result.rows.length ? 204 : 404).send();
  });
  server.post(PATH + '/runtime', { preHandler: [runtimeGuard], bodyLimit: 1024 }, async (req, res) => {
    const parsed = z.object({ steamId: z.string().regex(/^7656119[0-9]{10}$/), code }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const result = await db.execute(
      sql`SELECT code,label FROM resil_item_keys JOIN resil_item_accounts USING(user_id) WHERE code=${parsed.data.code} AND steam_id=${parsed.data.steamId}`,
    );
    if (!result.rows.length) return res.code(404).send();
    return res.header('Cache-Control', 'no-store').send(result.rows[0]);
  });
});
