import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { parseServerAddress } from './serverAddress.ts';

describe('parseServerAddress', () => {
  it('keeps the https origin and drops a path', () => {
    const parsed = parseServerAddress('https://mng.ankarabt.com/kapi?n=1');
    assert.deepEqual(parsed, { ok: true, origin: 'https://mng.ankarabt.com' });
  });

  it('keeps an explicit port', () => {
    const parsed = parseServerAddress('https://192.168.1.249:8443/gecis');
    assert.deepEqual(parsed, { ok: true, origin: 'https://192.168.1.249:8443' });
  });

  it('rejects http', () => {
    assert.deepEqual(parseServerAddress('http://mng.ankarabt.com'), {
      ok: false,
      error: 'notHttps',
    });
  });

  it('rejects an empty value and a hostless https url', () => {
    assert.equal(parseServerAddress('   ').ok, false);
    assert.deepEqual(parseServerAddress('https://'), { ok: false, error: 'incomplete' });
    assert.deepEqual(parseServerAddress('https://user:secret@mng.ankarabt.com'), {
      ok: false,
      error: 'incomplete',
    });
  });
});
