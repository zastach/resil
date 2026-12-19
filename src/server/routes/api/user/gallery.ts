import { db } from '@/lib/db';
import { ApiError } from '@/lib/api/errors';
import { isAdministrator } from '@/lib/role';
import { secondlyRatelimit } from '@/lib/ratelimits';
import { categories, signs, ratio } from '@/lib/gallery';
import { discordRolePolicy } from '@/lib/oauth/discord-roles';
import { linkedDiscordRole } from '@/server/middleware/discord-roles';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';
export const PATH = '/api/user/gallery';
const key = z.string().min(1).max(128);
const change = z.discriminatedUnion('action', [
  z.object({
    action: z.literal('settings'),
    id: key,
    visibility: z.enum(['Personal', 'Unlisted', 'Public']),
    category: z.enum(categories),
    reuse: z.boolean(),
  }),
  z.object({ action: z.literal('cover'), id: key, image: key.nullable() }),
  z.object({ action: z.literal('star'), id: key, value: z.boolean() }),
  z.object({ action: z.literal('report'), id: key, reason: z.string().trim().min(1).max(300) }),
  z.object({ action: z.literal('moderate'), id: key, hide: z.boolean() }),
]);
const filters = z.object({
  view: z.enum(['albums', 'mine', 'explore', 'favorites', 'reports']).default('explore'),
  folder: key.optional(),
  creator: key.optional(),
  q: z.string().max(128).default(''),
  category: key.optional(),
  sign: key.optional(),
  aspect: key.optional(),
  sort: z.enum(['Newest', 'Popular', 'Most favorited']).default('Newest'),
  page: z.coerce.number().int().min(0).max(50000).default(0),
  group: z.enum(['folders', 'images']).default('images'),
});
const safe = sql`f.type in ('image/jpeg','image/png','image/webp','image/gif','image/avif') and f.password is null and not f.anonymous and f."deletesAt" is null and f."maxViews" is null`;
const joins = sql`from "File" f join "User" u on f."userId"=u.id
 left join "Folder" d on f."folderId"=d.id and d."userId"=u.id
 left join resil_gallery g on g.folder=d.id
 left join resil_hidden h on h.image=f.id`;
const visible = sql`d.public and g.listed and h.image is null and ${safe}`;
async function member(id: string, admin: boolean) {
  if (admin) return;
  const policy = discordRolePolicy();
  if (!policy || !(await linkedDiscordRole(id, policy)))
    throw new ApiError(3017, 'Explore requires verified Rust Empires membership.', 403);
}
export default typedPlugin(
  async (server) => {
    server.get(
      PATH,
      { preHandler: [userMiddleware], schema: { querystring: filters }, ...secondlyRatelimit(10, 60) },
      async (req, res) => {
        const p = req.query,
          me = req.user.id,
          admin = isAdministrator(req.user.role);
        res.header('Cache-Control', 'private, no-store');
        if (p.view === 'albums') {
          return (
            await db.execute(sql`select d.id,d.name,case when not d.public then 'Personal' when g.listed then 'Public' else 'Unlisted' end visibility,
 coalesce(g.category,'Other') category,coalesce(g.reuse,false) reuse,c.name cover from "Folder" d left join resil_gallery g on g.folder=d.id
 left join "File" c on c.id=g.cover and c."folderId"=d.id and c."userId"=d."userId" and c.password is null
 where d."userId"=${me} order by d.name`)
          ).rows;
        }
        const review = p.view === 'reports',
          mine = p.view === 'mine';
        if (review && !admin) throw new ApiError(3000);
        if (!mine) await member(me, admin);
        const terms = [
          mine
            ? sql`f."userId"=${me} and f.type like 'image/%' and f.password is null`
            : review
              ? sql`d.public and g.listed and ${safe} and (h.image is not null or exists(select 1 from resil_reports where image=f.id))`
              : visible,
        ];
        if (p.folder) terms.push(sql`d.id=${p.folder}`);
        if (p.creator) terms.push(sql`u.username=${p.creator}`);
        if (p.category) terms.push(sql`g.category=${p.category}`);
        if (p.sign) terms.push(sql`f.organization->>'variant'=${p.sign}`);
        if (p.aspect) {
          const names = signs.filter((s) => ratio(s.w, s.h) === p.aspect).map((s) => s.name);
          terms.push(
            sql`f.organization->>'variant' in (${sql.join(names.length ? names.map((n) => sql`${n}`) : [sql`null`], sql`,`)})`,
          );
        }
        const starred = sql`exists(select 1 from resil_stars where image=f.id and member=${me})`;
        if (p.view === 'favorites') terms.push(starred);
        const title = sql`coalesce(f.organization->>'displayName',f.name)`;
        const tags = sql`array(select t.name from "_FileToTag" ft join "Tag" t on t.id=ft."B" where ft."A"=f.id and t."userId"=u.id)`;
        if (p.q.trim())
          terms.push(
            sql`strpos(lower(concat_ws(' ',${title},f.name,u.username,d.name,g.category,f.organization->>'variant',array_to_string(${tags},' '))),lower(${p.q.trim()}))>0`,
          );
        const order =
          p.sort === 'Popular'
            ? sql`views desc,`
            : p.sort === 'Most favorited'
              ? sql`stars desc,`
              : sql.empty();
        const result =
          await db.execute(sql`with matches as (select f.id,f.name,f.type,f.size,${title} title,u.username creator,d.id folder,d.name album,g.category,g.reuse,f.organization->>'variant' variant,
 ${starred} starred,(select count(*)::int from resil_stars where image=f.id) stars,
 ${tags} tags, h.image is not null hidden,${review ? sql`array(select reason from resil_reports where image=f.id)` : sql`null`} reports,
 f."createdAt" created,f.views,count(*) over(partition by d.id)::int as count,
 row_number() over(partition by d.id order by (g.cover=f.id) desc nulls last,f."createdAt" desc,f.id) rn
 ${joins} where ${sql.join(terms, sql` and `)})
 select * from matches ${p.group === 'folders' ? sql`where rn=1 and folder is not null` : sql.empty()} order by ${order} created desc,id limit 25 offset ${p.page * 24}`);
        return { admin, items: result.rows.slice(0, 24), more: result.rows.length > 24 };
      },
    );
    server.post(
      PATH,
      { preHandler: [userMiddleware], schema: { body: change }, ...secondlyRatelimit(10, 25) },
      async (req) => {
        const b = req.body,
          me = req.user.id,
          admin = isAdministrator(req.user.role);
        if (b.action === 'settings' || b.action === 'cover') {
          if (b.action === 'settings' && b.visibility === 'Public') await member(me, admin);
          await db.transaction(async (tx) => {
            const owned = await tx.execute(
              sql`select id from "Folder" where id=${b.id} and "userId"=${me} for update`,
            );
            if (!owned.rows.length) throw new ApiError(4001);
            if (b.action === 'cover') {
              if (
                b.image &&
                !(
                  await tx.execute(
                    sql`select id from "File" f where id=${b.image} and "folderId"=${b.id} and "userId"=${me} and ${safe}`,
                  )
                ).rows.length
              )
                throw new ApiError(1028);
              await tx.execute(
                sql`insert into resil_gallery(folder,cover) values(${b.id},${b.image}) on conflict(folder) do update set cover=excluded.cover`,
              );
            } else {
              await tx.execute(
                sql`update "Folder" set public=${b.visibility !== 'Personal'},"updatedAt"=now() where id=${b.id}`,
              );
              await tx.execute(
                sql`insert into resil_gallery(folder,listed,category,reuse) values(${b.id},${b.visibility === 'Public'},${b.category},${b.visibility === 'Public' && b.reuse}) on conflict(folder) do update set listed=excluded.listed,category=excluded.category,reuse=excluded.reuse`,
              );
            }
          });
        } else if (b.action === 'moderate') {
          if (!admin) throw new ApiError(3000);
          await db.transaction(async (tx) => {
            if (b.hide)
              await tx.execute(sql`insert into resil_hidden(image) values(${b.id}) on conflict do nothing`);
            else await tx.execute(sql`delete from resil_hidden where image=${b.id}`);
            await tx.execute(sql`delete from resil_reports where image=${b.id}`);
          });
        } else {
          await member(me, admin);
          const target = sql`select f.id ${joins} where f.id=${b.id} and ${visible}`;
          if (b.action === 'star' && !b.value)
            await db.execute(sql`delete from resil_stars where member=${me} and image=${b.id}`);
          else if (b.action === 'star')
            await db.execute(
              sql`insert into resil_stars(member,image) select ${me},id from (${target}) x on conflict do nothing`,
            );
          else
            await db.execute(
              sql`insert into resil_reports(member,image,reason) select ${me},id,${b.reason} from (${target}) x on conflict(member,image) do update set reason=excluded.reason`,
            );
        }
        return { ok: true };
      },
    );
  },
  { name: PATH },
);
