import assert from 'node:assert/strict';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import Fastify from 'fastify';
import { fastifyMultipart } from '@fastify/multipart';
import { registerMapRoutes } from '../src/server/routes/api/devtools/maps';

test('map hosting enforces access, streams exact bytes, and versions duplicate names', async () => {
  const dir = await mkdtemp(join(tmpdir(), 'resil-map-test-'));
  const app = Fastify();
  await app.register(fastifyMultipart, { limits: { fileSize: 1 } });
  await registerMapRoutes(
    app,
    async (req, res) => {
      if (req.headers.authorization !== 'test-admin') return res.code(403).send({ error: 'Forbidden' });
    },
    () => dir,
  );
  const bytes = Buffer.from('sample exported Rust map bytes');
  const boundary = 'test-map-boundary';
  const upload = (filename: string, auth = 'test-admin') =>
    app.inject({
      method: 'POST',
      url: '/api/devtools/maps',
      headers: { authorization: auth, 'content-type': 'multipart/form-data; boundary=' + boundary },
      payload: Buffer.concat([
        Buffer.from(
          '--' +
            boundary +
            '\r\nContent-Disposition: form-data; name="map"; filename="' +
            filename +
            '"\r\nContent-Type: application/octet-stream\r\n\r\n',
        ),
        bytes,
        Buffer.from('\r\n--' + boundary + '--\r\n'),
      ]),
    });
  try {
    assert.equal((await upload('test.map', 'not-admin')).statusCode, 403);
    assert.equal((await upload('test.png')).statusCode, 400);
    const first = await upload('test.map');
    assert.equal(first.statusCode, 201, first.body);
    const second = await upload('test.map');
    assert.equal(second.statusCode, 201, second.body);
    assert.notEqual(first.json().url, second.json().url);
    const response = await app.inject({ method: 'GET', url: first.json().url });
    assert.equal(response.statusCode, 200);
    assert.deepEqual(response.rawPayload, bytes);
    assert.equal(response.headers['content-type'], 'application/octet-stream');
    assert.equal((await app.inject({ method: 'GET', url: '/api/devtools/maps' })).statusCode, 403);
    const list = await app.inject({
      method: 'GET',
      url: '/api/devtools/maps',
      headers: { authorization: 'test-admin' },
    });
    assert.equal(list.json().maps.length, 2);
    assert.equal((await app.inject({ method: 'GET', url: '/maps/invalid.map' })).statusCode, 404);
  } finally {
    await app.close();
    await rm(dir, { recursive: true, force: true });
  }
});
