#!/usr/bin/env node
// Offline art preparation with the pinned Migration toolchain. No Unity runtime filters.
'use strict';
const sharp = require('sharp');
const fs = require('node:fs/promises');
const path = require('node:path');
const { createHash } = require('node:crypto');
const base = path.resolve(__dirname, '../../Assets/Art');
const sha = data => createHash('sha256').update(data).digest('hex');
const clamp = (n, low, high) => Math.max(low, Math.min(n, high));
const byte = n => clamp(Math.round(n), 0, 255);
const mean = values => values.reduce((s, x) => s + x, 0) / values.length;
const luma = p => .2126 * p[0] + .7152 * p[1] + .0722 * p[2];

async function source(name, digest) {
  const bytes = await fs.readFile(path.join(base, 'Interface/interface', name + '.png'));
  if (sha(bytes) !== digest) throw new Error('B1 input changed: ' + name);
  const { data, info } = await sharp(bytes).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
  return { data, width: info.width, height: info.height };
}

async function emit(name, width, height, data) {
  const file = path.join(base, 'Atelier', name + '.png');
  if (process.argv.includes('--check')) {
    const existing = await sharp(file).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
    if (existing.info.width !== width || existing.info.height !== height || !existing.data.equals(data))
      throw new Error('Sprite differs from source: ' + name);
  } else {
    await sharp(data, { raw: { width, height, channels: 4 } }).png({ compressionLevel: 9 }).toFile(file);
  }
  console.log(name, width, height, 'RGBA SHA-256', sha(data));
}

// Bilinear sampling at pixel centres. Match ShiftHud's bottom-left UV convention.
function crop(source, u, v, width, height, w, h) {
  const sx = u * source.width, sy = (1 - v - height) * source.height;
  const dx = width * source.width / w, dy = height * source.height / h;
  return Array.from({ length: w*h }, (_, n) => {
    const x = sx + (n % w + .5)*dx - .5, y = sy + (Math.floor(n/w) + .5)*dy - .5;
    const i = Math.floor(x), j = Math.floor(y), a = x-i, b = y-j;
    return [0,1,2,3].map(k => {
      const get = (xx, yy) => source.data[(yy * source.width + xx)*4 + k];
      return (get(i,j)*(1-a)+get(i+1,j)*a)*(1-b)+(get(i,j+1)*(1-a)+get(i+1,j+1)*a)*b;
    });
  });
}

async function bake() {
  const track = await source('oven_track', '9f7e39e876a48eabf28b10cdedf7de8f9a9ff371d1505d2f2f94b9055fb6b1de');
  const fill = await source('oven_fill', 'c0e7dc33d142e4fa12b7b43e77970ac9d2520153103433413b8520dc77de131e');
  const panel = await source('panel', '60c3afc229ac7d359e64dcbd286b21313561d2b4def510decced6639453446a4');

  // Keep the original texture dimensions, stitch rows, alpha and runtime UVs.
  const [u, v, du, dv] = [.38, .195, .434, .43];
  const w = Math.round(du*track.width), h = Math.round(dv*track.height);
  const x0 = Math.round(u*track.width), y0 = Math.round((1-v-dv)*track.height);
  const paper = Array.from({ length: w*h }, (_, n) => {
    const start = 4 * ((y0 + Math.floor(n/w))*track.width + x0 + n%w);
    return track.data.subarray(start, start+4);
  });
  const centre = paper.slice(8*w, -8*w);
  const fibre = [0,1,2].map(k => mean(centre.map(p => p[k])));
  const light = luma(fibre);
  // Exclude the hat. Discard hue before centring the real diagonal weave.
  const cloth = crop(fill, .38, .24, .5, .34, w, h).map(luma);
  const mid = mean(cloth);

  // Nine visible green pixels cannot resolve all the stitches of the long rail.
  // Use three stitch intervals from its centre at the same vertical position.
  const shortPaper = crop(track, 181/track.width, 1-(y0+h)/track.height,
    52/track.width, h/track.height, w, h);

  function band(stitches, tint, repeats, thread) {
    const pixels = Buffer.from(track.data);
    const baseColour = tint.map((c,k) => c * fibre[k] / 255);
    stitches.forEach((p,n) => {
      const x = n%w, y = Math.floor(n/w);
      const sample = cloth[y*w + (x*repeats)%w];
      const grain = clamp((sample-mid)*.75, -14, 14);
      // Protect the embroidery from the weave. Add the same delta to R, G and B.
      const ink = Math.max(0, light - luma(p));
      const delta = grain * Math.max(0, 1-ink/45) - thread(ink);
      const offset = 4 * ((y+y0)*track.width + x+x0);
      baseColour.forEach((c,k) => { pixels[offset+k] = byte(c+delta); });
    });
    return pixels;
  }
  // The wide rail can shrink to its last three visible pixels. The small interval
  // uses a single weave and a softer shoulder to retain its fine stitches.
  await emit('OvenRemainder', track.width, track.height,
    band(paper, [103,106,124], 3, ink => ink*.63));
  await emit('OvenPerfect', track.width, track.height,
    band(shortPaper, [55,195,111], 1, ink => Math.min(ink,70)*.68 + Math.max(0,ink-70)*.15));

  // Use the unprinted centre of the actual receipt as the backdrop, not a flat tint.
  const veil = crop(panel, 180/1200, 154/705, 840/1200, 396/705, 420, 198);
  const tone = mean(veil.map(luma));
  const pixels = Buffer.alloc(420*198*4);
  veil.forEach((p,n) => {
    const delta = clamp((luma(p)-tone)*16, -22, 22);
    pixels.set([57+delta,35+delta,29+delta,p[3]].map(byte), 4*n);
  });
  await emit('ReceiptPaper', 420, 198, pixels);
}

bake().catch(error => { console.error(error.message); process.exitCode = 1; });
