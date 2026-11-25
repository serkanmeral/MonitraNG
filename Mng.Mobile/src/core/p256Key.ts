import { p256 } from '@noble/curves/nist.js';

const ecPublicKeyOid = Uint8Array.of(0x06, 0x07, 0x2a, 0x86, 0x48, 0xce, 0x3d, 0x02, 0x01);
const prime256v1Oid = Uint8Array.of(0x06, 0x08, 0x2a, 0x86, 0x48, 0xce, 0x3d, 0x03, 0x01, 0x07);

export function seedLength(): number {
  const length = p256.lengths.seed;
  if (length == null) {
    throw new Error('Anahtar üretilemedi.');
  }
  return length;
}

export function keyFromSeed(seed: Uint8Array): { privateKey: Uint8Array; publicKey: Uint8Array } {
  const { secretKey } = p256.keygen(seed);
  const point = p256.getPublicKey(secretKey, false);
  return {
    privateKey: pkcs8(secretKey, point),
    publicKey: spki(point),
  };
}

export function signNonce(privateKey: Uint8Array, nonce: Uint8Array): Uint8Array {
  const secret = secretFromPkcs8(privateKey);
  return p256.sign(nonce, secret, {
    prehash: true,
    lowS: true,
    format: 'compact',
    extraEntropy: false,
  });
}

function spki(point: Uint8Array): Uint8Array {
  const bitString = tlv(0x03, concat(Uint8Array.of(0x00), point));
  return tlv(0x30, concat(algorithm(), bitString));
}

function pkcs8(secret: Uint8Array, point: Uint8Array): Uint8Array {
  const ecPrivate = tlv(
    0x30,
    concat(
      Uint8Array.of(0x02, 0x01, 0x01),
      tlv(0x04, secret),
      tlv(0xa1, tlv(0x03, concat(Uint8Array.of(0x00), point))),
    ),
  );
  return tlv(
    0x30,
    concat(Uint8Array.of(0x02, 0x01, 0x00), algorithm(), tlv(0x04, ecPrivate)),
  );
}

function algorithm(): Uint8Array {
  return tlv(0x30, concat(ecPublicKeyOid, prime256v1Oid));
}

function secretFromPkcs8(bytes: Uint8Array): Uint8Array {
  const outer = readTlv(bytes, 0);
  const top = readChildren(outer.value);
  const inner = readTlv(top[2], 0);
  const secret = readChildren(inner.value)[1];
  if (secret == null || secret.length !== 32) {
    throw new Error('Anahtar okunamadı.');
  }
  return secret;
}

function readChildren(value: Uint8Array): Uint8Array[] {
  const children: Uint8Array[] = [];
  let offset = 0;
  while (offset < value.length) {
    const item = readTlv(value, offset);
    children.push(item.value);
    offset = item.next;
  }
  return children;
}

function readTlv(bytes: Uint8Array, offset: number): { value: Uint8Array; next: number } {
  let length = bytes[offset + 1];
  let start = offset + 2;
  if ((length & 0x80) !== 0) {
    const count = length & 0x7f;
    length = 0;
    for (let index = 0; index < count; index += 1) {
      length = (length << 8) | bytes[start + index];
    }
    start += count;
  }
  return { value: bytes.subarray(start, start + length), next: start + length };
}

function tlv(tag: number, value: Uint8Array): Uint8Array {
  const length = derLength(value.length);
  const out = new Uint8Array(1 + length.length + value.length);
  out[0] = tag;
  out.set(length, 1);
  out.set(value, 1 + length.length);
  return out;
}

function derLength(length: number): Uint8Array {
  if (length < 128) {
    return Uint8Array.of(length);
  }
  return Uint8Array.of(0x81, length);
}

function concat(...parts: Uint8Array[]): Uint8Array {
  const size = parts.reduce((sum, part) => sum + part.length, 0);
  const out = new Uint8Array(size);
  let offset = 0;
  for (const part of parts) {
    out.set(part, offset);
    offset += part.length;
  }
  return out;
}
