import { isAdministrator } from '@/lib/role';
import { runtimeGuard } from '@/server/lib/item-studio/runtime';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { createHash, randomBytes } from 'node:crypto';
import { sql } from 'drizzle-orm';
import z from 'zod';

export const PATH = '/api/item-studio';
const digest = (value: string) => createHash('sha256').update(value).digest();
const runtimeRequest = z
  .object({ steamId: z.string().regex(/^7656119[0-9]{10}$/), code: z.string().regex(/^[a-f0-9]{24}$/) })
  .strict();

export default typedPlugin(async (server) => {
  server.get(PATH, { preHandler: [userMiddleware] }, async (req, res) => {
    const result = await db.execute(
      sql`SELECT steam_id FROM resil_item_accounts WHERE user_id = ${req.user.id}`,
    );
    return res
      .header('Cache-Control', 'no-store')
      .send({ steamId: result.rows[0]?.steam_id ?? null, admin: isAdministrator(req.user.role) });
  });

  server.post(PATH + '/link', { preHandler: [userMiddleware] }, async (req, res) => {
    const code = randomBytes(12).toString('hex');
    const result = await db.execute(sql`
      INSERT INTO resil_item_accounts (user_id, challenge_hash, expires_at)
      VALUES (${req.user.id}, ${digest(code).toString('hex')}, now() + interval '10 minutes')
      ON CONFLICT (user_id) DO UPDATE SET challenge_hash = excluded.challenge_hash, expires_at = excluded.expires_at
      WHERE resil_item_accounts.steam_id IS NULL RETURNING expires_at
    `);
    if (!result.rows.length) return res.code(409).send({ error: 'Account already linked' });
    return res.header('Cache-Control', 'no-store').send({ code });
  });

  server.post(PATH + '/runtime/link', { bodyLimit: 1024, preHandler: [runtimeGuard] }, async (req, res) => {
    const input = runtimeRequest.safeParse(req.body);
    if (!input.success) return res.code(400).send({ error: 'Invalid link request' });
    const { steamId, code } = input.data;
    try {
      const result = await db.execute(sql`
        UPDATE resil_item_accounts SET steam_id = ${steamId}, challenge_hash = NULL, expires_at = NULL
        WHERE challenge_hash = ${digest(code).toString('hex')} AND expires_at > now() AND steam_id IS NULL
        RETURNING user_id
      `);
      if (!result.rows.length) return res.code(409).send({ error: 'Code expired or already used' });
    } catch (error) {
      const cause = (error as { cause?: { code?: string } }).cause ?? error;
      if ((cause as { code?: string }).code === '23505')
        return res.code(409).send({ error: 'Player already linked' });
      throw error;
    }
    return res.code(204).send();
  });
});
