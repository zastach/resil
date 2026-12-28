import { db } from '@/lib/db';
import { parseSpeakerScale } from '@/lib/enlarged-deployables';
import { runtimeGuard } from '@/server/lib/item-studio/runtime';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';

export const PATH = '/api/item-studio/runtime';
const device = z.object({
  steamId: z.string().regex(/^7656119[0-9]{10}$/),
  kind: z.enum(['desk', 'mobile']),
});
const scope = z.string().min(1).max(100);
export default typedPlugin(async (server) => {
  const auth = { preHandler: [runtimeGuard], bodyLimit: 1024 };
  server.post(PATH + '/enlarged-speaker', auth, async (req, res) => {
    const input = z.object({ steamId: device.shape.steamId, scale: z.string().max(8) }).safeParse(req.body);
    if (!input.success) return res.code(400).send();
    const scale = parseSpeakerScale(input.data.scale);
    if (scale === null) return res.code(400).send();

    const linked = await db.execute(
      sql`SELECT 1 FROM resil_item_accounts WHERE steam_id = ${input.data.steamId}`,
    );
    if (!linked.rows.length) return res.code(404).send();
    return res.header('Cache-Control', 'no-store').send({ scale });
  });

  server.post(PATH + '/phone', auth, async (req, res) => {
    const parsed = device.safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { steamId, kind } = parsed.data;
    const result = await db.execute(
      sql`SELECT number FROM resil_item_phones JOIN resil_item_accounts USING(user_id) WHERE steam_id=${steamId} AND kind=${kind}`,
    );
    if (!result.rows.length) return res.code(404).send();
    return res.header('Cache-Control', 'no-store').send(result.rows[0]);
  });
  server.post(PATH + '/device', auth, async (req, res) => {
    const parsed = z
      .object({ steamId: device.shape.steamId, token: z.string().uuid(), server: scope, wipe: scope })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { steamId, token, server, wipe } = parsed.data;
    const result = await db.execute(sql`INSERT INTO resil_item_device_issues(user_id,kind,server_id,wipe)
      SELECT user_id,kind,${server},${wipe} FROM resil_item_phones JOIN resil_item_accounts USING(user_id)
      WHERE steam_id=${steamId} AND token=${token} ON CONFLICT(user_id,kind,server_id,wipe) DO UPDATE SET wipe=excluded.wipe WHERE resil_item_device_issues.delivered_at IS NULL RETURNING issue_id,kind`);
    if (!result.rows.length) return res.code(409).send();
    return res.header('Cache-Control', 'no-store').send(result.rows[0]);
  });

  server.post(PATH + '/delivered', auth, async (req, res) => {
    const parsed = z.object({ steamId: device.shape.steamId, issue: z.string().uuid() }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const r = await db.execute(
      sql`UPDATE resil_item_device_issues SET delivered_at=coalesce(delivered_at,now()) FROM resil_item_accounts a WHERE resil_item_device_issues.user_id=a.user_id AND a.steam_id=${parsed.data.steamId} AND issue_id=${parsed.data.issue} RETURNING issue_id`,
    );
    return res.code(r.rows.length ? 204 : 404).send();
  });
});
