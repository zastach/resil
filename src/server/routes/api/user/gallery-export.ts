import { db } from '@/lib/db';
import { files } from '@/lib/db/schema';
import { ApiError } from '@/lib/api/errors';
import { datasource } from '@/lib/datasource';
import { secondlyRatelimit } from '@/lib/ratelimits';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { and, eq, inArray, isNull, like } from 'drizzle-orm';
import { ZipArchive } from 'archiver';
import z from 'zod';
export const PATH = '/api/user/gallery-export';
export default typedPlugin(
  async (server) => {
    server.post(
      PATH,
      {
        preHandler: [userMiddleware],
        schema: { body: z.object({ ids: z.array(z.string().max(128)).min(1).max(24) }) },
        ...secondlyRatelimit(5),
      },
      async (req, res) => {
        const rows = await db
          .select({ name: files.name })
          .from(files)
          .where(
            and(
              eq(files.userId, req.user.id),
              inArray(files.id, req.body.ids),
              isNull(files.password),
              like(files.type, 'image/%'),
            ),
          );
        if (rows.length !== req.body.ids.length) throw new ApiError(1028);
        const archive = new ZipArchive({ store: true });
        res
          .header('Content-Type', 'application/zip')
          .header('Content-Disposition', 'attachment; filename="images.zip"');
        res.raw.once('close', () => archive.abort());
        void (async () => {
          for (const [index, row] of rows.entries()) {
            if (archive.destroyed) return;
            const stream = await datasource.get(row.name);
            if (!stream) throw Error('Missing image');
            stream.once('error', (e) => archive.destroy(e));
            archive.append(stream, { name: index + 1 + '-' + row.name.replace(/[^a-zA-Z0-9._-]/g, '_') });
          }
          await archive.finalize();
        })().catch((e) => archive.destroy(e));
        return res.send(archive);
      },
    );
  },
  { name: PATH },
);
