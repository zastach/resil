import { randomUUID } from 'node:crypto';
import { db } from '@/lib/db';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';
export const PATH = '/api/item-studio/album';
function folderTree(user: string) {
  return sql`WITH RECURSIVE tree(id,name,parent_id) AS (
   SELECT f.id,f.name,NULL::text FROM "Folder" f JOIN resil_item_accounts a ON a.photo_root=f.id WHERE a.user_id=${user} AND f."userId"=${user}
   UNION SELECT f.id,f.name,f."parentId" FROM "Folder" f JOIN tree t ON f."parentId"=t.id WHERE f."userId"=${user}
 )`;
}
export default typedPlugin(async (server) => {
  const auth = { preHandler: [userMiddleware] };
  server.get(PATH, auth, async (req, res) => {
    const r = await db.execute(
      sql`${folderTree(req.user.id)} SELECT id,name,parent_id FROM tree ORDER BY name`,
    );
    return res.header('Cache-Control', 'no-store').send(r.rows);
  });
  server.get(PATH + '/folder/:id', auth, async (req, res) => {
    const parsed = z.object({ id: z.string().min(1).max(100) }).safeParse(req.params);
    if (!parsed.success) return res.code(400).send();
    const rows = await db.execute(
      sql`SELECT id,title FROM resil_item_media WHERE user_id=${req.user.id} AND kind='photo' AND folder_id=${parsed.data.id} ORDER BY created_at DESC`,
    );
    return res.header('Cache-Control', 'no-store').send(rows.rows);
  });
  server.post(PATH, auth, async (req, res) => {
    const parsed = z
      .object({ name: z.string().trim().min(1).max(64), parent: z.string().min(1).max(100) })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { name, parent } = parsed.data;
    const r = await db.execute(
      sql`${folderTree(req.user.id)} INSERT INTO "Folder"(id,"userId",name,"parentId","createdAt","updatedAt")
       SELECT ${randomUUID()},${req.user.id},${name},id,now(),now() FROM tree WHERE id=${parent} RETURNING id`,
    );
    return r.rows.length
      ? res.code(201).send(r.rows[0])
      : res.code(409).send({ error: 'Folder unavailable' });
  });
  server.post(PATH + '/organize', auth, async (req, res) => {
    const parsed = z
      .object({
        id: z.string().uuid(),
        folder: z.string().min(1).max(100),
        title: z.string().trim().min(1).max(80),
      })
      .safeParse(req.body);
    if (!parsed.success) return res.code(400).send();
    const { id, folder, title } = parsed.data;
    const r = await db.execute(
      sql`${folderTree(req.user.id)} UPDATE resil_item_media SET title=${title},folder_id=${folder} WHERE id=${id} AND kind='photo' AND user_id=${req.user.id} AND EXISTS (SELECT 1 FROM tree WHERE id=${folder}) RETURNING id`,
    );
    return res.code(r.rows.length ? 204 : 404).send();
  });
});
