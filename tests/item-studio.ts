import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';
import { PGlite } from '@electric-sql/pglite';
import { drizzle } from 'drizzle-orm/pglite';
import Fastify from 'fastify';
import sharp from 'sharp';
import { userMiddleware } from '@/server/middleware/user';
import studio from '@/server/routes/api/item-studio';
import phones from '@/server/routes/api/item-studio/phones';
import keys from '@/server/routes/api/item-studio/keys';
import runtime from '@/server/routes/api/item-studio/runtime';
import album from '@/server/routes/api/item-studio/album';
import media from '@/server/routes/api/item-studio/media';
import admin from '@/server/routes/api/item-studio/admin';

test('Item Studio routes enforce ownership and lifecycle rules with a migrated database', async (t) => {
  const pg = new PGlite();
  const app = Fastify();
  app.setErrorHandler((error, req, res) => {
    console.error((error as { cause?: Error }).cause?.message);
    res.code(500).send({ error: 'fixture handler failed' });
  });
  const secret = 'a'.repeat(48);
  const previousToken = process.env.RESIL_ITEM_RUNTIME_TOKEN;
  process.env.RESIL_ITEM_RUNTIME_TOKEN = secret;
  const old = global.__db__;
  global.__db__ = drizzle({ client: pg }) as unknown as typeof old;
  t.after(async () => {
    await app.close();
    await pg.close();
    global.__db__ = old;
    if (previousToken === undefined) delete process.env.RESIL_ITEM_RUNTIME_TOKEN;
    else process.env.RESIL_ITEM_RUNTIME_TOKEN = previousToken;
  });
  await pg.exec(
    "CREATE TABLE \"User\"(id text PRIMARY KEY,role text); INSERT INTO \"User\" VALUES ('a','USER'),('b','SUPERADMIN'),('c','ADMIN')",
  );
  await pg.exec(
    'CREATE TABLE "Folder"(id text PRIMARY KEY,"userId" text REFERENCES "User"(id),name text,"parentId" text,"createdAt" timestamptz,"updatedAt" timestamptz)',
  );
  await pg.exec(await readFile('drizzle/20261129040000_item_studio_links/migration.sql', 'utf8'));
  // Replace only the existing Resil login middleware with session fixtures. Leave
  // Item Studio role checks, SQL ownership predicates, and runtime auth intact.
  app.addHook('onRoute', (route) => {
    if (Array.isArray(route.preHandler) && route.preHandler.includes(userMiddleware))
      route.preHandler = [
        async (req, res) => {
          const id = req.headers['x-fixture'];
          if (id !== 'a' && id !== 'b' && id !== 'c') return res.code(401).send();
          req.user = {
            id,
            role: id === 'a' ? 'USER' : id === 'b' ? 'SUPERADMIN' : 'ADMIN',
          } as typeof req.user;
        },
      ];
  });
  for (const plugin of [studio, phones, keys, runtime, album, media, admin]) await app.register(plugin);
  const first = '76561198000000001',
    second = '76561198000000002',
    third = '76561198000000003';
  async function call(
    method: 'GET' | 'POST' | 'DELETE',
    path: string,
    as: string,
    payload?: object,
    expected = 200,
  ) {
    const headers: Record<string, string> =
      as === 'runtime' ? { authorization: 'Bearer ' + secret } : { 'x-fixture': as };
    const r = await app.inject({ method, url: '/api/item-studio' + path, headers, payload });
    assert.equal(r.statusCode, expected, method + ' ' + path + ' ' + r.body.slice(0, 500));
    return r;
  }
  await call('GET', '', 'guest', undefined, 401);
  for (const [user, steamId] of [
    ['a', first],
    ['b', second],
    ['c', third],
  ]) {
    const { code } = (await call('POST', '/link', user)).json();
    await call('POST', '/runtime/link', 'guest', { steamId, code }, 401);
    await call('POST', '/runtime/link', 'runtime', { steamId, code }, 204);
    await call('POST', '/runtime/link', 'runtime', { steamId, code }, 409);
    assert.equal((await call('GET', '', user)).json().steamId, steamId);
  }
  const speaker = { steamId: first, scale: '2.75' };
  await call('POST', '/runtime/enlarged-speaker', 'a', speaker, 401);
  await call(
    'POST',
    '/runtime/enlarged-speaker',
    'runtime',
    { ...speaker, steamId: '76561198000000003' },
    404,
  );
  for (const scale of ['1', '6.01', '2.751', '2e0', '2,75', 'NaN', ' 3', '3\n']) {
    await call('POST', '/runtime/enlarged-speaker', 'runtime', { ...speaker, scale }, 400);
  }
  for (const scale of ['1.01', '2.75', '6']) {
    const result = await call('POST', '/runtime/enlarged-speaker', 'runtime', { ...speaker, scale });
    assert.equal(result.json().scale, Number(scale));
  }
  await call('POST', '/phones', 'a', { kind: 'desk', number: 12345678 }, 409);
  const { numbers } = (await call('POST', '/phones/offers', 'a', { kind: 'desk' })).json();
  assert.equal(numbers.length, 5);
  const choice = { kind: 'desk', number: numbers[0] };
  await call('POST', '/phones', 'a', choice, 204);
  await call('POST', '/phones', 'a', choice, 409);
  assert.deepEqual((await call('GET', '/phones/directory', 'b')).json(), []);
  await call('POST', '/phones/listing', 'b', { ...choice, listing: 'Takeover' }, 404);
  await call('POST', '/phones/listing', 'a', { ...choice, listing: 'Workshop' }, 204);
  assert.equal((await call('GET', '/phones/directory', 'b')).json()[0].listing, 'Workshop');
  await call('POST', '/runtime/phone', 'runtime', { steamId: second, kind: 'desk' }, 404);
  await call('POST', '/runtime/phone', 'runtime', { steamId: first, kind: 'desk' });
  const { token } = (await call('GET', '/phones', 'a')).json()[0];
  const claim = { token, server: 'dev', wipe: 'wipe1', steamId: first };
  await call('POST', '/runtime/device', 'runtime', { ...claim, steamId: second }, 409);
  const receipts = await Promise.all([
    call('POST', '/runtime/device', 'runtime', claim),
    call('POST', '/runtime/device', 'runtime', claim),
  ]);
  const issue = receipts[0].json().issue_id;
  assert.equal(receipts[1].json().issue_id, issue);
  await call('POST', '/runtime/delivered', 'runtime', { steamId: second, issue }, 404);
  await call('POST', '/runtime/delivered', 'runtime', { steamId: first, issue }, 204);
  await call('POST', '/runtime/device', 'runtime', claim, 409);
  assert.notEqual(
    (await call('POST', '/runtime/device', 'runtime', { ...claim, wipe: 'wipe2' })).json().issue_id,
    issue,
  );
  await call('POST', '/keys', 'a', { label: 'Puzzle', code: 15 }, 403);
  const key = (await call('POST', '/keys', 'a', { label: 'Puzzle' }, 201)).json();
  await call('POST', '/keys/runtime', 'runtime', { steamId: second, code: key.code }, 404);
  await call('POST', '/keys/runtime', 'runtime', { steamId: first, code: key.code });
  for (const [user, privileged] of [
    ['a', false],
    ['b', true],
    ['c', true],
  ] as const) {
    assert.equal((await call('GET', '', user)).json().admin, privileged);
    await call('GET', '/admin', user, undefined, privileged ? 200 : 403);
  }
  await call('POST', '/keys', 'c', { label: 'Admin exact key', code: 16 }, 201);
  const photo = {
    title: 'Lobby',
    data: (
      await sharp({ create: { width: 8, height: 8, channels: 3, background: 'red' } })
        .jpeg()
        .toBuffer()
    ).toString('base64'),
  };
  await call('POST', '/media/import', 'a', photo, 403);
  await call('POST', '/media/import', 'c', photo, 201);
  const { id } = (await call('POST', '/media/camera', 'runtime', { steamId: first, ...photo }, 201)).json();
  await call('GET', '/media/' + id, 'b', undefined, 404);
  await call('POST', '/media/runtime', 'runtime', { id, steamId: second }, 404);
  const root = (await call('GET', '/album', 'a')).json()[0];
  assert.equal(root.name, 'Photographs');
  const folder = (await call('POST', '/album', 'a', { parent: root.id, name: 'Lobby' }, 201)).json();
  await call('POST', '/album/organize', 'a', { id, folder: folder.id, title: 'Entrance' }, 204);
  await call('POST', '/album', 'b', { parent: root.id, name: 'Takeover' }, 409);
  const { share_id } = (await call('POST', '/media/share', 'a', { id, share: true })).json();
  assert.match(
    (await call('GET', '/media/shared/' + share_id, 'guest')).headers['content-type'] as string,
    /image\/jpeg/,
  );
  await call('POST', '/media/share', 'a', { id, share: false });
  await call('GET', '/media/shared/' + share_id, 'guest', undefined, 404);
  const { spawnSync } = await import('node:child_process');
  if (spawnSync('ffmpeg', ['-version']).status === 0) {
    const tape = (
      await call(
        'POST',
        '/media/tape',
        'a',
        { title: 'Broadcast', data: Buffer.alloc(22 * 48000).toString('base64') },
        201,
      )
    ).json();
    assert.equal(tape.seconds, 30);
    const audio = await call('GET', '/media/' + tape.id, 'a');
    assert.equal(audio.rawPayload.toString('ascii', 0, 4), 'OggS');
    await call('POST', '/media/share', 'a', { id: tape.id, share: true }, 404);
  }
  await call(
    'POST',
    '/admin/collections',
    'b',
    { name: 'Foreign media', entries: [{ kind: 'media', id }] },
    409,
  );
  const collection = (
    await call(
      'POST',
      '/admin/collections',
      'b',
      { name: 'Department Null', entries: [{ kind: 'key', code: 32 }] },
      201,
    )
  ).json();
  await call(
    'POST',
    '/admin/runtime',
    'runtime',
    { actor: first, recipient: second, id: collection.id, index: 0 },
    404,
  );
  const result = (
    await call('POST', '/admin/runtime', 'runtime', {
      actor: second,
      recipient: first,
      id: collection.id,
      index: 0,
    })
  ).json();
  assert.deepEqual(result.item, { kind: 'key', code: 32 });
  const adminCollection = (
    await call(
      'POST',
      '/admin/collections',
      'c',
      { name: 'Admin puzzle', entries: [{ kind: 'key', code: 16 }] },
      201,
    )
  ).json();
  await call(
    'POST',
    '/admin/runtime',
    'runtime',
    { actor: second, recipient: first, id: adminCollection.id, index: 0 },
    404,
  );
  const adminResult = await call('POST', '/admin/runtime', 'runtime', {
    actor: third,
    recipient: first,
    id: adminCollection.id,
    index: 0,
  });
  assert.deepEqual(adminResult.json().item, { kind: 'key', code: 16 });
  await call('POST', '/admin/override', 'runtime', { actor: third, number: 12345678, entity: '1' }, 204);
  await call('POST', '/admin/override', 'runtime', { actor: first, number: 12345678, entity: '1' }, 403);
});
