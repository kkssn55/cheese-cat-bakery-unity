#!/usr/bin/env node
// Lighter meshes for the town models, for when a piece is small on the screen (checklist 4-8).
//
//   node Tools/Migration/derive_town_detail.mjs            write the index lists and the Core table
//   node Tools/Migration/derive_town_detail.mjs --check    compare with what is committed
//
// Every model of the town plan (Tools/Migration/town_plan.json) is simplified to LEVELS error limits
// with meshoptimizer. A lighter mesh keeps a subset of the model's own vertices: no vertex moves, no
// new picture, no new model file. So only triangle index lists are stored, in
// Assets/Editor/TownDetail.bytes, and the Editor builds the meshes from the imported model
// (TownArt.Load). The error the simplifier reports for each list goes to
// Assets/Scripts/Core/TownDetailData.cs; TownDetail picks a level only where that error stays under
// its budget of screen pixels.
//
// Assets/Models must hold the real model bytes (git lfs pull).
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { MeshoptSimplifier } from 'meshoptimizer';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const check = process.argv.includes('--check');
// Error limits as a share of the model's largest extent. Position, normal and picture coordinates all
// count towards the error; collapses may cross the seams of the picture.
const LEVELS = [0.015, 0.04];
const WEIGHTS = [0.5, 0.5, 0.5, 1, 1];
const FLAGS = ['Permissive'];
const SAMPLES = 8;

await MeshoptSimplifier.ready;
const plan = JSON.parse(fs.readFileSync(path.join(here, 'town_plan.json'), 'utf8'));

function readGlb(id) {
  const bytes = fs.readFileSync(path.join(root, 'Assets/Models', `town_${id}.glb`));
  if (bytes.toString('latin1', 0, 4) !== 'glTF') throw new Error(`Assets/Models/town_${id}.glb is not a GLB (run git lfs pull)`);
  const jsonLength = bytes.readUInt32LE(12);
  const gltf = JSON.parse(bytes.toString('utf8', 20, 20 + jsonLength));
  const bin = bytes.subarray(20 + jsonLength + 8);
  if (gltf.meshes.length !== 1 || gltf.meshes[0].primitives.length !== 1) throw new Error(`town_${id}: expected one primitive`);
  const primitive = gltf.meshes[0].primitives[0];
  if ((primitive.mode ?? 4) !== 4) throw new Error(`town_${id}: not a triangle list`);
  const floats = (name, width) => {
    const a = gltf.accessors[primitive.attributes[name]];
    if (!a || a.componentType !== 5126 || a.type !== `VEC${width}`) throw new Error(`town_${id}: ${name} is not float VEC${width}`);
    const v = gltf.bufferViews[a.bufferView], stride = v.byteStride || width * 4, start = (v.byteOffset || 0) + (a.byteOffset || 0);
    const out = new Float32Array(a.count * width);
    for (let i = 0; i < a.count; i++) for (let k = 0; k < width; k++) out[i * width + k] = bin.readFloatLE(start + i * stride + k * 4);
    return out;
  };
  const positions = floats('POSITION', 3), normals = floats('NORMAL', 3), coords = floats('TEXCOORD_0', 2);
  const a = gltf.accessors[primitive.indices];
  if (!a || a.type !== 'SCALAR' || (a.componentType !== 5123 && a.componentType !== 5125)) throw new Error(`town_${id}: no 16 or 32 bit indices`);
  const v = gltf.bufferViews[a.bufferView], wide = a.componentType === 5125, start = (v.byteOffset || 0) + (a.byteOffset || 0);
  if (v.byteStride) throw new Error(`town_${id}: strided indices`);
  const indices = new Uint32Array(a.count);
  for (let i = 0; i < a.count; i++) indices[i] = wide ? bin.readUInt32LE(start + i * 4) : bin.readUInt16LE(start + i * 2);
  const count = positions.length / 3;
  if (normals.length !== count * 3 || coords.length !== count * 2) throw new Error(`town_${id}: attribute counts differ`);
  if (count > 65535 || indices.length % 3 || indices.some((i) => i >= count)) throw new Error(`town_${id}: indices out of range`);
  return { positions, normals, coords, indices, count };
}

const parts = [], triangles = [], errors = [];
const u16 = (v) => { const b = Buffer.alloc(2); b.writeUInt16LE(v); return b; };
const u32 = (v) => { const b = Buffer.alloc(4); b.writeUInt32LE(v); return b; };
const f32 = (v) => { const b = Buffer.alloc(4); b.writeFloatLE(v); return b; };
// File: "CCTD", version, models, levels, then per model: name, vertex count, triangle count, three
// whole triangles and SAMPLES vertices of the model file to recognise the imported mesh by, then per
// level a triangle count and its 16 bit indices. Indices and corners are those of the model file.
parts.push(Buffer.from('CCTD', 'latin1'), u16(1), u16(plan.models.length), u16(LEVELS.length), u16(SAMPLES));
let full = 0;
for (const model of plan.models) {
  if (model.id !== plan.ground.id && !plan.pieces.some((p) => p.id === model.id)) throw new Error(`${model.id} is not placed`);
  const g = readGlb(model.id), count = g.indices.length / 3;
  if (count !== model.triangles) throw new Error(`${model.id}: ${count} triangles, the plan has ${model.triangles}`);
  full += count;
  const name = Buffer.from(`town_${model.id}`, 'latin1');
  parts.push(u16(name.length), name, u32(g.count), u32(count));
  for (const t of [0, count >> 1, count - 1]) parts.push(u32(t), u16(g.indices[t * 3]), u16(g.indices[t * 3 + 1]), u16(g.indices[t * 3 + 2]));
  for (let k = 0; k < SAMPLES; k++) {
    const i = Math.floor(k * (g.count - 1) / (SAMPLES - 1));
    parts.push(u32(i), f32(g.positions[i * 3]), f32(g.positions[i * 3 + 1]), f32(g.positions[i * 3 + 2]));
  }
  const attributes = new Float32Array(g.count * 5);
  for (let i = 0; i < g.count; i++) {
    attributes.set(g.normals.subarray(i * 3, i * 3 + 3), i * 5);
    attributes.set(g.coords.subarray(i * 2, i * 2 + 2), i * 5 + 3);
  }
  const extent = MeshoptSimplifier.getScale(g.positions, 3);
  let before = count;
  for (const limit of LEVELS) {
    const [list, error] = MeshoptSimplifier.simplifyWithAttributes(g.indices, g.positions, 3, attributes, 5, WEIGHTS, null, 0, limit, FLAGS);
    const kept = list.length / 3;
    if (!kept || list.length % 3 || kept > before || error > limit * 1.0001) throw new Error(`${model.id}: simplifier returned ${kept} triangles at error ${error}`);
    before = kept;
    triangles.push(kept);
    // Model units, rounded up so that the budget is never overstated.
    errors.push(Math.ceil(error * extent * 1e5) / 1e5);
    const data = Buffer.alloc(list.length * 2);
    for (let i = 0; i < list.length; i++) data.writeUInt16LE(list[i], i * 2);
    parts.push(u32(kept), data);
  }
}
const pack = Buffer.concat(parts);

const lines = [];
lines.push('// Generated by Tools/Migration/derive_town_detail.mjs from the town models. Do not edit by hand.');
lines.push('namespace CheeseCat');
lines.push('{');
lines.push('    public static partial class TownDetail');
lines.push('    {');
lines.push('        // Lighter meshes of every model, in the order of TownPlan\'s models, lightest last: triangles, and');
lines.push('        // how far the mesh strays from the full one, in the model file\'s own units (never understated).');
lines.push(`        public const int Levels = ${LEVELS.length};`);
lines.push('        static readonly int[] TriangleTable =');
lines.push('        {');
for (let i = 0; i < plan.models.length; i++) lines.push(`            ${triangles.slice(i * LEVELS.length, (i + 1) * LEVELS.length).join(', ')}, // town_${plan.models[i].id}`);
lines.push('        };');
lines.push('        static readonly float[] ErrorTable =');
lines.push('        {');
for (let i = 0; i < plan.models.length; i++) lines.push(`            ${errors.slice(i * LEVELS.length, (i + 1) * LEVELS.length).map((v) => v.toString() + 'f').join(', ')},`);
lines.push('        };');
lines.push('    }');
lines.push('}');
const source = lines.join('\n') + '\n';

const packPath = path.join(root, 'Assets/Editor/TownDetail.bytes'), sourcePath = path.join(root, 'Assets/Scripts/Core/TownDetailData.cs');
if (check) {
  if (!fs.existsSync(packPath) || !fs.readFileSync(packPath).equals(pack) || fs.readFileSync(sourcePath, 'utf8') !== source) {
    console.error('Town detail differs from the models');
    process.exit(1);
  }
} else {
  fs.writeFileSync(packPath, pack);
  fs.writeFileSync(sourcePath, source);
}
console.log('models', plan.models.length, 'triangles', full, 'lighter', LEVELS.map((limit, k) =>
  `${limit}: ${triangles.filter((_, i) => i % LEVELS.length === k).reduce((a, b) => a + b, 0)}`).join(' '), 'bytes', pack.length);
