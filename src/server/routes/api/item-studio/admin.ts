import { randomUUID } from 'node:crypto';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import { runtimeGuard } from '@/server/lib/item-studio/runtime';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';

export const PATH = '/api/item-studio/admin';
const title = z.string().trim().min(1).max(80);
const uuid = z.string().uuid();
const steam = z.string().regex(/^7656119[0-9]{10}$/);
const definition = z.discriminatedUnion('kind', [
  z.object({ kind: z.literal('key'), code: z.number().int().min(1).max(99999) }),
  z.object({ kind: z.literal('desk') }),
  z.object({ kind: z.literal('mobile') }),
  z.object({ kind: z.literal('media'), id: uuid }),
  z.object({ kind: z.literal('note'), text: z.string().min(1).max(1024).refine((v) => v.trim().length > 0) }),
]);
type Definition = z.infer<typeof definition>;
export default typedPlugin(async (server) => {
  const auth = { preHandler: [userMiddleware] };
  server.get(PATH, auth, async (req, res) => {
    if (req.user.role !== 'SUPERADMIN') return res.code(403).send();
    const collections = await db.execute(
      sql`SELECT id,name,entries FROM resil_item_collections WHERE owner_id=${req.user.id} ORDER BY name`,
    );
    const audit = await db.execute(
      sql`SELECT actor,action,details,created_at FROM resil_item_admin_audit ORDER BY id DESC LIMIT 50`,
    );
    const rules = await db.execute(sql`SELECT pattern FROM resil_item_number_rules ORDER BY pattern`);
    return res
      .header('Cache-Control', 'no-store')
      .send({ collections: collections.rows, audit: audit.rows, rules: rules.rows.map((r) => r.pattern) });
  });
  server.post(PATH + '/rules', auth, async (req, res) => {
    if (req.user.role !== 'SUPERADMIN') return res.code(403).send();
    const parsed = z
      .object({ pattern: z.string().regex(/^[0-9X]{8}$/), enabled: z.boolean() })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Enter eight digits or X wildcards' });
    const { pattern, enabled } = parsed.data;
    await db.transaction(async (tx) => {
      if (enabled)
        await tx.execute(
          sql`INSERT INTO resil_item_number_rules(pattern) VALUES(${pattern}) ON CONFLICT DO NOTHING`,
        );
      else await tx.execute(sql`DELETE FROM resil_item_number_rules WHERE pattern=${pattern}`);
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${req.user.id},'number pattern',${JSON.stringify(parsed.data)}::jsonb)`,
      );
    });
    return res.code(204).send();
  });
  server.post(PATH + '/override', { preHandler: [runtimeGuard], bodyLimit: 1024 }, async (req, res) => {
    const parsed = z
      .object({
        actor: steam,
        number: z.number().int().min(10000000).max(99990000),
        entity: z.string().regex(/^\d{1,24}$/),
      })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const r = await db.execute(sql`INSERT INTO resil_item_admin_audit(actor,action,details)
      SELECT ${parsed.data.actor},'authorize phone override',${JSON.stringify(parsed.data)}::jsonb FROM resil_item_accounts a JOIN "User" u ON u.id=a.user_id
      WHERE a.steam_id=${parsed.data.actor} AND u.role='SUPERADMIN' RETURNING id`);
    return res.code(r.rows.length ? 204 : 403).send();
  });
  server.post(PATH + '/collections', auth, async (req, res) => {
    if (req.user.role !== 'SUPERADMIN') return res.code(403).send();
    const parsed = z.object({ name: title, entries: z.array(definition).min(1).max(32) }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid collection definition' });
    const { name, entries } = parsed.data;
    const id = randomUUID();
    const saved = await db.transaction(async (tx) => {
      for (const asset of entries)
        if (asset.kind === 'media') {
          const media = await tx.execute(
            sql`SELECT id FROM resil_item_media WHERE id=${asset.id} AND user_id=${req.user.id} FOR SHARE`,
          );
          if (!media.rows.length) return false;
        }
      await tx.execute(
        sql`INSERT INTO resil_item_collections(id,owner_id,name,entries) VALUES(${id},${req.user.id},${name},${JSON.stringify(entries)}::jsonb)`,
      );
      for (const asset of entries)
        if (asset.kind === 'media')
          await tx.execute(
            sql`INSERT INTO resil_item_collection_media(collection_id,media_id) VALUES(${id},${asset.id}) ON CONFLICT DO NOTHING`,
          );
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${req.user.id},'create collection',${JSON.stringify({ id, name })}::jsonb)`,
      );
      return true;
    });
    return saved
      ? res.code(201).send({ id })
      : res.code(409).send({ error: 'A media definition is missing' });
  });
  server.delete(PATH + '/collections/:id', auth, async (req, res) => {
    if (req.user.role !== 'SUPERADMIN') return res.code(403).send();
    const parsed = z.object({ id: uuid }).safeParse(req.params);
    if (!parsed.success) return res.code(400).send();
    const removed = await db.transaction(async (tx) => {
      const r = await tx.execute(
        sql`DELETE FROM resil_item_collections WHERE id=${parsed.data.id} AND owner_id=${req.user.id} RETURNING id`,
      );
      if (!r.rows.length) return false;
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${req.user.id},'delete collection',${JSON.stringify(parsed.data)}::jsonb)`,
      );
      return true;
    });
    return res.code(removed ? 204 : 404).send();
  });
  server.post(PATH + '/phone', auth, async (req, res) => {
    if (req.user.role !== 'SUPERADMIN') return res.code(403).send();
    const parsed = z
      .object({
        steamId: steam,
        kind: z.enum(['desk', 'mobile']),
        number: z.number().int().min(10000000).max(99990000),
      })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid exact reservation' });
    const { steamId, kind, number } = parsed.data;
    const saved = await db.transaction(async (tx) => {
      const r = await tx.execute(
        sql`INSERT INTO resil_item_phones(user_id,kind,number) SELECT user_id,${kind},${number} FROM resil_item_accounts WHERE steam_id=${steamId} ON CONFLICT DO NOTHING RETURNING number`,
      );
      if (!r.rows.length) return false;
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${req.user.id},'reserve exact phone',${JSON.stringify(parsed.data)}::jsonb)`,
      );
      return true;
    });
    return saved
      ? res.code(204).send()
      : res.code(409).send({ error: 'Player must be linked with a free reservation slot and number' });
  });
  // Only the trusted Rust runtime can request a saved one-note template.
  // The game plugin independently enforces its local note-spawn permission.
  server.post(PATH + '/note-spawn', { preHandler: [runtimeGuard], bodyLimit: 2048 }, async (req, res) => {
    const parsed = z.object({ actor: steam, id: uuid, count: z.number().int().min(1).max(20) }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { actor, id, count } = parsed.data;
    const note = await db.transaction(async (tx) => {
      const r = await tx.execute(sql`SELECT c.entries FROM resil_item_collections c JOIN "User" u ON u.id=c.owner_id WHERE c.id=${id} AND u.role='SUPERADMIN'`);
      if (!r.rows.length) return null;
      const entries = r.rows[0].entries as Definition[];
      if (entries.length !== 1 || entries[0].kind !== 'note') return null;
      const entry = definition.safeParse(entries[0]);
      if (!entry.success || entry.data.kind !== 'note') return null;
      await tx.execute(sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${actor},'authorize note spawn',${JSON.stringify({ id, count })}::jsonb)`);
      return entry.data;
    });
    return note ? res.header('Cache-Control', 'no-store').send(note) : res.code(404).send();
  });
  server.post(PATH + '/runtime', { preHandler: [runtimeGuard], bodyLimit: 2048 }, async (req, res) => {
    const parsed = z
      .object({ actor: steam, recipient: steam, id: uuid, index: z.number().int().min(0).max(31) })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { actor, recipient, id, index } = parsed.data;
    const result = await db.transaction(async (tx) => {
      const collection = await tx.execute(
        sql`SELECT entries,owner_id FROM resil_item_collections c JOIN resil_item_accounts a ON a.user_id=c.owner_id JOIN "User" u ON u.id=c.owner_id WHERE c.id=${id} AND a.steam_id=${actor} AND u.role='SUPERADMIN'`,
      );
      if (!collection.rows.length) return null;
      const { entries, owner_id } = collection.rows[0] as { entries: Definition[]; owner_id: string };
      const entry = entries[index];
      if (!entry) return null;
      let item: unknown = entry;
      if (entry.kind === 'media') {
        const r = await tx.execute(
          sql`SELECT kind,title,seconds,creator_steam,encode(bytes,'base64') AS data FROM resil_item_media WHERE id=${entry.id} AND user_id=${owner_id}`,
        );
        if (!r.rows.length) return null;
        item = r.rows[0];
      }
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${actor},'authorize collection item',${JSON.stringify({ recipient, id, index })}::jsonb)`,
      );
      return { item, total: entries.length };
    });
    return result ? res.header('Cache-Control', 'no-store').send(result) : res.code(404).send();
  });
});
