#!/usr/bin/env node
'use strict';
// tools/export-models.js — export the web version's models for the Godot port (game/webmodels/<name>.wm).
// File names are case-safe (macOS disks ignore case: farmhouse and farmHouse are different models): an uppercase letter becomes
// '+' and the lowercase letter (farmHouse@1 → farm+house@1.wm); WebModels.FileOf in the game uses the same rule.
// The web version builds every model in code; this loads trein.html in a headless browser and calls the same builders:
//   obj — the low-poly object list of R.buildObjMeshes (trees, houses, people, boats, ...): pos3 nrm3 col3 mat (10 floats)
//   veh — rolling stock, planes, road vehicles (vmesh, indexed): pos3 nrm3 col3 anim4 mat (14 floats)
//   kit — the building kit, every type at its four levels of detail (lod 0/0.5/1/2 → <type>@0..3): pos3 nrm3 col3 mat uv2 half2 seed aux (16)
// File: "TRWM" | u8 kind (0 obj, 1 veh, 2 kit) | u8 ccw (1: web winding) | u16 vertex size | u32 verts | u32 indices | packed verts | u32 indices, gzip.
// Vertices are packed as the web version packs the kit (see pack); non-indexed meshes are indexed here (identical vertices merged).
// The files are not committed: CI and `node tools/export-models.js` make them (game/webmodels is in .gitignore).
// Usage: node tools/export-models.js [--only=kit,veh,obj] [--stats]      (a few minutes; software-rendered browser)
const { chromium } = require('playwright'); const path = require('path'), fs = require('fs'), zlib = require('zlib');
const arg = k => (process.argv.find(a => a.startsWith('--' + k + '=')) || '').split('=')[1];
const ONLY = (arg('only') || 'obj,veh,kit').split(','), STATS = process.argv.includes('--stats');
const OUT = path.join(__dirname, '..', 'game', 'webmodels'); fs.mkdirSync(OUT, { recursive: true });

// packed vertex (little-endian): pos f32x3 | normal s8x3 + mat u8 | colour u8x3 (0..2, /127.5) + pad | [veh: anim f32x4] |
// [kit: uv s16x2 (-1..1) | half-size u16x2 (/4096 m) | seed u8 aux u8 pad2]
const SIZE = [20, 36, 32];
function pack(kind, stride, v, idx) {
  const n = v.length / stride, B = Buffer.alloc(n * SIZE[kind]), q8 = x => Math.max(-127, Math.min(127, Math.round(x * 127))), c8 = x => Math.max(0, Math.min(255, Math.round(x * 127.5)));
  const mat = kind === 0 ? 9 : kind === 1 ? 13 : 9;
  for (let i = 0; i < n; i++) {
    const a = i * stride, o = i * SIZE[kind];
    for (let j = 0; j < 3; j++) { B.writeFloatLE(v[a + j], o + j * 4); B.writeInt8(q8(v[a + 3 + j]), o + 12 + j); B[o + 16 + j] = c8(v[a + 6 + j]); }
    B[o + 15] = v[a + mat] & 255;
    if (kind === 1) for (let j = 0; j < 4; j++) B.writeFloatLE(v[a + 9 + j], o + 20 + j * 4);
    if (kind === 2) { B.writeInt16LE(Math.round(Math.max(-1, Math.min(1, v[a + 10])) * 32767), o + 20); B.writeInt16LE(Math.round(Math.max(-1, Math.min(1, v[a + 11])) * 32767), o + 22);
      B.writeUInt16LE(Math.min(65535, Math.round(v[a + 12] * 4096)), o + 24); B.writeUInt16LE(Math.min(65535, Math.round(v[a + 13] * 4096)), o + 26); B[o + 28] = c8(v[a + 14] * 2); B[o + 29] = c8(v[a + 15] * 2); }
  }
  const S = SIZE[kind]; let V = B;
  if (!idx) {          // merge identical (packed) vertices
    const map = new Map(), out = []; idx = new Uint32Array(n);
    for (let i = 0; i < n; i++) { const key = B.toString('latin1', i * S, i * S + S); let k = map.get(key); if (k === undefined) { k = map.size; map.set(key, k); out.push(B.subarray(i * S, i * S + S)); } idx[i] = k; }
    V = Buffer.concat(out);
  }
  const h = Buffer.alloc(16); h.write('TRWM', 0); h[4] = kind; h[5] = 1; h.writeUInt16LE(S, 6); h.writeUInt32LE(V.length / S, 8); h.writeUInt32LE(idx.length, 12);
  return zlib.gzipSync(Buffer.concat([h, V, Buffer.from(new Uint32Array(idx).buffer)]), { level: 9 });
}

(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const p = await (await b.newContext({ viewport: { width: 400, height: 300 } })).newPage();
  p.on('pageerror', e => console.log('page error:', e.message));
  await p.goto('file://' + path.resolve(__dirname, '..', 'trein.html') + '?nomenu');
  await p.waitForFunction(() => typeof KIT !== 'undefined' && typeof locoMesh === 'function' && typeof KIT_TYPES !== 'undefined', null, { timeout: 300000 });
  // the builders, run in the page; each returns [name, kind, stride, Float32Array, Uint32Array|null]
  const groups = {
    obj: () => {
      const src = R.buildObjMeshes.toString(), a = src.indexOf('const list=[]'), e = src.indexOf('let total=0');
      const keep = R.buildKitMeshes; R.buildKitMeshes = () => {};
      const list = new Function(src.slice(a, e) + ';return list;')(); R.buildKitMeshes = keep;
      return list.map(([k, M]) => [k, 0, 10, new Float32Array(M.v), null]);
    },
    veh: () => {
      // The green engine and its tender: the web version keeps every cylinder at ten flat sides (for phones). Here, seen from the cab, they are round:
      // more sides with smooth normals, the spoked wheels of the 01 with cranks for the rods, a real dome. The builders themselves stay as they are.
      const soft = (f, more) => () => {
        const c0 = vcyl, w0 = vwheel;
        vcyl = (M, c, axis, r, len, col, mat, seg, anim, caps) => {
          const n = r > 0.5 ? 36 : r > 0.2 ? 24 : r > 0.06 ? 12 : 8, [x, y, z] = c, D = k => { const a = k / n * 2 * Math.PI, u = Math.cos(a), v = Math.sin(a); return axis === 'x' ? [0, u, v] : axis === 'y' ? [u, 0, v] : [u, v, 0]; };
          const ax = axis === 'x' ? [1, 0, 0] : axis === 'y' ? [0, 1, 0] : [0, 0, 1], P = (t, d, q) => [x + ax[0] * t + d[0] * q, y + ax[1] * t + d[1] * q, z + ax[2] * t + d[2] * q];
          for (let k = 0; k < n; k++) {
            const d0 = D(k), d1 = D(k + 1), at = M.v.length; vq(M, P(-len / 2, d0, r), P(len / 2, d0, r), P(len / 2, d1, r), P(-len / 2, d1, r), d0, col, mat, anim);
            for (const i of [2, 3]) for (let j = 0; j < 3; j++) M.v[at + i * 14 + 3 + j] = d1[j];
            if (caps !== false) for (const e of [-1, 1]) vt(M, P(e * len / 2, d0, 0), P(e * len / 2, d0, r), P(e * len / 2, d1, r), ax.map(q => q * e), col, mat, anim);
          }
        };
        vwheel = (M, x, y, z, r, col) => vspoked(M, x, y, z, r, r > 0.7 ? 16 : 10, { w: 0.1, seg: r > 0.7 ? 32 : 22, col, ...(r > 0.7 ? { cw: 1.1, crank: 0.3, ph: z > 0 ? 0 : Math.PI / 2, pin: 0.17 } : {}) });
        try { const M = f(); if (more) more(M); return M; } finally { vcyl = c0; vwheel = w0; }
      };
      // half an egg on top of a cylinder: centre, radius, height
      const egg = (M, x, y, z, r, h, col, mat) => {
        const n = 24, m = 6, P = (i, k) => { const a = i / m * Math.PI / 2, b = k / n * 2 * Math.PI, c = Math.cos(a); return [c * Math.cos(b), Math.sin(a), c * Math.sin(b)]; };
        for (let i = 0; i < m; i++) for (let k = 0; k < n; k++) {
          const q = [P(i, k), P(i, k + 1), P(i + 1, k + 1), P(i + 1, k)], at = M.v.length; vq(M, ...q.map(d => [x + d[0] * r, y + d[1] * h, z + d[2] * r]), q[0], col, mat);
          q.forEach((d, j) => { const w = [d[0] / r, d[1] / h, d[2] / r], l = Math.hypot(...w); for (let e = 0; e < 3; e++) M.v[at + j * 14 + 3 + e] = w[e] / l; });
        }
      };
      const out = [], V = (k, M) => out.push([k, 1, 14, new Float32Array(M.v), new Uint32Array(M.i)]);
      const T = [['loco', soft(locoMesh, M => egg(M, 1.85, 3.46, 0, 0.37, 0.3, COL.brass, 1))], ['tender', soft(tenderMesh)], ['coachRed', () => coachMesh([0.72, 0.20, 0.17], [0.96, 0.88, 0.70])], ['coachGreen', () => coachMesh([0.20, 0.48, 0.34], [0.96, 0.90, 0.74])], ['coachRoyal', () => coachMesh([0.14, 0.20, 0.50], [0.97, 0.80, 0.42])],
        ['signal', signalMesh], ['stationOld', stationMesh], ['hopper', hopperMesh], ['wagon1', () => wagonMesh(1)], ['wagon2', () => wagonMesh(2)], ['wagon3', () => wagonMesh(3)],
        ['loadStage', loadStageMesh], ['gantry', gantryMesh], ['trolley', trolleyMesh], ['cable', cableMesh], ['hook', hookMesh],
        ['logRow0', () => logRowMesh(0)], ['logRow1', () => logRowMesh(1)], ['logRow2', () => logRowMesh(2)], ['logRowC0', () => logRowMesh(0, true)], ['logRowC1', () => logRowMesh(1, true)], ['logRowC2', () => logRowMesh(2, true)],
        ['oreWagon', oreWagonMesh], ['oreYard', oreYardMesh], ['platPiece', () => platPieceMesh(false)], ['platPieceLamp', () => platPieceMesh(true)], ['loco01', loco01Mesh], ['tender01', tender01Mesh], ['grainHeap', grainHeapMesh]];
      for (const [k, f] of T) V(k, f());
      for (const o of Object.keys(ORE)) { V('oreLoad_' + o, oreLoadMesh(o)); V('oreStream_' + o, oreStreamMesh(o)); V('oreHeap_' + o, oreHeapMesh(o)); }
      // planes: the parts tables name the meshes (name → {i})
      for (const [pre, fn, parts] of [['plane_', planeMeshes, PLANE_PARTS], ['beaver_', beaverMeshes, BEAVER_PARTS], ['heli_', heliMeshes, HELI_PARTS], ['cl415_', canadairMeshes, CL_PARTS]]) {
        const L = fn(), nm = {}; for (const [n, q] of Object.entries(parts)) if (q && q.i !== undefined && !(q.i in nm)) nm[q.i] = n;
        L.forEach((M, i) => V(pre + (nm[i] || i), M));
      }
      // wildlife (wild.js Wild.build: deer, stag, boar, fox, rabbit, crow, wing), captured instead of uploaded
      { const keepU = R.uploadVeh; R.uploadVeh = m => m; Wild.build(); R.uploadVeh = keepU; for (const [k, M] of Object.entries(Wild.M)) V('wild_' + k, M); }
      // the coast's seagulls (coast.js Coast.build: gull, wing) and the sea life (sea.js Sea.build: whale, fluke, dolphin, fish, shoal)
      { const keepU = R.uploadVeh; R.uploadVeh = m => m; Coast.build(); Sea.build(); R.uploadVeh = keepU;
        for (const [k, M] of Object.entries(Coast.M)) V('coast_' + k, M); for (const [k, M] of Object.entries(Sea.M)) V('sea_' + k, M); }
      return out;
    },
    kit: () => {
      const out = [];
      for (const t of KIT_TYPES) for (let l = 0; l < 4; l++) { KIT.build(t, { game: true, lod: [0, 0.5, 1, 2][l] }); out.push([t + '@' + l, 2, 16, new Float32Array(KIT.VB), null]); }
      KIT.VB.length = 0; return out;
    },
  };
  let total = 0, files = 0; const index = [];
  for (const g of ONLY) {
    const n = await p.evaluate(src => { window.__ex = (0, eval)('(' + src + ')')(); return window.__ex.length; }, groups[g].toString());
    for (let i = 0; i < n; i++) {
      const [name, kind, stride, vb64, ib64] = await p.evaluate(i => {
        const [n, k, s, v, ix] = window.__ex[i], b = a => { if (!a) return null; const u = new Uint8Array(a.buffer, a.byteOffset, a.byteLength); let t = ''; for (let q = 0; q < u.length; q += 0x8000) t += String.fromCharCode.apply(null, u.subarray(q, q + 0x8000)); return btoa(t); };
        return [n, k, s, b(v), b(ix)];
      }, i);
      const vb = Buffer.from(vb64, 'base64'), v = new Float32Array(vb.buffer, vb.byteOffset, vb.length / 4);
      const ib = ib64 ? Buffer.from(ib64, 'base64') : null, ix = ib ? new Uint32Array(ib.buffer.slice(ib.byteOffset, ib.byteOffset + ib.length)) : null;
      const tris = (ix ? ix.length : v.length / stride) / 3; if (!tris) continue;
      const data = pack(kind, stride, new Float32Array(v), ix); total += data.length; files++;
      index.push({ name, kind: ['obj', 'veh', 'kit'][kind], tris, kb: Math.round(data.length / 1024) });
      if (!STATS) fs.writeFileSync(path.join(OUT, name.replace(/[^A-Za-z0-9_@.-]/g, '_').replace(/[A-Z]/g, c => '+' + c.toLowerCase()) + '.wm'), data);
    }
    console.log(`${g}: ${n} models`);
  }
  index.sort((a, b) => a.name.localeCompare(b.name));
  // the aircraft's moving parts (hinge origin o and axis ax per part, mesh index i): plane, Beaver, helicopter, CL-415
  if (!STATS) fs.writeFileSync(path.join(OUT, 'parts.json'), await p.evaluate(() => JSON.stringify({ plane: PLANE_PARTS, beaver: typeof BEAVER_PARTS !== 'undefined' ? BEAVER_PARTS : {}, heli: typeof HELI_PARTS !== 'undefined' ? HELI_PARTS : {}, cl415: typeof CL_PARTS !== 'undefined' ? CL_PARTS : {} })));
  if (!STATS) fs.writeFileSync(path.join(OUT, 'index.json'), JSON.stringify(index, null, 0).replace(/},{/g, '},\n{'));
  console.log(`tris: ${index.reduce((s,e)=>s+e.tris,0)} (lod0 kit ${index.filter(e=>e.name.endsWith("@0")).reduce((s,e)=>s+e.tris,0)})`);
  console.log(`${files} files, ${(total / 1e6).toFixed(1)} MB gzip`);
  for (const e of index.slice().sort((a, b) => b.kb - a.kb).slice(0, 12)) console.log(`  ${e.name.padEnd(24)} ${String(e.tris).padStart(8)} tris ${String(e.kb).padStart(6)} kB`);
  await b.close();
})();
