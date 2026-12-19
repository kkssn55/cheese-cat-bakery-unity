#!/usr/bin/env node
// Town layout for the Unity scene, read from the frozen web checkout. Read-only on that side.
//
//   node Tools/Migration/derive_town.mjs ../cheese-cat-bakery            write the plan
//   node Tools/Migration/derive_town.mjs ../cheese-cat-bakery --check    compare with the committed plan
//
// It asks the web data modules (www/js/data/town_*.js) what stands on the island when every plot is
// owned and every zone has reached its last stage, fits each model into its place the way the web
// does (game/town_props.js fitGLB) and writes one transform per piece. Only pieces with a model in
// Assets/Models are kept: 2D stickers without a 3D replacement, wall and air props and shapes the
// web drew in code are left out.
//
// The same run decides the island: one outline (an ellipse along the screen axes of the fixed
// camera) that the camera boundary, the fog and the ground all read, the approved hill model that is
// laid flat as the ground, the fog colours picked from the approved town backdrops, and one compact
// copy of each model's own paint under Assets/Art/Town.
import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const sharp = createRequire(import.meta.url)('sharp');
const root = path.resolve(here, '../..');
const web = path.resolve(process.argv[2] || '');
const check = process.argv.includes('--check');
if (!fs.existsSync(path.join(web, 'www/js/data/town_plots.js'))) {
  console.error('Usage: derive_town.mjs <web checkout> [--check]');
  process.exit(2);
}
const data = (name) => import(pathToFileURL(path.join(web, 'www/js/data', name)).href);
const town = await data('town.js');
const plots = await data('town_plots.js');
const content = await data('town_content.js');
const scenery = await data('town_scenery.js');
const ground = await data('town_ground.js');
const deco = await data('town_deco.js');

const models = path.join(root, 'Assets/Models');
const has = new Set(fs.readdirSync(models).filter((f) => /^town_.*\.glb$/.test(f)).map((f) => f.slice(5, -4)));
// "얼굴 있는 빵은 빼줘" (web data/town_ground.js HAMLET_FACE_FOODS): never placed.
const faces = new Set(ground.HAMLET_FACE_FOODS);
// Models that failed the web's own render review (data/town_deco.js QA_FAIL), such as the cat lighthouse
// that has no picture and renders white: not placed until an approved picture exists.
const failed = new Set(Object.keys(deco.QA_FAIL));

// ───────── model geometry ─────────
function readGlb(id) {
  const bytes = fs.readFileSync(path.join(models, `town_${id}.glb`));
  if (bytes.toString('latin1', 0, 4) !== 'glTF') throw new Error(`Assets/Models/town_${id}.glb is not a GLB (run git lfs pull)`);
  const jsonLength = bytes.readUInt32LE(12);
  const gltf = JSON.parse(bytes.toString('utf8', 20, 20 + jsonLength));
  const bin = bytes.subarray(20 + jsonLength + 8);
  const nodes = gltf.nodes.filter((n) => n.mesh !== undefined);
  if (gltf.nodes.length !== 1 || nodes.length !== 1 || gltf.meshes.length !== 1 || gltf.meshes[0].primitives.length !== 1)
    throw new Error(`town_${id}: expected one node with one primitive`);
  const node = nodes[0];
  if (node.rotation && node.rotation.some((v, i) => Math.abs(v - (i === 3 ? 1 : 0)) > 1e-9) || node.matrix)
    throw new Error(`town_${id}: rotated node`);
  const scale = node.scale || [1, 1, 1], move = node.translation || [0, 0, 0];
  if (Math.abs(scale[0] - scale[1]) > 1e-6 || Math.abs(scale[0] - scale[2]) > 1e-6) throw new Error(`town_${id}: uneven node scale`);
  const primitive = gltf.meshes[0].primitives[0];
  const accessor = gltf.accessors[primitive.attributes.POSITION];
  const view = gltf.bufferViews[accessor.bufferView];
  const stride = view.byteStride || 12, start = (view.byteOffset || 0) + (accessor.byteOffset || 0);
  const points = new Float32Array(accessor.count * 3);
  for (let i = 0; i < accessor.count; i++)
    for (let k = 0; k < 3; k++) points[i * 3 + k] = bin.readFloatLE(start + i * stride + k * 4);
  const material = gltf.materials[primitive.material];
  if ((material.alphaMode || 'OPAQUE') !== 'OPAQUE') throw new Error(`town_${id}: not opaque`);
  const index = material.pbrMetallicRoughness?.baseColorTexture?.index;
  let image = null;
  if (index !== undefined) {
    const source = gltf.images[gltf.textures[index].source], v = gltf.bufferViews[source.bufferView];
    image = bin.subarray(v.byteOffset || 0, (v.byteOffset || 0) + v.byteLength);
  }
  const triangles = (primitive.indices !== undefined ? gltf.accessors[primitive.indices].count : accessor.count) / 3;
  // Clay models carry one colour and no picture; a few pictures are tinted. glTF stores the colour
  // linear; the scene shades in sRGB.
  const factor = material.pbrMetallicRoughness?.baseColorFactor || [1, 1, 1, 1];
  if (!image && primitive.attributes.COLOR_0 !== undefined) throw new Error(`town_${id}: vertex colours`);
  const tint = factor.slice(0, 3).map((v) => (v <= 0.0031308 ? v * 12.92 : 1.055 * Math.pow(v, 1 / 2.4) - 0.055));
  return { id, points, min: accessor.min, max: accessor.max, scale: scale[0], move, image, triangles, tint, twoSided: !!material.doubleSided };
}
const glbs = new Map();
const glb = (id) => { if (!glbs.has(id)) glbs.set(id, readGlb(id)); return glbs.get(id); };

/** The web's fitGLB: tilt, measure, shrink into foot × h, stand on the ground, sink. All in web axes. */
function fit(id, def) {
  const g = glb(id), tilt = def.tilt ? def.tilt[0] : 0;
  if (def.tilt && (def.tilt[1] || def.tilt[2])) throw new Error(`${id}: tilt about another axis`);
  const c = Math.cos(tilt), s = Math.sin(tilt);
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  const p = g.points;
  for (let i = 0; i < p.length; i += 3) {
    const x = p[i] * g.scale + g.move[0], y0 = p[i + 1] * g.scale + g.move[1], z0 = p[i + 2] * g.scale + g.move[2];
    const y = y0 * c - z0 * s, z = y0 * s + z0 * c;
    if (x < lo[0]) lo[0] = x; if (x > hi[0]) hi[0] = x;
    if (y < lo[1]) lo[1] = y; if (y > hi[1]) hi[1] = y;
    if (z < lo[2]) lo[2] = z; if (z > hi[2]) hi[2] = z;
  }
  const size = [hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]];
  const wd = def.foot || def.fit;
  const k = Math.min((wd?.[0] ?? Infinity) / (size[0] || 1), (def.h ?? Infinity) / (size[1] || 1), (wd?.[1] ?? Infinity) / (size[2] || 1));
  if (!Number.isFinite(k) || k <= 0) throw new Error(`${id}: no size`);
  // Offset that puts the bottom centre of the tilted, scaled model at the origin.
  const offset = [-(lo[0] + hi[0]) / 2 * k, -lo[1] * k - (def.sink || 0), -(lo[2] + hi[2]) / 2 * k];
  return { k, tilt, offset, size: size.map((v) => v * k) };
}

const pieces = [];
/** One placed piece. wide/high stretch the fitted model about its own origin (the outskirt hills). */
function place(kind, zone, id, x, z, rot, def, { y = 0, wide = 1, high = 1 } = {}) {
  if (faces.has(id) || failed.has(id)) return false;
  if (!has.has(id)) return false;
  const f = fit(id, def), g = glb(id);
  // Every model that stands in the town wears its own picture. One bare clay colour is not approved art.
  if (!g.image) throw new Error(`${id}: no picture of its own`);
  if (f.tilt && (wide !== 1 || high !== 1)) throw new Error(`${id}: tilt with stretch`);
  // World = T(x,y,z) Ry(rot) S(wide,high,1) T(offset) S(k) Rx(tilt) T(move) S(node) · mesh
  const c = Math.cos(f.tilt), s = Math.sin(f.tilt);
  const local = [f.offset[0] + f.k * g.move[0], f.offset[1] + f.k * (g.move[1] * c - g.move[2] * s), f.offset[2] + f.k * (g.move[1] * s + g.move[2] * c)];
  const stretched = [local[0] * wide, local[1] * high, local[2]];
  const cr = Math.cos(rot), sr = Math.sin(rot);
  const at = [x + stretched[0] * cr + stretched[2] * sr, y + stretched[1], z - stretched[0] * sr + stretched[2] * cr];
  const unit = f.k * g.scale;
  pieces.push({ kind, zone: zone || '', id, at, yaw: rot, tilt: f.tilt, scale: [unit * wide, unit * high, unit],
    spot: [x, z], foot: [f.size[0] * wide, f.size[2]], height: f.size[1] * high });
  return true;
}

// ───────── the fullest town ─────────
const zones = content.TOWN_ZONE_IDS;
const lastStage = Object.fromEntries(zones.map((z) => [z, content.ZONE_STAGES[z].stages.length - 1]));
const state = { shopLv: 5, plazaStage: lastStage.plaza, shopsStage: lastStage.shops, stages: lastStage, rival: false,
  openShops: deco.TOWN_SHOPS.map((s) => s.id) };
state.milkShop = has.has('shops_milk_shop');
state.fountain = has.has('plaza_fountain');
const sized = (id) => content.TOWN_GROUND_GLB[id] || content.TOWN_HAMLET_GLB[id];
const scaled = (def, s) => ({ foot: [def.foot[0] * s, def.foot[1] * s], h: def.h * s, tilt: def.tilt, sink: (def.sink || 0) * s });
const skipped = [];

// 1. Buildings, big props and model trees designed per plot.
for (const [zone, id, x, z, rot, s] of plots.plotGLBState(zones, state)) {
  const def = sized(id);
  if (!def || !place('plot', zone, id, x, z, rot, scaled(def, s))) skipped.push(`plot ${id}`);
}
// 2. Sticker trees and small 2D props, where the web has a 3D replacement for them.
const stickers = [...plots.plotItems(plots.PLOT_TREES, zones), ...plots.plotBBState(zones, state)];
const preferred = scenery.preferModels(stickers, has);
for (const [zone, id, x, z, rot, s] of preferred.models) {
  if (!place('sticker', zone, id, x, z, rot, scaled(sized(id), s))) skipped.push(`sticker ${id}`);
}
for (const row of preferred.flat) skipped.push(`2D ${row[1]}`);
// 3. Floor replacements: the bakery itself and the fountain.
const over = {};
for (const z of zones) for (const id of Object.keys(content.TOWN_BASE)) {
  const def = content.TOWN_BASE[id];
  if (def.zone !== z || lastStage[z] < def.stage) continue;
  if (place('base', z, id, def.at[0], def.at[1], def.rot || 0, def)) Object.assign(over, def.glbProps || {});
  else skipped.push(`base ${id}`);
}
// 4. Stage props, at the designed spots. Ground and water mounts only.
const shown = content.shownProps(zones.flatMap((z) => content.ZONE_STAGES[z].stages.slice(1).flatMap((s) => s.props || [])));
for (const id of shown) {
  const def = { ...content.TOWN_PROPS[id], ...over[id] };
  const at = plots.PROP_AT[id] || [def.at[0], def.at[1], def.rot || 0];
  if (def.mount !== 'ground' && def.mount !== 'water') { skipped.push(`${def.mount} ${id}`); continue; }
  const y = (def.mount === 'water' ? 0.06 : def.y || 0) + (def.dy || 0);
  if (!place('prop', def.spot || def.zone, id, at[0], at[1], at[2] ?? def.rot ?? 0, def, { y })) skipped.push(`prop ${id}`);
}
// 5. The hills and groves that close the far ends of the roads.
for (const [id, x, z, rot, s, y, wide = 1, high = 1] of scenery.OUTSKIRTS) {
  if (!place('outskirt', '', id, x, z, rot, scaled(sized(id), s), { y: y ?? 0, wide, high })) skipped.push(`outskirt ${id}`);
}

// ───────── the island ─────────
// The camera boundary is an ellipse along the screen axes: PAN.a to the right of the screen, PAN_VERT
// times that along the ground depth of the screen. The island outline is the same ellipse grown so
// that the boundary stays PAD inside it everywhere (growing both radii by PAD alone leaves it a hair
// closer between the axes, hence EDGE). Centre in web axes. Fog clears CLEAR inside the outline.
const PAN_VERT = 1.3, PAN_PAD = 2, CLEAR = 1.2, EDGE = 0.02;
const PAN = { a: 39, b: +(PAN_VERT * 39).toFixed(4) };
const ISLE = { x: 0, z: 3, a: +(PAN.a + PAN_PAD + EDGE).toFixed(4), b: +(PAN.b + PAN_PAD + EDGE).toFixed(4) };
for (let i = 0; i < 720; i++) {
  const t = i * Math.PI / 360, a = PAN.a * Math.cos(t), b = PAN.b * Math.sin(t);
  let near = Infinity;
  for (let k = 0; k < 7200; k++) near = Math.min(near, Math.hypot(ISLE.a * Math.cos(k * Math.PI / 3600) - a, ISLE.b * Math.sin(k * Math.PI / 3600) - b));
  if (near < PAN_PAD) throw new Error(`Boundary comes ${near.toFixed(4)} from the outline`);
}
const FOG_OUTER = 5;
const GROUND = { id: 'ground_hill_mound', reach: 7, rise: 0.06, tile: 30, soft: 3 };
const viewAxes = (x, z) => { const v = town.toView(x - ISLE.x, z - ISLE.z); return [v.a, v.b]; };
/** How far inside the outline a ground point is (negative outside): first-order distance to the ellipse. */
function depth(x, z) {
  const [a, b] = viewAxes(x, z), q = Math.hypot(a / ISLE.a, b / ISLE.b);
  if (q < 1e-6) return Math.min(ISLE.a, ISLE.b);
  return (1 - q) * q / Math.hypot(a / (ISLE.a * ISLE.a), b / (ISLE.b * ISLE.b));
}
for (const p of pieces) {
  const reach = Math.hypot(p.foot[0], p.foot[1]) / 2, d = depth(p.spot[0], p.spot[1]);
  if (p.kind !== 'outskirt' && d - reach < CLEAR) throw new Error(`${p.id} stands in the fog (${(d - reach).toFixed(2)} inside the outline)`);
  if (p.kind === 'outskirt' && p.id !== GROUND.id && d < 0) throw new Error(`${p.id} stands off the island`);
}
if (!has.has(GROUND.id) || !glb(GROUND.id).image) throw new Error('No ground model');
const groundSize = (() => { const g = glb(GROUND.id); return g.max.map((v, i) => (v - g.min[i]) * g.scale); })();

// ───────── colours from the approved backdrops ─────────
// The sky band (top fifth) of the two town pictures gives the fog its day and night colour; their
// ratio darkens the models at night. No new picture is made.
async function sky(name) {
  const file = path.join(root, 'Assets/Art/Interface/ui', name);
  const meta = await sharp(file).metadata();
  const band = await sharp(file).extract({ left: 0, top: 0, width: meta.width, height: Math.floor(meta.height / 5) }).removeAlpha().raw().toBuffer();
  const sum = [0, 0, 0];
  for (let i = 0; i < band.length; i++) sum[i % 3] += band[i];
  return sum.map((v) => +(v / (band.length / 3) / 255).toFixed(3));
}
const fogDay = await sky('town_square.png'), fogNight = await sky('town_square_night.png');
const nightTint = fogNight.map((v, i) => +Math.min(1, v / fogDay[i]).toFixed(3));

// ───────── output ─────────
const used = [...new Set([...pieces.map((p) => p.id), GROUND.id])].sort();
const round = (v, n = 4) => +v.toFixed(n);
const plan = {
  source: 'www/js/data/town_*.js',
  plateau: town.PLATEAU,
  view: { pitch: round(town.PITCH * 180 / Math.PI), yaw: round(town.YAW * 180 / Math.PI), units: town.VIEW_UNITS, zoomMin: town.ZOOM_MIN, zoomMax: town.ZOOM_MAX,
    tapSlop: town.TAP_SLOP, tapMs: town.TAP_MS },
  isle: ISLE, pan: { ...PAN, vertical: PAN_VERT, pad: PAN_PAD, clear: CLEAR, outer: FOG_OUTER },
  ground: { ...GROUND, size: groundSize.map((v) => round(v, 5)) },
  fog: { day: fogDay, night: fogNight, nightTint },
  roadWidth: town.ROAD_W, mainRoad: town.mainRoadLine(-48, 48, 1), southRoad: town.southRoadLine(town.ROAD_Z, 34, 1),
  spurs: plots.SPUR_SEGS.map((s) => s.map((v) => round(v, 3))), spurWidth: plots.SPUR_W,
  floors: plots.PAINT.floors.map((f) => ({ zone: f[0], kind: f[1], shape: plots.floorShape(f).map(([x, z]) => [round(x, 3), round(z, 3)]) })),
  paths: plots.PAINT.paths.map(([zone, kind, width, points, closed]) => ({ zone, kind, width, points, closed: !!closed })),
  ponds: plots.PAINT.ponds.map((p) => ({ zone: p[0], shape: plots.pondShape(p).map(([x, z]) => [round(x, 3), round(z, 3)]) })),
  wheat: plots.PAINT.wheat.map((w) => ({ zone: w[0], shape: plots.fieldShape(w).map(([x, z]) => [round(x, 3), round(z, 3)]) })),
  meadows: plots.PAINT.meadows.map((m) => ({ zone: m[0], kind: m[1], shape: plots.meadowShape(m).map(([x, z]) => [round(x, 3), round(z, 3)]) })),
  zones: town.ZONES.map((z) => ({ id: z.id, at: z.at, rect: z.rect })),
  shadow: plots.SHADOW_DIR.map((v) => round(v)),
  models: used.map((id) => { const g = glb(id); return { id, min: g.min.map((v) => round(v, 5)), max: g.max.map((v) => round(v, 5)), triangles: g.triangles,
    painted: !!g.image, tint: g.tint.map((v) => round(v, 3)), twoSided: g.twoSided }; }),
  pieces: pieces.map((p) => ({ kind: p.kind, zone: p.zone, id: p.id, at: p.at.map((v) => round(v)), yaw: round(p.yaw), tilt: round(p.tilt),
    scale: p.scale.map((v) => round(v, 5)), spot: p.spot.map((v) => round(v, 3)), foot: p.foot.map((v) => round(v, 3)), height: round(p.height, 3) })),
};
const json = JSON.stringify(plan, null, 1) + '\n';

const f = (v) => (Object.is(v, -0) ? 0 : v).toString() + 'f';
const lines = [];
lines.push('// Generated by Tools/Migration/derive_town.mjs from the web town data. Do not edit by hand.');
lines.push('namespace CheeseCat');
lines.push('{');
lines.push('    public static partial class TownPlan');
lines.push('    {');
lines.push('        // The camera of the web town: degrees, ground units across the screen height, zoom range, tap limits.');
lines.push(`        public const float ViewPitch = ${f(plan.view.pitch)}, ViewYaw = ${f(plan.view.yaw)}, ViewUnits = ${f(plan.view.units)};`);
lines.push(`        public const float ZoomMin = ${f(plan.view.zoomMin)}, ZoomMax = ${f(plan.view.zoomMax)}, TapSlop = ${f(plan.view.tapSlop)}, TapSeconds = ${f(plan.view.tapMs / 1000)};`);
lines.push('        // The island outline, read by the camera boundary, the fog and the ground alike: centre in web axes,');
lines.push('        // radius along the screen (IsleA) and along the ground depth of the screen (IsleB).');
lines.push(`        public const float IsleX = ${f(ISLE.x)}, IsleZ = ${f(ISLE.z)}, IsleA = ${f(ISLE.a)}, IsleB = ${f(ISLE.b)};`);
lines.push('        // The camera boundary inside it: the screen centre stays PanPad from the outline, and reaches PanVertical');
lines.push('        // times further along the depth of the screen than across it.');
lines.push(`        public const float PanA = ${f(PAN.a)}, PanB = ${f(PAN.b)};`);
lines.push('        // Fog is thickest FogOuter outside the outline and gone FogClear inside it.');
lines.push(`        public const float PanVertical = ${f(PAN_VERT)}, PanPad = ${f(PAN_PAD)}, FogClear = ${f(CLEAR)}, FogOuter = ${f(FOG_OUTER)};`);
lines.push('        // The hill model laid flat as the ground: how far it runs past the outline, how high its crown stays,');
lines.push('        // the size of its mesh, and how its own paint is spread (ground units per repeat, mip level).');
lines.push(`        public const int GroundModel = ${used.indexOf(GROUND.id)};`);
lines.push(`        public const float GroundReach = ${f(GROUND.reach)}, GroundRise = ${f(GROUND.rise)}, GroundTile = ${f(GROUND.tile)}, GroundSoft = ${f(GROUND.soft)};`);
lines.push(`        public const float GroundWide = ${f(plan.ground.size[0])}, GroundHigh = ${f(plan.ground.size[1])}, GroundDeep = ${f(plan.ground.size[2])};`);
lines.push('        // Sky band of Art/Interface/ui/town_square.png and town_square_night.png (sRGB), and night over day.');
lines.push(`        public static readonly float[] FogDay = { ${fogDay.map(f).join(', ')} }, FogNight = { ${fogNight.map(f).join(', ')} }, NightTint = { ${nightTint.map(f).join(', ')} };`);
lines.push('');
lines.push('        // Model file stem, the corners of its mesh in glTF axes, triangles, whether it has a picture of its own');
lines.push('        // (Art/Town/<stem>.jpg) or one clay colour (sRGB), and whether both faces show.');
lines.push('        static readonly TownModel[] ModelTable =');
lines.push('        {');
for (const m of plan.models) lines.push(`            new TownModel("town_${m.id}", ${m.min.map(f).join(',')}, ${m.max.map(f).join(',')}, ${m.triangles}, ${m.painted}, ${m.tint.map(f).join(',')}, ${m.twoSided}),`);
lines.push('        };');
lines.push('');
lines.push('        // Model index, zone, position, yaw and tilt in radians, scale: all in web axes (x east, z south).');
lines.push('        static readonly TownPiece[] PieceTable =');
lines.push('        {');
for (const p of plan.pieces)
  lines.push(`            new TownPiece(${used.indexOf(p.id)}, TownPieceKind.${p.kind[0].toUpperCase() + p.kind.slice(1)}, "${p.zone}", ${p.at.map(f).join(',')}, ${f(p.yaw)}, ${f(p.tilt)}, ${p.scale.map(f).join(',')}),`);
lines.push('        };');
lines.push('    }');
lines.push('}');
const source = lines.join('\n') + '\n';

const planPath = path.join(here, 'town_plan.json'), sourcePath = path.join(root, 'Assets/Scripts/Core/TownPlanData.cs');
if (check) {
  if (fs.readFileSync(planPath, 'utf8') !== json || fs.readFileSync(sourcePath, 'utf8') !== source) {
    console.error('Town plan differs from the web data');
    process.exit(1);
  }
  for (const id of used) if (glb(id).image && !fs.existsSync(path.join(root, 'Assets/Art/Town', `town_${id}.jpg`))) { console.error(`No paint for ${id}`); process.exit(1); }
} else {
  fs.writeFileSync(planPath, json);
  fs.writeFileSync(sourcePath, source);
  // One compact copy of each model's own paint. glTFast keeps imported textures uncompressed, so the
  // scene binds these instead and Unity compresses them per platform.
  const paints = path.join(root, 'Assets/Art/Town');
  fs.mkdirSync(paints, { recursive: true });
  for (const id of used) {
    const image = glb(id).image;
    if (!image) continue;
    await sharp(image).removeAlpha().resize(512, 512, { fit: 'fill', kernel: 'lanczos3' }).jpeg({ quality: 86, chromaSubsampling: '4:2:0' })
      .toFile(path.join(paints, `town_${id}.jpg`));
  }
}
const tally = {};
for (const p of pieces) tally[p.kind] = (tally[p.kind] || 0) + 1;
console.log('pieces', pieces.length, JSON.stringify(tally), 'models', used.length,
  'triangles', pieces.reduce((n, p) => n + glb(p.id).triangles, 0));
console.log('left out', skipped.length, [...new Set(skipped)].join(', '));
