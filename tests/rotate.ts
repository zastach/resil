import { test } from 'node:test';
import assert from 'node:assert/strict';
import { rotateImage, rotationMatrix } from '@/lib/client/upload/rotate';
test('quarter turns place each source pixel in a rectangular destination', () => {
  const input = ['abc', 'def'];
  for (const [turns, expected] of [
    ['abc', 'def'],
    ['da', 'eb', 'fc'],
    ['fed', 'cba'],
    ['cf', 'be', 'ad'],
  ].entries()) {
    const [a, b, c, d, e, f] = rotationMatrix(turns, 3, 2);
    const output = expected.map((row) => Array(row.length).fill(' '));
    input.forEach((row, y) =>
      [...row].forEach((v, x) => {
        output[Math.floor(b * (x + 0.5) + d * (y + 0.5) + f)][Math.floor(a * (x + 0.5) + c * (y + 0.5) + e)] =
          v;
      }),
    );
    assert.deepEqual(
      output.map((row) => row.join('')),
      expected,
    );
  }
});
test('reset returns the exact original', async () => {
  const original = new File(['original'], 'sign.png');
  assert.equal(await rotateImage(original, 0), original);
});
