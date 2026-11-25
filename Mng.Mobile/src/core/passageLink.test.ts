import assert from 'node:assert/strict';
import test from 'node:test';

import { readPassageNonce } from './passageLink.ts';

const origin = 'https://mng.ankarabt.com';

test('reads the nonce when the host matches', () => {
  assert.equal(readPassageNonce(`${origin}/gecis?n=abc`, origin), 'abc');
});

test('rejects another host', () => {
  assert.equal(readPassageNonce('https://example.com/gecis?n=abc', origin), null);
});

test('rejects a bare nonce', () => {
  assert.equal(readPassageNonce('abc', origin), null);
});
