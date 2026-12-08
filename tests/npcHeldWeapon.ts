import { test } from 'node:test';
import assert from 'node:assert/strict';
import { heldWeaponOptions, validHeldWeapon } from '../src/lib/npc-held-weapon';

test('legacy and unarmed NPCs remain valid', () => {
  assert(validHeldWeapon(undefined));
  assert(validHeldWeapon(null));
});

test('every portable weapon option is valid with a default or Workshop skin', () => {
  for (const option of heldWeaponOptions) {
    assert(validHeldWeapon({ shortname: option.value, skinId: '0' }));
    assert(validHeldWeapon({ shortname: option.value, skinId: '18446744073709551615' }));
  }
});

test('rejects mounted weapons, non-weapons, malformed values and out-of-range skins', () => {
  for (const value of [
    { shortname: '50cal.mounted', skinId: '0' },
    { shortname: 'wood', skinId: '0' },
    { shortname: 'rifle.ak', skinId: '18446744073709551616' },
    { shortname: 'rifle.ak', skinId: '-1' },
    { shortname: 'rifle.ak', skinId: 123 },
    { shortname: 'rifle.ak' },
    [],
    'rifle.ak',
  ]) assert(!validHeldWeapon(value));
});
