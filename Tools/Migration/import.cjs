// Run from any directory: node Tools/Migration/import.cjs /path/to/cheese-cat-bakery [--ui-b1] [--check]
// Read only the approved tree. Never check out, patch or fetch anything in the source repository.
const assert = require('node:assert/strict');
const {createHash} = require('node:crypto');
const {execFileSync} = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');

const snapshot = '00be305ac16c30a72bacf6b056737e0c92be4d76';
const batch = '6001496a9598f392dc586c6b424e5f012090e29e'; // Web PR #187, first 21 shipped UI sprites only.
const batchOnly = process.argv.includes('--ui-b1');
const root = path.resolve(__dirname, '../..');
const source = path.resolve(process.argv[2] || '.');
const check = process.argv.includes('--check');
assert.ok(process.argv[2] && source !== root, 'Pass a separate source checkout');
const git = (...args) => execFileSync('git', ['-C', source, ...args], {maxBuffer: 24 * 1024 * 1024});
const hash = (algo, data) => createHash(algo).update(data).digest('hex');
const oid = data => createHash('sha1').update('blob ' + data.length + '\0').update(data).digest('hex');
function contents(revision, ...paths) {
  const entries = new Map();
  for (const row of git('ls-tree', '-rlz', revision, '--', ...paths).toString().split('\0').filter(Boolean)) {
    const [header, name] = row.split('\t');
    const [mode, type, id, bytes] = header.split(/\s+/);
    if (type === 'blob' && mode.startsWith('100')) entries.set(name, {id, bytes: Number(bytes)});
  }
  return entries;
}
const tree = contents(snapshot);

const manifest = fs.readFileSync(path.join(root, 'manifest/files.txt'), 'utf8').split(/\r?\n/);
const files = manifest.filter(line => line && !line.startsWith('#'));
assert.equal(files.length, 2953);
assert.equal(new Set(files).size, files.length);
assert.equal(files.reduce((sum, name) => sum + tree.get(name).bytes, 0), 722872148);
// Keep the original inventory intact. Reject extra files even if their byte total is unchanged.
const allow = fs.readFileSync(path.join(root, 'manifest/ui-b1.txt'), 'utf8').split(/\r?\n/)
  .filter(line => line && !line.startsWith('#'));
assert.equal(allow.length, 21);
assert.ok(allow.every(name => files.includes(name) && /^www\/assets\/img\/interface\/[a-z_]+\.webp$/.test(name)));
const changed = git('diff', '--name-only', '--no-renames', '-z', snapshot, batch, '--', 'www/assets/img/')
  .toString().split('\0').filter(Boolean);
assert.deepEqual(changed, allow, 'B1 must exactly match #187 runtime images');
const ui = contents(batch, ...allow);
assert.equal(ui.size, allow.length);
assert.equal(allow.reduce((n, name) => n + tree.get(name).bytes, 0), 1_028_832);
assert.equal(allow.reduce((n, name) => n + ui.get(name).bytes, 0), 418_462);
for (const [name, asset] of ui) tree.set(name, asset);
const fonts = ['www/assets/fonts/Jua-Regular.ttf', 'www/assets/fonts/OFL.txt'];
const index = ['source\tgit_blob\tbytes\trole\ttarget\tsha256\twidth\theight'];
const outputs = new Set();
const counts = {};
// A batch-only run must not transcode or write the other source files.
const prior = batchOnly ? fs.readFileSync(path.join(root, 'manifest/migration.tsv'), 'utf8').trimEnd().split(/\r?\n/) : [];
if (batchOnly) assert.equal(prior.length, files.length + fonts.length + 1);

function readOriginal(name) {
  const {id, bytes} = tree.get(name);
  const file = path.join(source, name);
  let data;
  if (fs.existsSync(file) && fs.lstatSync(file).isFile()) data = fs.readFileSync(file);
  if (!data || oid(data) !== id) data = git('cat-file', 'blob', id);
  assert.equal(oid(data), id, name);
  assert.equal(data.length, bytes, name);
  return data;
}

function emit(rel, data) {
  const target = path.join(root, rel);
  assert.ok(target.startsWith(root + path.sep));
  assert.ok(!outputs.has(rel.toLowerCase()), 'Output collision ' + rel);
  outputs.add(rel.toLowerCase());
  if (check) {
    assert.ok(fs.readFileSync(target).equals(data), 'Different output ' + rel);
  } else {
    fs.mkdirSync(path.dirname(target), {recursive: true});
    fs.writeFileSync(target, data);
  }
}

async function run() {
  for (const name of [...files, ...fonts]) {
    assert.ok(!/[\t\r\n]/.test(name) && !name.split('/').includes('..') && !path.isAbsolute(name));
    const {id, bytes} = tree.get(name);
    if (batchOnly && !ui.has(name)) {
      const row = prior[index.length];
      assert.ok(row.startsWith(name + '\t' + id + '\t' + bytes + '\t'), 'Different non-B1 source ' + name);
      index.push(row);
      continue;
    }
    let role = 'art-source', target = '', digest = '', width = '-', height = '-';
    if (name.startsWith('docs/')) role = 'docs-reference';
    if (name.startsWith('art/reference/') || name.startsWith('art/tripo_pass/')) role = 'visual-reference';
    if (name.startsWith('www/assets/img/')) {
      const rel = name.slice('www/assets/img/'.length);
      role = name.endsWith('.json') ? 'image-data' : 'image';
      target = 'Assets/Art/Interface/' + rel.replace(/\.(webp|avif|jpg)$/, '.png');
    } else if (name.startsWith('www/assets/models/')) {
      const rel = name.slice('www/assets/models/'.length);
      if (rel.includes('/')) {
        role = 'web-variant';
        if (name.endsWith('.glb')) assert.ok(tree.has('www/assets/models/' + path.basename(name)), name);
      } else {
        role = name.endsWith('.glb') ? 'model' : 'model-data';
        target = 'Assets/Models/' + rel;
      }
    } else if (fonts.includes(name)) {
      role = 'font-extra';
      target = 'Assets/Fonts/' + path.basename(name);
    }
    if (target) {
      let data = readOriginal(name);
      if (role === 'image') {
        const original = await sharp(data).toColourspace('srgb').ensureAlpha().raw()
          .toBuffer({resolveWithObject: true});
        width = original.info.width;
        height = original.info.height;
        if (!name.endsWith('.png')) {
          data = await sharp(original.data, { raw: { width, height, channels: 4 } })
            .png({compressionLevel: 7, adaptiveFiltering: true}).toBuffer();
        }
        const decoded = await sharp(data).toColourspace('srgb').ensureAlpha().raw()
          .toBuffer({resolveWithObject: true});
        assert.deepEqual([decoded.info.width, decoded.info.height], [width, height], name);
        assert.ok(decoded.data.equals(original.data), 'Changed RGBA pixels ' + name);
      } else if (role === 'image-data') {
        const obj = JSON.parse(data.toString());
        const json = JSON.stringify(obj, (k, v) => typeof v === 'string'
          ? v.replace(/\.(webp|avif|jpg)$/, '.png') : v, 2);
        data = Buffer.from(json + '\n');
      }
      // Preserve the license text while removing trailing spaces from the upstream copy.
      if (name.endsWith('/OFL.txt')) data = Buffer.from(data.toString().replace(/[ \t]+$/gm, ''));
      emit(target, data);
      digest = hash('sha256', data);
    }
    index.push([name, id, bytes, role, target, digest, width, height].join('\t'));
    counts[role] = (counts[role] || 0) + 1;
  }
  if (batchOnly) assert.equal(outputs.size, allow.length);
  emit('manifest/migration.tsv', Buffer.from(index.join('\n') + '\n'));
  console.log(check ? 'Verified' : 'Migrated', snapshot, 'B1', batch, counts);
}
run().catch(err => { console.error(err); process.exitCode = 1; });
