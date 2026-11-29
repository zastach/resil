import { randomInt } from 'node:crypto';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';

export const PATH = '/api/item-studio/phones';
const kindSchema = z.enum(['desk', 'mobile']);
const choiceSchema = z.object({ kind: kindSchema, number: z.number().int().min(1).max(99990000) });
const directorySchema = choiceSchema.extend({ listing: z.string().trim().min(1).max(64).nullable() });

function candidates() {
  const numbers = new Set<number>();
  while (numbers.size < 12) {
    const number = randomInt(10000000, 99990001);
    const digits = String(number);
    if (new Set(digits).size < 5 || /(\d)\1\1|1234|4321|6789|9876/.test(digits)) continue;
    numbers.add(number);
  }
  return [...numbers];
}

export default typedPlugin(async (server) => {
  const auth = { preHandler: [userMiddleware] };
  server.get(PATH, auth, async (req, res) => {
    const phones = await db.execute(
      sql`SELECT kind,number,listing,token FROM resil_item_phones WHERE user_id = ${req.user.id} ORDER BY kind`,
    );
    return res.header('Cache-Control', 'no-store').send(phones.rows);
  });
  server.get(PATH + '/directory', auth, async (_req, res) => {
    const rows = await db.execute(
      sql`SELECT kind,number,listing FROM resil_item_phones WHERE listing IS NOT NULL ORDER BY lower(listing), number`,
    );
    return res.header('Cache-Control', 'no-store').send(rows.rows);
  });
  server.post(PATH + '/offers', auth, async (req, res) => {
    const parsed = z.object({ kind: kindSchema }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Choose a phone type' });
    const { kind } = parsed.data;
    const pool = candidates();
    const result = await db.execute(sql`
      INSERT INTO resil_item_phone_offers (user_id,kind,numbers,expires_at)
      SELECT ${req.user.id}, ${kind}, ARRAY(SELECT n FROM unnest(ARRAY[${sql.join(
        pool.map((n) => sql`${n}::int`),
        sql`,`,
      )}]) AS n
      WHERE NOT EXISTS (SELECT 1 FROM resil_item_phones p WHERE p.number=n) AND NOT EXISTS (SELECT 1 FROM resil_item_number_rules WHERE n::text LIKE replace(pattern,'X','_')) LIMIT 5), now()+interval '10 minutes'
      WHERE EXISTS (SELECT 1 FROM resil_item_accounts WHERE user_id=${req.user.id} AND steam_id IS NOT NULL)
      ON CONFLICT (user_id,kind) DO UPDATE SET
        numbers=CASE WHEN resil_item_phone_offers.expires_at>now() THEN resil_item_phone_offers.numbers ELSE excluded.numbers END,
        expires_at=greatest(resil_item_phone_offers.expires_at, CASE WHEN resil_item_phone_offers.expires_at<=now() THEN excluded.expires_at ELSE now() END)
      RETURNING numbers`);
    if (!result.rows.length) return res.code(409).send({ error: 'Link your Rust player first' });
    return res.header('Cache-Control', 'no-store').send(result.rows[0]);
  });
  server.post(PATH, auth, async (req, res) => {
    const parsed = choiceSchema.safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid selection' });
    const { kind, number } = parsed.data;
    const rows = await db.execute(sql`WITH offer AS (
      DELETE FROM resil_item_phone_offers WHERE user_id=${req.user.id} AND kind=${kind} AND expires_at>now() AND ${number}=ANY(numbers) AND NOT EXISTS(SELECT 1 FROM resil_item_number_rules WHERE ${number}::text LIKE replace(pattern,'X','_')) RETURNING user_id)
      INSERT INTO resil_item_phones (user_id,kind,number) SELECT user_id,${kind},${number} FROM offer ON CONFLICT DO NOTHING RETURNING number`);
    if (!rows.rows.length)
      return res.code(409).send({ error: 'Selection unavailable. Refresh your choices.' });
    return res.code(204).send();
  });
  server.post(PATH + '/listing', auth, async (req, res) => {
    const parsed = directorySchema.safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid directory listing' });
    const { kind, number, listing } = parsed.data;
    const result = await db.execute(
      sql`UPDATE resil_item_phones SET listing=${listing} WHERE user_id=${req.user.id} AND kind=${kind} AND number=${number} RETURNING number`,
    );
    return res.code(result.rows.length ? 204 : 404).send();
  });
  server.delete(PATH, auth, async (req, res) => {
    const parsed = choiceSchema.safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid reservation' });
    const { kind, number } = parsed.data;
    const result = await db.execute(
      sql`DELETE FROM resil_item_phones WHERE user_id=${req.user.id} AND kind=${kind} AND number=${number} RETURNING number`,
    );
    return res.code(result.rows.length ? 204 : 404).send();
  });
  server.post(PATH + '/announce', auth, async (req, res) => {
    const url = process.env.RESIL_ITEM_DIRECTORY_WEBHOOK;
    if (!url || !/^https:\/\/discord\.com\/api\/webhooks\/\d+\/[a-zA-Z0-9_-]+$/.test(url))
      return res.code(503).send({ error: 'Directory announcements are disabled' });
    const parsed = choiceSchema.safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { kind, number } = parsed.data;
    const r = await db.execute(
      sql`UPDATE resil_item_phones SET last_announcement=now() WHERE user_id=${req.user.id} AND kind=${kind} AND number=${number} AND listing IS NOT NULL AND (last_announcement IS NULL OR last_announcement<now()-interval '1 hour') RETURNING listing`,
    );
    if (!r.rows.length)
      return res
        .code(409)
        .send({ error: 'Publish a listing first. Announcements are limited to one per hour per line.' });
    try {
      const response = await fetch(url, {
        method: 'POST',
        redirect: 'error',
        signal: AbortSignal.timeout(5000),
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          content: String(r.rows[0].listing) + ' · ' + number,
          allowed_mentions: { parse: [] },
        }),
      });
      if (!response.ok) throw Error();
    } catch {
      return res
        .code(502)
        .send({ error: 'Delivery could not be confirmed. The directory listing is still available.' });
    }
    return res.code(204).send();
  });
});
