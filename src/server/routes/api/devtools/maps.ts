import { isAdministrator } from '@/lib/role';
import { config } from '@/lib/config';
import { userMiddleware } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { randomUUID } from 'node:crypto';
import { createReadStream, createWriteStream } from 'node:fs';
import { mkdir, readdir, rename, rm, stat, statfs } from 'node:fs/promises';
import { join } from 'node:path';
import { pipeline } from 'node:stream/promises';
import { FastifyInstance, FastifyReply, FastifyRequest } from 'fastify';

export const PATH = '/api/devtools/maps';
const MAX_FILE = 256 * 1024 * 1024;
const MAX_TOTAL = 1024 * 1024 * 1024;
const RESERVED_FREE = 256 * 1024 * 1024;
const validName = /^[a-f0-9]{32}-[A-Za-z0-9_-]{1,100}\.map$/;
let uploading = false;

async function admin(req: FastifyRequest, res: FastifyReply) {
  await userMiddleware(req, res);
  if (!isAdministrator(req.user.role)) return res.code(403).send({ error: 'Administrator access required' });
}

function directory() {
  if (config.datasource.type !== 'local') throw new Error('Map hosting requires local persistent storage');
  return join(config.datasource.local!.directory, '.resil-maps');
}

async function listMaps(dir: string) {
  const entries = await readdir(dir, { withFileTypes: true });
  return Promise.all(
    entries
      .filter((entry) => entry.isFile() && validName.test(entry.name))
      .map(async (entry) => {
        const info = await stat(join(dir, entry.name));
        return {
          name: entry.name,
          size: info.size,
          createdAt: info.mtime.toISOString(),
          url: '/maps/' + entry.name,
        };
      }),
  );
}

export async function registerMapRoutes(
  server: FastifyInstance,
  authorize = admin,
  getDirectory = directory,
) {
  server.get(PATH, { preHandler: authorize }, async (_req, res) => {
    const dir = getDirectory();
    await mkdir(dir, { recursive: true });
    const maps = await listMaps(dir);
    return res.send({
      maps: maps.sort((a, b) => b.createdAt.localeCompare(a.createdAt)),
      maxFile: MAX_FILE,
      maxTotal: MAX_TOTAL,
    });
  });

  server.post(PATH, { onRequest: authorize }, async (req, res) => {
    if (uploading) return res.code(409).send({ error: 'Another map upload is in progress.' });
    if (!req.isMultipart()) return res.code(400).send({ error: 'Select a .map file.' });
    uploading = true;
    let temporary: string | undefined;
    try {
      const dir = getDirectory();
      await mkdir(dir, { recursive: true });
      const used = (await listMaps(dir)).reduce((sum, map) => sum + map.size, 0);
      const free = await statfs(dir);
      const limit = Math.min(MAX_FILE, MAX_TOTAL - used, free.bavail * free.bsize - RESERVED_FREE);
      if (limit <= 12) return res.code(507).send({ error: 'Map storage is full.' });
      let name: string | undefined;
      for await (const part of req.parts({ limits: { fileSize: limit, files: 1, fields: 0, parts: 2 } })) {
        if (part.type !== 'file' || part.fieldname !== 'map')
          return res.code(400).send({ error: 'Expected one map file.' });
        if (!/^[A-Za-z0-9_-]{1,100}\.map$/i.test(part.filename)) {
          part.file.resume();
          return res
            .code(400)
            .send({ error: 'Use a .map filename with letters, numbers, underscores or hyphens.' });
        }
        name = randomUUID().replace(/-/g, '') + '-' + part.filename.slice(0, -4) + '.map';
        temporary = join(dir, '.' + name + '.partial');
        await pipeline(part.file, createWriteStream(temporary, { flags: 'wx', mode: 0o600 }));
        if (part.file.truncated)
          return res.code(413).send({ error: 'Map exceeds the storage or file size limit.' });
      }
      if (!temporary || !name) return res.code(400).send({ error: 'No map uploaded.' });
      const info = await stat(temporary);
      if (info.size <= 12 || info.size > limit) return res.code(400).send({ error: 'Invalid map size.' });
      await rename(temporary, join(dir, name));
      temporary = undefined;
      return res.code(201).send({ name, size: info.size, url: '/maps/' + name });
    } finally {
      try {
        if (temporary) await rm(temporary, { force: true });
      } finally {
        uploading = false;
      }
    }
  });

  server.get<{ Params: { name: string } }>('/maps/:name', async (req, res) => {
    const { name } = req.params;
    if (!validName.test(name)) return res.code(404).send({ error: 'Map not found' });
    const path = join(getDirectory(), name);
    const info = await stat(path).catch(() => null);
    if (!info?.isFile()) return res.code(404).send({ error: 'Map not found' });
    res.header('Content-Length', info.size);
    res.header('Content-Disposition', 'attachment; filename="' + name + '"');
    res.header('X-Content-Type-Options', 'nosniff');
    res.header('Cache-Control', 'public, max-age=31536000, immutable');
    return res.type('application/octet-stream').send(createReadStream(path));
  });
}

export default typedPlugin(async (server) => registerMapRoutes(server));
