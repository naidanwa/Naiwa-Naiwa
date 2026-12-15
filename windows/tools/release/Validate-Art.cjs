'use strict';
// Only exact, hashed generator output may be passed to the official installer.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const assert = require('node:assert/strict');
const root = process.argv[2];
assert(root && process.argv.length === 3, 'Pass the newly generated runtime path');
assert(fs.lstatSync(root).isDirectory(), 'Runtime must be a non-link directory');
assert.deepEqual(fs.readdirSync(root).sort(), ['ART_RELEASE.json','素材','角色']);
const listFile = path.join(root, 'ART_RELEASE.json');
assert(fs.lstatSync(listFile).isFile() && fs.statSync(listFile).size <= 1024 * 1024);
const data = JSON.parse(fs.readFileSync(listFile,'utf8'));
assert.equal(data.schema, 1);
assert.equal(data.pack, 'naiwa-original-preview-1');
assert(Array.isArray(data.files) && data.files.length >= 8 && data.files.length <= 2048);
const allowed = /^(?:素材|角色)(?:\/[\p{L}\p{N}][\p{L}\p{N}_.-]{0,99})+\.(?:png|jpe?g|ico|wav|frames|pbgra\.gz|txt)$/u;
const actual = new Set(), folded = new Set();
const skip = /^(?:AUX|CON|NUL|PRN|COM[0-9]|LPT[0-9])(?:\.|$)/i;
let total = 0;
function visit(dir, sub) {
  for (const name of fs.readdirSync(dir)) {
    const rel = sub + '/' + name;
    const full = path.join(dir, name);
    const st = fs.lstatSync(full);
    assert(!skip.test(name) && !name.endsWith('.') && name.normalize() === name && rel.length <= 190, 'Invalid file/path: ' + rel);
    assert(!folded.has(rel.toLowerCase()), 'Case collision: ' + rel);
    folded.add(rel.toLowerCase());
    if (st.isDirectory()) {
      assert(/^[\p{L}\p{N}][\p{L}\p{N}_.-]{0,99}$/u.test(name), 'Unsafe folder');
      visit(full, rel);
    } else {
      assert(st.isFile() && !st.isSymbolicLink(), 'Invalid file type');
      assert(allowed.test(rel), 'Asset type/path not allowed: ' + rel);
      assert(st.size > 0 && st.size <= 64 * 1024 * 1024);
      actual.add(rel);
      total += st.size;
    }
  }
}
for (const name of ['素材','角色']) {
  const dir = path.join(root, name);
  assert(fs.lstatSync(dir).isDirectory() && fs.readdirSync(dir).length > 0);
  visit(dir, name);
}
assert(total > 0 && total <= 256 * 1024 * 1024);
assert(actual.has('素材/body-standard.png'), 'Startup body required');
assert.equal(actual.size, data.files.length, 'Manifest size mismatch');
for (const f of data.files) {
  assert(f && typeof f.path === 'string' && allowed.test(f.path) && actual.delete(f.path), 'Unlisted, duplicate or invalid asset');
  assert(Number.isSafeInteger(f.size) && f.size > 0 && /^[a-f0-9]{64}$/.test(f.sha256));
  const b = fs.readFileSync(path.join(root, f.path));
  assert.equal(b.length, f.size, f.path + ' size mismatch');
  const hash = crypto.createHash('sha256').update(b).digest('hex');
  assert.equal(hash, f.sha256, f.path + ' hash mismatch');
}
assert.equal(actual.size,0);
console.log('Validated ' + data.files.length + ' original-pack files (' + total + ' bytes).');
