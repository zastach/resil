import { isAdministrator } from '@/lib/role';
import { mediaLimitBytes } from '@/server/lib/item-studio/limits';
import { randomUUID } from 'node:crypto';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import { runtimeGuard } from '@/server/lib/item-studio/runtime';
import { encodeCassette } from '@/server/lib/item-studio/audio';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import sharp from 'sharp';
import z from 'zod';
export const PATH = '/api/item-studio/media';
const steam = z.string().regex(/^7656119[0-9]{10}$/);
const title = z.string().trim().min(1).max(80);
const uuid = z.string().uuid();
const mediaInput = z.object({
  title,
  data: z
    .string()
    .min(4)
    .max(1920000)
    .regex(/^[A-Za-z0-9+/]+={0,2}$/),
});
const encoding = new Set<string>();
async function save(
  user: string,
  kind: 'photo' | 'tape',
  name: string,
  bytes: Buffer,
  seconds: number | null,
  creator: string | null,
) {
  return db.transaction(async (tx) => {
    const owner = await tx.execute(
      sql`SELECT user_id,photo_root FROM resil_item_accounts WHERE user_id=${user} AND steam_id IS NOT NULL FOR UPDATE`,
    );
    if (!owner.rows.length) return null;
    let folder: string | null = null;
    if (kind === 'photo') {
      folder = owner.rows[0].photo_root as string | null;
      if (!folder) {
        folder = randomUUID();
        await tx.execute(
          sql`INSERT INTO "Folder"(id,"userId",name,"createdAt","updatedAt") VALUES(${folder},${user},'Photographs',now(),now())`,
        );
        await tx.execute(sql`UPDATE resil_item_accounts SET photo_root=${folder} WHERE user_id=${user}`);
        await tx.execute(
          sql`UPDATE resil_item_media SET folder_id=${folder} WHERE kind='photo' AND user_id=${user} AND folder_id IS NULL`,
        );
      }
    }
    const id = randomUUID();
    const result =
      await tx.execute(sql`INSERT INTO resil_item_media(id,user_id,kind,title,bytes,seconds,creator_steam,folder_id)
      SELECT ${id},${user},${kind},${name},decode(${bytes.toString('base64')},'base64'),${seconds},${creator},${folder}
      WHERE (SELECT coalesce(sum(octet_length(bytes)),0) FROM resil_item_media WHERE user_id=${user}) + ${bytes.length} <= ${mediaLimitBytes()}
      RETURNING id`);
    if (result.rows.length && kind === 'photo' && creator === null)
      await tx.execute(
        sql`INSERT INTO resil_item_admin_audit(actor,action,details) VALUES(${user},'import photograph',${JSON.stringify({ id })}::jsonb)`,
      );
    return result.rows[0]?.id ?? null;
  });
}
async function jpeg(data: string) {
  const input = Buffer.from(data, 'base64');
  const image = sharp(input, { limitInputPixels: 12000000, failOn: 'warning' });
  const meta = await image.metadata();
  if (!['jpeg', 'png', 'webp'].includes(meta.format ?? '')) throw Error('Unsupported image');
  return image
    .rotate()
    .resize({ width: 1024, height: 1024, fit: 'inside', withoutEnlargement: true })
    .jpeg({ quality: 82 })
    .toBuffer();
}
export default typedPlugin(async (server) => {
  const auth = { preHandler: [userMiddleware] };
  server.get(PATH, auth, async (req, res) => {
    const r = await db.execute(
      sql`SELECT id,title,kind,seconds,share_id,coalesce(folder_id,photo_root) AS folder_id FROM resil_item_media JOIN resil_item_accounts USING(user_id) WHERE user_id=${req.user.id} ORDER BY created_at DESC`,
    );
    return res.header('Cache-Control', 'no-store').send(r.rows);
  });
  server.post(PATH + '/tape', { ...auth, bodyLimit: 2000000 }, async (req, res) => {
    const parsed = mediaInput.safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Invalid audio' });
    const pcm = Buffer.from(parsed.data.data, 'base64');
    if (!pcm.length || pcm.length % 2 || pcm.length > 1440000)
      return res.code(400).send({ error: 'Choose up to 30 seconds of audio' });
    if (encoding.size >= 2 || encoding.has(req.user.id))
      return res.code(429).send({ error: 'Audio converter busy. Try again shortly.' });
    encoding.add(req.user.id);
    try {
      const bytes = await encodeCassette(pcm);
      const seconds = Math.ceil(pcm.length / 480000) * 10;
      const id = await save(req.user.id, 'tape', parsed.data.title, bytes, seconds, null);
      if (!id) return res.code(409).send({ error: 'Check player link and media allowance' });
      return res.code(201).send({ id, seconds });
    } finally {
      encoding.delete(req.user.id);
    }
  });
  server.post(PATH + '/camera', { preHandler: [runtimeGuard], bodyLimit: 2000000 }, async (req, res) => {
    const parsed = mediaInput.extend({ steamId: steam }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const owner = await db.execute(
      sql`SELECT user_id FROM resil_item_accounts WHERE steam_id=${parsed.data.steamId}`,
    );
    if (!owner.rows.length) return res.code(404).send();
    let bytes: Buffer;
    try {
      bytes = await jpeg(parsed.data.data);
    } catch {
      return res.code(400).send();
    }
    const id = await save(
      String(owner.rows[0].user_id),
      'photo',
      parsed.data.title,
      bytes,
      null,
      parsed.data.steamId,
    );
    return id ? res.code(201).send({ id }) : res.code(409).send();
  });
  server.post(PATH + '/import', { ...auth, bodyLimit: 2000000 }, async (req, res) => {
    if (!isAdministrator(req.user.role)) return res.code(403).send();
    const parsed = mediaInput.safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    let bytes: Buffer;
    try {
      bytes = await jpeg(parsed.data.data);
    } catch {
      return res.code(400).send({ error: 'Invalid image' });
    }
    const id = await save(req.user.id, 'photo', parsed.data.title, bytes, null, null);
    return id ? res.code(201).send({ id }) : res.code(409).send();
  });
  server.post(PATH + '/share', auth, async (req, res) => {
    const parsed = z.object({ id: uuid, share: z.boolean() }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const r =
      await db.execute(sql`UPDATE resil_item_media SET share_id=CASE WHEN ${parsed.data.share} THEN coalesce(share_id,${randomUUID()}::uuid) ELSE NULL END
      WHERE id=${parsed.data.id} AND user_id=${req.user.id} AND kind='photo' RETURNING share_id`);
    return r.rows.length ? res.send(r.rows[0]) : res.code(404).send();
  });
  server.get(PATH + '/shared/:id', async (req, res) => {
    const parsed = z.object({ id: uuid }).safeParse(req.params);
    if (!parsed.success) return res.code(404).send();
    const r = await db.execute(
      sql`SELECT encode(bytes,'base64') AS data FROM resil_item_media WHERE share_id=${parsed.data.id} AND kind='photo'`,
    );
    if (!r.rows.length) return res.code(404).send();
    return res
      .header('Cache-Control', 'no-store')
      .header('X-Content-Type-Options', 'nosniff')
      .type('image/jpeg')
      .send(Buffer.from(String(r.rows[0].data), 'base64'));
  });
  server.get(PATH + '/:id', auth, async (req, res) => {
    const parsed = z.object({ id: uuid }).safeParse(req.params);
    if (!parsed.success) return res.code(404).send();
    const r = await db.execute(
      sql`SELECT kind,encode(bytes,'base64') AS data FROM resil_item_media WHERE id=${parsed.data.id} AND user_id=${req.user.id}`,
    );
    if (!r.rows.length) return res.code(404).send();
    return res
      .header('Cache-Control', 'no-store')
      .header('X-Content-Type-Options', 'nosniff')
      .type(r.rows[0].kind === 'photo' ? 'image/jpeg' : 'audio/ogg')
      .send(Buffer.from(String(r.rows[0].data), 'base64'));
  });
  server.post(PATH + '/runtime', { preHandler: [runtimeGuard], bodyLimit: 1024 }, async (req, res) => {
    const parsed = z.object({ steamId: steam, id: uuid }).safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const r =
      await db.execute(sql`SELECT id,kind,title,seconds,creator_steam,encode(bytes,'base64') AS data FROM resil_item_media JOIN resil_item_accounts USING(user_id)
      WHERE id=${parsed.data.id} AND steam_id=${parsed.data.steamId}`);
    return r.rows.length ? res.header('Cache-Control', 'no-store').send(r.rows[0]) : res.code(404).send();
  });
  server.delete(PATH + '/:id', auth, async (req, res) => {
    const parsed = z.object({ id: uuid }).safeParse(req.params);
    if (!parsed.success) return res.code(400).send();
    const outcome = await db.transaction(async (tx) => {
      const row = await tx.execute(
        sql`SELECT id FROM resil_item_media WHERE id=${parsed.data.id} AND user_id=${req.user.id} FOR UPDATE`,
      );
      if (!row.rows.length) return 404;
      const used = await tx.execute(
        sql`SELECT collection_id FROM resil_item_collection_media WHERE media_id=${parsed.data.id} LIMIT 1`,
      );
      if (used.rows.length) return 409;
      await tx.execute(
        sql`DELETE FROM resil_item_media WHERE id=${parsed.data.id} AND user_id=${req.user.id}`,
      );
      return 204;
    });
    return outcome === 409
      ? res.code(409).send({ error: 'Remove the collection that uses this item before deleting it.' })
      : res.code(outcome).send();
  });
});
