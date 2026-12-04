namespace DirectBim
{
    /// <summary>Page du moteur 3D (WebGL, three.js) affichée dans l'application.</summary>
    public static class PageWeb
    {
        public const string Html = """
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<style>
  html, body { margin: 0; height: 100%; overflow: hidden; font-family: "Segoe UI", sans-serif; background: linear-gradient(#c9d8e8, #eef2f7); user-select: none; }
  #v { position: absolute; inset: 0; }
  #v canvas { display: block; }
  #curs { position: absolute; inset: 0; pointer-events: none; overflow: hidden; }
  .cur { position: absolute; left: 0; top: 0; display: none; will-change: transform; }
  .cur svg { display: block; filter: drop-shadow(0 1px 1px rgba(0,0,0,.35)); }
  .cur .lab { position: absolute; left: 12px; top: 18px; color: #fff; font-size: 12px; font-weight: 600; padding: 1px 8px 2px; border-radius: 10px; white-space: nowrap; }
  #hud { position: absolute; top: 10px; right: 10px; display: flex; gap: 6px; }
  #hud button { background: rgba(28,32,40,.82); color: #e8ebf0; border: 1px solid rgba(255,255,255,.12); border-radius: 6px; padding: 5px 10px; font-size: 12px; cursor: pointer; }
  #hud button.on { background: #2f6fd6; }
  #hud button:hover { filter: brightness(1.15); }
  #info { position: absolute; left: 10px; bottom: 8px; font-size: 11px; color: #3b4452; background: rgba(255,255,255,.6); padding: 2px 8px; border-radius: 6px; }
</style>
<script type="importmap">
{ "imports": { "three": "https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.module.js", "three/addons/": "https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/" } }
</script>
</head>
<body>
<div id="v"></div>
<div id="curs"></div>
<div id="hud">
  <button id="bFit">⌂ Cadrer</button>
  <button id="bEdge" class="on">Arêtes</button>
  <button id="bDecor">Décor : transparent</button>
  <button id="bGrid" class="on">Grille</button>
</div>
<div id="info">Moteur 3D en démarrage…</div>
<script type="module">
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';

const post = o => { try { window.chrome.webview.postMessage(o); } catch (e) { } };
const info = t => { document.getElementById('info').textContent = t; };
const root = document.getElementById('v');

// ---------- rendu
const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, logarithmicDepthBuffer: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
renderer.setClearColor(0x000000, 0);
root.appendChild(renderer.domElement);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(60, 1, 0.1, 4000);
camera.up.set(0, 0, 1);
camera.position.set(6, -9, 5);
const controls = new OrbitControls(camera, renderer.domElement);
controls.target.set(0, 0, 1);
controls.zoomToCursor = true;
controls.screenSpacePanning = true;
controls.update();

scene.add(new THREE.HemisphereLight(0xffffff, 0x778090, 1.7));
const sun = new THREE.DirectionalLight(0xffffff, 2.3); sun.position.set(-40, -30, 80); scene.add(sun);
const fill = new THREE.DirectionalLight(0xbfd0ff, 0.9); fill.position.set(50, 40, 20); scene.add(fill);

const grid = new THREE.GridHelper(300, 300, 0x8f99a5, 0xbcc4cd);
grid.rotation.x = Math.PI / 2;
scene.add(grid);

const gModel = new THREE.Group(), gDecor = new THREE.Group(), gEdges = new THREE.Group(), gSel = new THREE.Group(), gLiens = new THREE.Group();
scene.add(gModel, gDecor, gEdges, gSel, gLiens);

function resize() {
  const w = Math.max(10, root.clientWidth), h = Math.max(10, root.clientHeight);
  renderer.setSize(w, h);
  camera.aspect = w / h;
  camera.updateProjectionMatrix();
}
new ResizeObserver(resize).observe(root);
resize();

// ---------- géométrie exportée de Revit (fichier .dbim.geo, gzip)
let geo = null, geoBuf = null, geoN = 0, geoChunks = 0, geoLoading = false, pendingFit = false;

function parseGeo(buf) {
  const dv = new DataView(buf);
  let p = 0;
  const i32 = () => { const v = dv.getInt32(p, true); p += 4; return v; };
  const magic = String.fromCharCode(dv.getUint8(0), dv.getUint8(1), dv.getUint8(2), dv.getUint8(3));
  if (magic !== 'DBG2') throw new Error('format inconnu');
  p = 4;
  const nT = i32();
  const types = new Map();
  for (let t = 0; t < nT; t++) {
    const id = i32(), nU = i32();
    const units = [];
    const bbox = new THREE.Box3();
    for (let u = 0; u < nU; u++) {
      const r = dv.getUint8(p), g = dv.getUint8(p + 1), b = dv.getUint8(p + 2), a = dv.getUint8(p + 3);
      p += 4;
      const nv = i32(), ni = i32();
      const pos = new Float32Array(buf, p, nv * 3); p += nv * 12;
      const idx = new Uint32Array(buf, p, ni); p += ni * 4;
      const geom = new THREE.BufferGeometry();
      geom.setAttribute('position', new THREE.BufferAttribute(pos, 3));
      geom.setIndex(new THREE.BufferAttribute(idx, 1));
      geom.computeVertexNormals();
      geom.computeBoundingBox();
      geom.computeBoundingSphere();
      bbox.union(geom.boundingBox);
      units.push({ r, g, b, a, geom, edges: null, mesh: null, tris: ni / 3 });
    }
    types.set(id, { id, units, bbox, count: 0 });
  }
  const nI = i32();
  const inst = new Map();
  const dec = new TextDecoder();
  for (let k = 0; k < nI; k++) {
    const len = i32();
    const oid = dec.decode(new Uint8Array(buf, p, len)); p += len;
    const tid = i32();
    const f = [];
    for (let j = 0; j < 12; j++) { f.push(dv.getFloat32(p, true)); p += 4; }
    const m = new THREE.Matrix4().set(f[0], f[3], f[6], f[9], f[1], f[4], f[7], f[10], f[2], f[5], f[8], f[11], 0, 0, 0, 1);
    const ty = types.get(tid);
    if (!ty) continue;
    ty.count++;
    let l = inst.get(oid);
    if (!l) { l = []; inst.set(oid, l); }
    l.push({ type: tid, m });
  }
  return { types, inst };
}

function unitEdges(u) {
  if (!u.edges) {
    const eg = new THREE.EdgesGeometry(u.geom, 35);
    u.edges = eg.getAttribute('position').array;
    eg.dispose();
  }
  return u.edges;
}

// ---------- scène
const matCache = new Map();
const decorMats = [];
function mat(r, g, b, a, decor) {
  if (decor) { r = 176; g = 182; b = 192; a = 255; }
  const key = r + ',' + g + ',' + b + ',' + a + ',' + (decor ? 1 : 0);
  let m = matCache.get(key);
  if (!m) {
    m = new THREE.MeshLambertMaterial({ side: THREE.DoubleSide });
    m.color.setRGB(r / 255, g / 255, b / 255, THREE.SRGBColorSpace);
    m.polygonOffset = true; m.polygonOffsetFactor = 1; m.polygonOffsetUnits = 1;
    if (decor) { m.transparent = true; m.opacity = 0.18; m.depthWrite = false; m.userData.decor = true; decorMats.push(m); }
    else if (a < 255) { m.transparent = true; m.opacity = Math.max(0.1, a / 255); m.depthWrite = false; }
    matCache.set(key, m);
  }
  return m;
}
const edgeMat = new THREE.LineBasicMaterial({ color: 0x23262c, transparent: true, opacity: 0.6 });
const boxGeo = new THREE.BoxGeometry(1, 1, 1);
const boxEdges = (() => { const e = new THREE.EdgesGeometry(boxGeo); const a = e.getAttribute('position').array; e.dispose(); return a; })();
const unitBox = new THREE.Box3(new THREE.Vector3(-0.5, -0.5, -0.5), new THREE.Vector3(0.5, 0.5, 0.5));
const dummyMat = new THREE.MeshBasicMaterial({ side: THREE.DoubleSide });

let lastScene = null, picks = [], selId = '', decorMode = 0;
const baseC = new Map();

const MOTS_DECOR = ['sol', 'mur', 'plafond', 'toit', 'dalle', 'escalier', 'fondation', 'ossature', 'garde-corps', 'rampe', 'plancher', 'topograph', 'terrain', 'terrassement', 'floor', 'wall', 'ceiling', 'roof'];
function isDecor(o, box) {
  if (o.c) return false;
  const cat = (o.cat || '').toLowerCase();
  if (cat && MOTS_DECOR.some(m => cat.startsWith(m))) return true;
  const sx = box.max.x - box.min.x, sy = box.max.y - box.min.y, sz = box.max.z - box.min.z;
  return (sx * sy > 25 && sz < 0.8) || (sx * sy > 400 && sz < 6);
}

function boxMatrix(o, dx, dy, dz) {
  let M;
  if (o.c) {
    const d = new THREE.Vector3(o.x2 - o.x, o.y2 - o.y, o.z2 - o.z);
    let len = d.length();
    if (len < 0.01) { d.set(0.01, 0, 0); len = 0.01; }
    const dn = d.clone().normalize();
    const side = new THREE.Vector3().crossVectors(new THREE.Vector3(0, 0, 1), dn);
    if (side.lengthSq() < 1e-9) side.set(0, 1, 0);
    side.normalize();
    const up = new THREE.Vector3().crossVectors(dn, side).normalize();
    M = new THREE.Matrix4().makeBasis(dn.clone().multiplyScalar(len), side.multiplyScalar(Math.max(0.005, o.w)), up.multiplyScalar(Math.max(0.005, o.h)));
    M.setPosition((o.x + o.x2) / 2 + dx, (o.y + o.y2) / 2 + dy, (o.z + o.z2) / 2 + dz);
  } else {
    M = new THREE.Matrix4().makeScale(Math.max(0.01, o.lx), Math.max(0.01, o.ly), Math.max(0.01, o.lz));
    M.setPosition(o.x + dx, o.y + dy, o.z + o.lz / 2 + dz);
  }
  return M;
}

function clearGroup(g) {
  for (const c of [...g.children]) {
    g.remove(c);
    if (c.userData.own && c.geometry) c.geometry.dispose();
    if (c.isInstancedMesh) c.dispose();
  }
}

function mergeParts(parts) {
  let nv = 0, ni = 0;
  for (const p of parts) { nv += p.geom.attributes.position.count; ni += p.geom.index.count; }
  const pos = new Float32Array(nv * 3), nor = new Float32Array(nv * 3), idx = new Uint32Array(ni);
  let vo = 0, io = 0;
  const v = new THREE.Vector3(), nm = new THREE.Matrix3();
  for (const { geom, M } of parts) {
    const P = geom.attributes.position, N = geom.attributes.normal, ia = geom.index.array;
    const flip = M.determinant() < 0;
    nm.getNormalMatrix(M);
    for (let i = 0; i < P.count; i++) {
      v.fromBufferAttribute(P, i).applyMatrix4(M);
      pos[(vo + i) * 3] = v.x; pos[(vo + i) * 3 + 1] = v.y; pos[(vo + i) * 3 + 2] = v.z;
      v.fromBufferAttribute(N, i).applyMatrix3(nm).normalize();
      nor[(vo + i) * 3] = v.x; nor[(vo + i) * 3 + 1] = v.y; nor[(vo + i) * 3 + 2] = v.z;
    }
    for (let i = 0; i < ia.length; i += 3) {
      if (flip) { idx[io + i] = ia[i] + vo; idx[io + i + 1] = ia[i + 2] + vo; idx[io + i + 2] = ia[i + 1] + vo; }
      else { idx[io + i] = ia[i] + vo; idx[io + i + 1] = ia[i + 1] + vo; idx[io + i + 2] = ia[i + 2] + vo; }
    }
    vo += P.count; io += ia.length;
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(nor, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeBoundingSphere();
  return g;
}

function bakeEdges(parts) {
  let total = 0;
  for (const p of parts) total += p.arr.length;
  if (total === 0 || total > 120e6) return null;
  const out = new Float32Array(total);
  let o = 0;
  for (const { arr, M } of parts) {
    const e = M.elements;
    for (let i = 0; i < arr.length; i += 3) {
      const x = arr[i], y = arr[i + 1], z = arr[i + 2];
      out[o++] = e[0] * x + e[4] * y + e[8] * z + e[12];
      out[o++] = e[1] * x + e[5] * y + e[9] * z + e[13];
      out[o++] = e[2] * x + e[6] * y + e[10] * z + e[14];
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(out, 3));
  return g;
}

function addBoxes(map, key, M, col) {
  let e = map.get(key);
  if (!e) { e = { mats: [], cols: [] }; map.set(key, e); }
  e.mats.push(M); e.cols.push(col);
}

function buildScene(msg) {
  const t0 = performance.now();
  if (msg.reset) baseC.clear();
  lastScene = msg;
  clearGroup(gModel); clearGroup(gDecor); clearGroup(gEdges); clearGroup(gLiens);
  const instB = new Map(), mergB = new Map(), boxB = new Map();
  const edgeParts = [];
  picks = [];
  let tris = 0, nGeo = 0;
  for (const o of msg.objets) {
    if (!baseC.has(o.id)) baseC.set(o.id, [o.cx, o.cy, o.cz]);
    const gi = geo ? geo.inst.get(o.id) : null;
    let done = false;
    if (gi) {
      const b0 = baseC.get(o.id);
      const dx = o.cx - b0[0], dy = o.cy - b0[1], dz = o.cz - b0[2];
      const T = (Math.abs(dx) + Math.abs(dy) + Math.abs(dz) > 1e-6) ? new THREE.Matrix4().makeTranslation(dx, dy, dz) : null;
      const box = new THREE.Box3();
      const parts = [];
      for (const it of gi) {
        const ty = geo.types.get(it.type);
        if (!ty) continue;
        const M = T ? T.clone().multiply(it.m) : it.m;
        box.union(ty.bbox.clone().applyMatrix4(M));
        parts.push({ ty, M });
      }
      if (parts.length && !box.isEmpty()) {
        done = true; nGeo++;
        const decor = isDecor(o, box);
        for (const { ty, M } of parts) {
          const mirror = M.determinant() < 0;
          for (let ui = 0; ui < ty.units.length; ui++) {
            const u = ty.units[ui];
            tris += u.tris;
            const mt = mat(u.r, u.g, u.b, u.a, decor);
            if (ty.count >= 2 && !mirror) {
              const key = ty.id + ':' + ui + ':' + (decor ? 1 : 0);
              let e = instB.get(key);
              if (!e) { e = { geom: u.geom, mat: mt, mats: [], decor }; instB.set(key, e); }
              e.mats.push(M);
            } else {
              const key = mt.uuid;
              let e = mergB.get(key);
              if (!e) { e = { mat: mt, parts: [], decor }; mergB.set(key, e); }
              e.parts.push({ geom: u.geom, M });
            }
            if (!decor && u.a === 255) edgeParts.push({ arr: unitEdges(u), M });
          }
        }
        picks.push({ id: o.id, box, decor, parts });
      }
    }
    if (!done) {
      const M = boxMatrix(o, 0, 0, 0);
      const box = unitBox.clone().applyMatrix4(M);
      const decor = isDecor(o, box);
      addBoxes(boxB, decor ? 'd' : 'o', M, o.col);
      if (!decor) edgeParts.push({ arr: boxEdges, M });
      tris += 12;
      picks.push({ id: o.id, box, decor, M });
    }
  }

  for (const e of instB.values()) {
    const im = new THREE.InstancedMesh(e.geom, e.mat, e.mats.length);
    for (let i = 0; i < e.mats.length; i++) im.setMatrixAt(i, e.mats[i]);
    im.instanceMatrix.needsUpdate = true;
    im.frustumCulled = false;
    (e.decor ? gDecor : gModel).add(im);
  }
  for (const e of mergB.values()) {
    const m = new THREE.Mesh(mergeParts(e.parts), e.mat);
    m.userData.own = true;
    (e.decor ? gDecor : gModel).add(m);
  }
  for (const [k, e] of boxB) {
    const decor = k === 'd';
    const m = new THREE.MeshLambertMaterial({ side: THREE.DoubleSide });
    if (decor) { m.transparent = true; m.opacity = 0.18; m.depthWrite = false; m.userData.decor = true; decorMats.push(m); }
    const im = new THREE.InstancedMesh(boxGeo, m, e.mats.length);
    const c = new THREE.Color();
    for (let i = 0; i < e.mats.length; i++) {
      im.setMatrixAt(i, e.mats[i]);
      try { c.set(decor ? '#b0b6c0' : e.cols[i]); } catch (x) { c.set('#999999'); }
      im.setColorAt(i, c);
    }
    im.instanceMatrix.needsUpdate = true;
    if (im.instanceColor) im.instanceColor.needsUpdate = true;
    im.frustumCulled = false;
    (decor ? gDecor : gModel).add(im);
  }
  const eg = bakeEdges(edgeParts);
  if (eg) { const l = new THREE.LineSegments(eg, edgeMat); l.userData.own = true; l.frustumCulled = false; gEdges.add(l); }

  for (const L of (msg.liens || [])) {
    const m = new THREE.MeshLambertMaterial({ side: THREE.DoubleSide, transparent: true, opacity: Math.min(1, Math.max(0.05, L.op)), depthWrite: false });
    try { m.color.set(L.col); } catch (x) { }
    const im = new THREE.InstancedMesh(boxGeo, m, L.objets.length);
    L.objets.forEach((o, i) => im.setMatrixAt(i, boxMatrix(o, L.dx, L.dy, L.dz)));
    im.instanceMatrix.needsUpdate = true;
    im.frustumCulled = false;
    gLiens.add(im);
  }
  applyDecorMode();
  refreshSel();
  info(msg.objets.length + ' objets · ' + nGeo + ' avec géométrie réelle · ' + Math.round(tris / 1000) + ' k triangles · ' + Math.round(performance.now() - t0) + ' ms');
}

function applyDecorMode() {
  gDecor.visible = decorMode !== 1;
  for (const m of matCache.values()) if (m.userData.decor) { applyOne(m); }
  for (const m of decorMats) applyOne(m);
  document.getElementById('bDecor').textContent = 'Décor : ' + ['transparent', 'masqué', 'opaque'][decorMode];
}
function applyOne(m) {
  m.opacity = decorMode === 2 ? 1 : 0.18;
  m.transparent = decorMode !== 2;
  m.depthWrite = decorMode === 2;
  m.needsUpdate = true;
}

// ---------- sélection et pointage
const ray = new THREE.Raycaster();
const ndc = new THREE.Vector2();
const groundPlane = new THREE.Plane(new THREE.Vector3(0, 0, 1), 0);

function exactParts(p) {
  let best = null;
  for (const { ty, M } of p.parts) {
    for (const u of ty.units) {
      if (u.a < 255 && u.a < 60) continue;
      if (!u.mesh) u.mesh = new THREE.Mesh(u.geom, dummyMat);
      u.mesh.matrixWorld.copy(M);
      const h = ray.intersectObject(u.mesh, false);
      if (h.length && (!best || h[0].distance < best.distance)) best = h[0];
    }
  }
  return best;
}

function pick(cx, cy) {
  const r = renderer.domElement.getBoundingClientRect();
  ndc.set(((cx - r.left) / r.width) * 2 - 1, -((cy - r.top) / r.height) * 2 + 1);
  ray.setFromCamera(ndc, camera);
  const cands = [];
  const tmp = new THREE.Vector3();
  for (const p of picks) {
    if (p.decor && decorMode !== 2) continue;
    if (ray.ray.intersectBox(p.box, tmp)) cands.push({ p, d: tmp.distanceTo(ray.ray.origin) });
  }
  cands.sort((a, b) => a.d - b.d);
  let best = null;
  for (let i = 0; i < cands.length && i < 40; i++) {
    const { p, d } = cands[i];
    if (best && d > best.dist) break;
    let dist = null, point = null;
    if (p.parts) {
      const h = exactParts(p);
      if (h) { dist = h.distance; point = h.point.clone(); }
    } else {
      dist = d; point = ray.ray.at(d, new THREE.Vector3());
    }
    if (dist !== null && (!best || dist < best.dist)) best = { id: p.id, dist, point };
  }
  return best;
}

function refreshSel() {
  clearGroup(gSel);
  if (!selId) return;
  const p = picks.find(x => x.id === selId);
  if (!p) return;
  const hm = new THREE.MeshBasicMaterial({ color: 0xffb300, transparent: true, opacity: 0.6, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2, depthWrite: false });
  const lm = new THREE.LineBasicMaterial({ color: 0xff6d00 });
  const add = (geom, arr, M) => {
    const m = new THREE.Mesh(geom, hm); m.matrixAutoUpdate = false; m.matrix.copy(M); gSel.add(m);
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(arr, 3));
    const l = new THREE.LineSegments(g, lm); l.matrixAutoUpdate = false; l.matrix.copy(M); l.userData.own = true; gSel.add(l);
  };
  if (p.parts) { for (const { ty, M } of p.parts) for (const u of ty.units) add(u.geom, unitEdges(u), M); }
  else add(boxGeo, boxEdges, p.M);
}

// ---------- navigation
const keys = new Set();
let shift = false;
const has = (...k) => k.some(x => keys.has(x));
window.addEventListener('keydown', e => {
  shift = e.shiftKey;
  const k = e.key.toLowerCase();
  if (['z', 'w', 's', 'q', 'd', 'a', 'e', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright'].includes(k)) { keys.add(k); e.preventDefault(); }
  else if (e.key === 'Delete') post({ t: 'touche', k: 'Delete' });
});
window.addEventListener('keyup', e => { shift = e.shiftKey; keys.delete(e.key.toLowerCase()); });
window.addEventListener('blur', () => keys.clear());

function fly(dt) {
  if (!keys.size) return;
  const f = new THREE.Vector3().subVectors(controls.target, camera.position).normalize();
  const r = new THREE.Vector3().crossVectors(f, camera.up).normalize();
  const v = new THREE.Vector3();
  if (has('z', 'w', 'arrowup')) v.add(f);
  if (has('s', 'arrowdown')) v.sub(f);
  if (has('d', 'arrowright')) v.add(r);
  if (has('q', 'arrowleft')) v.sub(r);
  if (has('a')) v.z += 1;
  if (has('e')) v.z -= 1;
  if (v.lengthSq() === 0) return;
  const dist = camera.position.distanceTo(controls.target);
  const speed = Math.max(3, dist * 0.5) * (shift ? 3 : 1);
  v.normalize().multiplyScalar(speed * dt);
  camera.position.add(v);
  controls.target.add(v);
}

function setCamera(m) {
  const az = m.az * Math.PI / 180, inc = m.inc * Math.PI / 180;
  camera.position.set(m.x, m.y, m.z);
  const d = new THREE.Vector3(Math.cos(inc) * Math.cos(az), Math.cos(inc) * Math.sin(az), Math.sin(inc));
  const dist = Math.max(5, camera.position.distanceTo(controls.target));
  controls.target.copy(camera.position).addScaledVector(d, dist);
  camera.fov = m.fov || 60;
  camera.updateProjectionMatrix();
  controls.update();
}

function fit() {
  if (geoLoading) { pendingFit = true; return; }
  const pts = picks.filter(p => !p.decor).map(p => p.box.getCenter(new THREE.Vector3()));
  if (!pts.length) return;
  const q = (arr, f) => { const s = arr.slice().sort((a, b) => a - b); return s[Math.min(s.length - 1, Math.floor(f * (s.length - 1)))]; };
  const xs = pts.map(p => p.x), ys = pts.map(p => p.y), zs = pts.map(p => p.z);
  const x0 = q(xs, 0.02), x1 = q(xs, 0.98), y0 = q(ys, 0.02), y1 = q(ys, 0.98), z0 = q(zs, 0.02), z1 = q(zs, 0.98);
  const c = new THREE.Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
  const r = Math.max(5, Math.hypot(x1 - x0, y1 - y0, z1 - z0) / 2);
  const az = Math.PI / 2 + 0.6, inc = -0.5;
  const d = new THREE.Vector3(Math.cos(inc) * Math.cos(az), Math.cos(inc) * Math.sin(az), Math.sin(inc));
  camera.position.copy(c).addScaledVector(d, -r * 1.6);
  controls.target.copy(c);
  camera.far = Math.max(4000, r * 30);
  camera.updateProjectionMatrix();
  controls.update();
}

// ---------- souris
const cv = renderer.domElement;
let down = null, lastMove = 0;
cv.addEventListener('pointerdown', e => { down = { x: e.clientX, y: e.clientY, b: e.button }; });
cv.addEventListener('pointerup', e => {
  if (down && down.b === 0 && Math.hypot(e.clientX - down.x, e.clientY - down.y) < 4) {
    const h = pick(e.clientX, e.clientY);
    post({ t: 'clic', id: h ? h.id : '' });
  }
  down = null;
});
cv.addEventListener('pointermove', e => {
  const now = performance.now();
  if (now - lastMove < 80 || e.buttons) return;
  lastMove = now;
  const h = pick(e.clientX, e.clientY);
  let pt = null;
  if (h) pt = h.point;
  else { const v = new THREE.Vector3(); if (ray.ray.intersectPlane(groundPlane, v)) pt = v; }
  if (pt) post({ t: 'souris', x: pt.x, y: pt.y, z: pt.z });
});

// ---------- curseurs des utilisateurs
const curs = new Map();
const cursLayer = document.getElementById('curs');
const colOk = c => /^#[0-9a-f]{3,8}$/i.test(c) ? c : '#e91e63';
function setCurseurs(list) {
  const seen = new Set();
  for (const c of list) {
    seen.add(c.k);
    let e = curs.get(c.k);
    if (!e) {
      const col = colOk(c.c);
      const el = document.createElement('div');
      el.className = 'cur';
      el.innerHTML = '<svg width="16" height="24" viewBox="0 0 16 24"><polygon points="0,0 0,18 5,14 9,22 12,20 8,13 14,13" fill="' + col + '" stroke="#fff" stroke-width="1"/></svg><span class="lab" style="background:' + col + '"></span>';
      el.querySelector('.lab').textContent = (c.i ? c.i + ' ' : '') + c.n;
      cursLayer.appendChild(el);
      e = { el, p: new THREE.Vector3() };
      curs.set(c.k, e);
    }
    e.p.set(c.x, c.y, c.z);
  }
  for (const [k, e] of curs) if (!seen.has(k)) { e.el.remove(); curs.delete(k); }
}
const pv = new THREE.Vector3();
function updateCursors() {
  const w = root.clientWidth, h = root.clientHeight;
  for (const e of curs.values()) {
    pv.copy(e.p).project(camera);
    if (pv.z > 1 || pv.z < -1) { e.el.style.display = 'none'; continue; }
    e.el.style.display = 'block';
    e.el.style.transform = 'translate(' + ((pv.x * 0.5 + 0.5) * w) + 'px,' + ((-pv.y * 0.5 + 0.5) * h) + 'px)';
  }
}

// ---------- caméra vers C#
let lastCam = '', lastCamT = 0;
function reportCamera(t) {
  if (t - lastCamT < 250) return;
  lastCamT = t;
  const d = new THREE.Vector3().subVectors(controls.target, camera.position).normalize();
  const m = {
    t: 'camera', x: +camera.position.x.toFixed(3), y: +camera.position.y.toFixed(3), z: +camera.position.z.toFixed(3),
    az: +(Math.atan2(d.y, d.x) * 180 / Math.PI).toFixed(1), inc: +(Math.asin(Math.max(-1, Math.min(1, d.z))) * 180 / Math.PI).toFixed(1), fov: camera.fov
  };
  const s = JSON.stringify(m);
  if (s !== lastCam) { lastCam = s; post(m); }
}

let last = performance.now();
function frame(t) {
  requestAnimationFrame(frame);
  const dt = Math.min(0.1, (t - last) / 1000); last = t;
  fly(dt);
  controls.update();
  renderer.render(scene, camera);
  updateCursors();
  reportCamera(t);
}
requestAnimationFrame(frame);

// ---------- boutons
document.getElementById('bFit').onclick = () => fit();
document.getElementById('bEdge').onclick = e => { gEdges.visible = !gEdges.visible; e.target.classList.toggle('on', gEdges.visible); };
document.getElementById('bGrid').onclick = e => { grid.visible = !grid.visible; e.target.classList.toggle('on', grid.visible); };
document.getElementById('bDecor').onclick = () => { decorMode = (decorMode + 1) % 3; applyDecorMode(); };

// ---------- messages venant de DirectBIM
async function finishGeo() {
  try {
    const rep = new Response(new Blob([geoBuf]).stream().pipeThrough(new DecompressionStream('gzip')));
    geo = parseGeo(await rep.arrayBuffer());
  } catch (e) { info('Géométrie illisible : ' + e.message); geo = null; }
  geoLoading = false; geoBuf = null;
  if (lastScene) buildScene(lastScene);
  if (pendingFit) { pendingFit = false; fit(); }
}

window.chrome.webview.addEventListener('message', async ev => {
  const m = ev.data;
  try {
    switch (m.t) {
      case 'scene': buildScene(m); break;
      case 'sel': selId = m.id; refreshSel(); break;
      case 'camera': setCamera(m); break;
      case 'cadrer': fit(); break;
      case 'curseurs': setCurseurs(m.l); break;
      case 'geo-vider': geo = null; geoLoading = false; if (lastScene) buildScene(lastScene); break;
      case 'geo-debut': geo = null; geoBuf = new Uint8Array(m.len); geoN = m.n; geoChunks = 0; geoLoading = true; info('Chargement de la géométrie…'); break;
      case 'geo': {
        const bin = atob(m.d), off = m.i * 1500000;
        for (let k = 0; k < bin.length; k++) geoBuf[off + k] = bin.charCodeAt(k);
        if (++geoChunks === geoN) await finishGeo();
        break;
      }
    }
  } catch (e) { info('Erreur : ' + e.message); }
});

info('Moteur 3D prêt.');
post({ t: 'pret' });
</script>
</body>
</html>

""";
    }
}
