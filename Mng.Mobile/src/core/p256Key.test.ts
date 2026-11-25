import assert from 'node:assert/strict';
import { createPrivateKey, createPublicKey, createVerify, randomFillSync } from 'node:crypto';
import test from 'node:test';

import { keyFromSeed, seedLength, signNonce } from './p256Key.ts';

test('a phone key verifies with the server signature format', () => {
  const seed = new Uint8Array(seedLength());
  randomFillSync(seed);
  const key = keyFromSeed(seed);
  const nonce = 'kapi-kodu';
  const signature = signNonce(key.privateKey, new TextEncoder().encode(nonce));

  createPrivateKey({ key: Buffer.from(key.privateKey), format: 'der', type: 'pkcs8' });
  const publicKey = createPublicKey({ key: Buffer.from(key.publicKey), format: 'der', type: 'spki' });
  const verified = createVerify('SHA256')
    .update(nonce)
    .verify({ key: publicKey, dsaEncoding: 'ieee-p1363' }, Buffer.from(signature));

  assert.equal(signature.length, 64);
  assert.equal(verified, true);
  const encoded = Buffer.from(key.publicKey).toString('base64');
  assert.equal(encoded.length >= 80 && encoded.length <= 400, true);
});

test('a different nonce does not verify', () => {
  const seed = new Uint8Array(seedLength());
  randomFillSync(seed);
  const key = keyFromSeed(seed);
  const signature = signNonce(key.privateKey, new TextEncoder().encode('bir'));
  const publicKey = createPublicKey({ key: Buffer.from(key.publicKey), format: 'der', type: 'spki' });
  const verified = createVerify('SHA256')
    .update('iki')
    .verify({ key: publicKey, dsaEncoding: 'ieee-p1363' }, Buffer.from(signature));

  assert.equal(verified, false);
});
