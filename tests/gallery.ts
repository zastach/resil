import { test } from 'node:test';
import assert from 'node:assert/strict';
import { PGlite } from '@electric-sql/pglite';
import { drizzle } from 'drizzle-orm/pglite';
import { migrate } from 'drizzle-orm/pglite/migrator';
import { relations } from '@/lib/db/relations';
import gallery from '@/server/routes/api/user/gallery';
import { files, folders, users, tags, filesToTags } from '@/lib/db/schema';
import { sql } from 'drizzle-orm';
test('gallery opt-in, ownership, filtering, reports and revocation', async (t) => {
  const client = new PGlite();
  const database = drizzle({ client, relations });
  const previous = globalThis.__db__;
  globalThis.__db__ = database;
  t.after(async () => {
    globalThis.__db__ = previous;
    await client.close();
  });
  await migrate(database, { migrationsFolder: 'drizzle' });
  for (const id of ['one', 'two']) await database.insert(users).values({ id, username: id, token: id });
  await database.insert(folders).values({ id: 'shop', userId: 'one', name: 'Booth', public: true });
  const item = { folderId: 'shop', userId: 'one', size: 100, type: 'image/png' };
  await database.insert(files).values([
    {
      ...item,
      id: 'a',
      name: 'a.png',
      organization: {
        variant: 'XL Picture Frame',
        displayName: 'Open',
        sourceName: 'secret.png',
        groupId: 'a',
      },
    },
    { ...item, id: 'b', name: 'b.png', anonymous: true },
    { ...item, id: 'c', name: 'c.png', password: 'locked' },
    { ...item, id: 'd', name: 'd.png', userId: 'two' },
  ]);
  await database.insert(tags).values({ id: 'tag', color: 'red', name: 'rust', userId: 'one' });
  await database.insert(filesToTags).values({ fileId: 'a', tagId: 'tag' });
  let id = 'one',
    role = 'ADMIN';
  type Handler = (value: Record<string, unknown>) => Promise<any>;
  const handlers: Record<string, Handler> = {};
  for (const method of ['get', 'post']) handlers[method] = async () => assert.fail();
  const server = Object.fromEntries(
    ['get', 'post'].map((method) => [
      method,
      (_: string, opts: any, fn: any) => {
        handlers[method] = (value) =>
          fn(
            {
              user: { id, role },
              query: opts.schema.querystring?.parse(value),
              body: opts.schema.body?.parse(value),
            },
            { header() {} },
          );
      },
    ]),
  );
  await gallery(server as never, {}, () => {});
  const { get, post } = handlers;
  const publish = {
    id: 'shop',
    action: 'settings',
    visibility: 'Public',
    category: 'Shop Signs',
    reuse: true,
  };
  assert.deepEqual((await get({})).items, []);
  assert.equal((await get({ view: 'albums' }))[0].visibility, 'Unlisted');
  id = 'two';
  await assert.rejects(post(publish));
  id = 'one';
  await post(publish);
  assert.equal((await get({})).items.length, 1);
  for (const q of ['rust', 'OPEN', 'booth', 'one', 'Shop Signs']) {
    const result = await get({ q, aspect: '1:1', sign: 'XL Picture Frame', group: 'folders' });
    assert.equal(result.items[0].id, 'a');
    assert(!JSON.stringify(result).includes('secret.png'));
  }
  assert.equal((await get({ aspect: '2:1' })).items.length, 0);
  await post({ action: 'cover', id: 'shop', image: 'a' });
  assert.equal((await get({ view: 'albums' }))[0].cover, 'a.png');
  id = 'two';
  await post({ action: 'star', id: 'a', value: true });
  assert.equal((await get({ view: 'favorites' })).items[0].stars, 1);
  await post({ action: 'report', id: 'a', reason: 'review' });
  role = 'USER';
  await assert.rejects(get({ view: 'reports' }));
  await assert.rejects(post({ action: 'moderate', id: 'a', hide: true }));
  role = 'ADMIN';
  assert.deepEqual((await get({ view: 'reports' })).items[0].reports, ['review']);
  await post({ action: 'moderate', id: 'a', hide: true });
  assert.equal((await get({ view: 'favorites' })).items.length, 0);
  await post({ action: 'moderate', id: 'a', hide: false });
  assert.equal((await get({})).items.length, 1);
  await database.execute(sql`update "Folder" set public=false`);
  await database.execute(sql`update "Folder" set public=true`);
  assert.equal((await get({})).items.length, 0);
});
