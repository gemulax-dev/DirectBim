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
  html, body { margin: 0; height: 100%; overflow: hidden; font-family: "Segoe UI", sans-serif; background: #ffffff; user-select: none; }
  body.plan { background: #ffffff; }
  #v { position: absolute; inset: 0; }
  #v canvas { display: block; }
  #curs { position: absolute; inset: 0; pointer-events: none; overflow: hidden; }
  #pins { position: absolute; inset: 0; pointer-events: none; overflow: hidden; }
  .pin { position: absolute; left: 0; top: 0; display: none; pointer-events: auto; cursor: pointer; will-change: transform; }
  .pin .dot { width: 20px; height: 20px; border-radius: 50% 50% 50% 0; transform: translate(-10px, -20px) rotate(-45deg); border: 2px solid #fff; box-shadow: 0 1px 3px rgba(0,0,0,.4); box-sizing: border-box; }
  .pin.res .dot { background: #85858D !important; }
  .pin .bub { display: none; position: absolute; left: 14px; top: -34px; background: #0B0B0D; color: #fff; font-size: 12px; padding: 4px 9px; border-radius: 6px; max-width: 260px; white-space: pre-wrap; z-index: 5; }
  .pin:hover .bub { display: block; }
  #lblCut { display: none; }
  body.plan #lblCut { display: inline; }
  #rngCut { width: 110px; vertical-align: middle; }
  #bCoupe { display: none; }
  body.plan #bCoupe { display: inline-block; }
  body.cap #vcb, body.cap #info, body.cap #curs, body.cap #pins { display: none !important; }
  .cur { position: absolute; left: 0; top: 0; display: none; will-change: transform; }
  .cur svg { display: block; filter: drop-shadow(0 1px 1px rgba(0,0,0,.35)); }
  .cur .lab { position: absolute; left: 12px; top: 18px; color: #fff; font-size: 12px; font-weight: 600; padding: 1px 8px 2px; border-radius: 10px; white-space: nowrap; }
  #cube { position: absolute; top: 10px; right: 14px; width: 132px; height: 132px; cursor: pointer; }
  #bFit.home { position: absolute; top: 12px; right: 150px; width: 28px; height: 28px; border-radius: 14px; border: 1px solid #c4c9d0; background: #fff; color: #38424f; font-size: 15px; cursor: pointer; line-height: 1; }
  #bFit.home:hover { background: #eef3fb; }
  body.plan #cube, body.plan #bFit { display: none; }
  #vcb { position: absolute; left: 0; right: 0; bottom: 0; height: 30px; background: #eef0f3; border-top: 1px solid #cfd3d9; display: flex; align-items: center; gap: 8px; padding: 0 10px; font-size: 12px; color: #2b3440; box-sizing: border-box; }
  #vcb select, #vcb button { font: inherit; color: inherit; background: #fff; border: 1px solid #c4c9d0; border-radius: 3px; padding: 2px 6px; height: 22px; cursor: pointer; }
  #vcb button.on { background: #dbe8fb; border-color: #8fb2ea; }
  #vcb .sep { width: 1px; height: 18px; background: #cfd3d9; }
  body:not(.plan) #lblScale { display: none; }
  #vcb { white-space: nowrap; overflow: hidden; }
  @media (max-width: 820px) { #vcb label { font-size: 0; } #vcb label select { font-size: 12px; } #vname { max-width: 25%; } }
  @media (max-width: 560px) { #bSnap { display: none; } }
  #vname { font-weight: 600; max-width: 38%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  #info { position: absolute; left: 10px; bottom: 38px; font-size: 11px; color: #3b4452; background: rgba(255,255,255,.7); padding: 2px 8px; border-radius: 6px; }
</style>
<script type="importmap">
{ "imports": { "three": "https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.module.js", "three/addons/": "https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/" } }
</script>
</head>
<body>
<div id="v"></div>
<div id="curs"></div>
<div id="pins"></div>
<canvas id="cube" width="132" height="132"></canvas>
<button id="bFit" class="home" title="Vue d'ensemble">⌂</button>
<div id="vcb">
  <span id="vname">{3D}</span>
  <span id="lensChip" style="display:none;color:#F00020;font-weight:600"></span>
  <span class="sep"></span>
  <label id="lblCut">Coupe <input type="range" id="rngCut" min="0.1" max="6" step="0.05" value="1.2"> <span id="valCut">1.2 m</span></label>
  <label id="lblScale">Échelle <select id="selScale"><option value="auto">≈ 1:100</option><option value="20">1:20</option><option value="50">1:50</option><option value="100">1:100</option><option value="200">1:200</option><option value="500">1:500</option><option value="1000">1:1000</option></select></label>
  <label>Style visuel <select id="selStyle"><option value="filaire">Filaire</option><option value="cachee">Lignes cachées</option><option value="ombre">Ombré</option><option value="arretes">Ombré avec arêtes</option></select></label>
  <span class="sep"></span>
  <button id="bCoupe" title="Tracer une coupe : deux clics dans le plan">✂ Coupe</button>
  <button id="bDecor">Décor : transparent</button>
  <button id="bGrid">Grille</button>
  <button id="bSnap">Pas : 5 cm</button>
</div>
<div id="info">Moteur 3D en démarrage…</div>
<script type="module">
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';

const post = o => { try { window.chrome.webview.postMessage(o); } catch (e) { } };
const info = t => { document.getElementById('info').textContent = t; };
const root = document.getElementById('v');
const V3 = (x, y, z) => new THREE.Vector3(x, y, z);

// ---------- rendu, caméras
const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
renderer.setClearColor(0x000000, 0);
root.appendChild(renderer.domElement);
const dom = renderer.domElement;
const scene = new THREE.Scene();

const persp = new THREE.PerspectiveCamera(60, 1, 0.1, 4000);
persp.up.set(0, 0, 1);
persp.position.set(6, -9, 5);
const ortho = new THREE.OrthographicCamera(-10, 10, 10, -10, -6000, 6000);
ortho.up.set(0, 1, 0);
let orthoH = 40;

const ctl3 = new OrbitControls(persp, dom);
ctl3.target.set(0, 0, 1);
ctl3.zoomToCursor = true;
ctl3.screenSpacePanning = true;
ctl3.update();
let ctlP = null;
function makeCtlP() {
  // OrbitControls retient l'axe « haut » de la caméra à sa création : on le recrée quand l'axe change (coupes)
  if (ctlP) ctlP.dispose();
  ctlP = new OrbitControls(ortho, dom);
  ctlP.enableRotate = false;
  ctlP.zoomToCursor = true;
  ctlP.screenSpacePanning = true;
  ctlP.enabled = false;
  ctlP.addEventListener('change', () => wake());
}
makeCtlP();
let cam = persp, ctl = ctl3, mode = '3d', planM = null;

scene.add(new THREE.HemisphereLight(0xffffff, 0x8a93a0, 1.9));
const sun = new THREE.DirectionalLight(0xffffff, 2.4); sun.position.set(-40, -30, 80); scene.add(sun);
const fill = new THREE.DirectionalLight(0xdfe8ff, 0.9); fill.position.set(50, 40, 20); scene.add(fill);

const grid = new THREE.GridHelper(300, 300, 0x9aa3ad, 0xcdd3da);
grid.rotation.x = Math.PI / 2;
scene.add(grid);
let gridStep = 1;
function setGrid(ext) {
  const step = ext > 200 ? 10 : ext > 80 ? 5 : 1;
  const size = Math.max(60, Math.ceil(ext * 2.5 / step) * step);
  if (step === gridStep && grid.userData.size === size) return;
  gridStep = step; grid.userData.size = size;
  const g = new THREE.GridHelper(size, size / step, 0x9aa3ad, 0xcdd3da);
  grid.geometry.dispose(); grid.geometry = g.geometry;
}

const gTrace = new THREE.Group(), gDess = new THREE.Group();
const gModel = new THREE.Group(), gDecor = new THREE.Group(), gEdges = new THREE.Group(), gEdgesD = new THREE.Group(), gSel = new THREE.Group(), gLiens = new THREE.Group(), gGizmo = new THREE.Group();
scene.add(gModel, gDecor, gEdges, gEdgesD, gSel, gLiens, gGizmo, gTrace, gDess);
const all = [grid, gModel, gDecor, gEdges, gEdgesD, gLiens, gSel, gGizmo];
function showOnly(list) { for (const g of all) g.visible = false; for (const g of list) g.visible = true; }

let uiGrid = false, decorMode = 0, style = 'arretes', style3d = 'arretes';
const snaps = [0, 0.01, 0.05, 0.1, 0.5];
let snapIdx = 2;

function resize() {
  const w = Math.max(10, root.clientWidth), h = Math.max(10, root.clientHeight);
  renderer.setSize(w, h);
  persp.aspect = w / h; persp.updateProjectionMatrix();
  updateOrtho();
}
function updateOrtho() {
  const a = Math.max(0.1, root.clientWidth / Math.max(1, root.clientHeight));
  ortho.left = -orthoH * a / 2; ortho.right = orthoH * a / 2; ortho.top = orthoH / 2; ortho.bottom = -orthoH / 2;
  ortho.updateProjectionMatrix();
}
new ResizeObserver(resize).observe(root);
// capture pour les planches : la zone de dessin prend le format de la vue placée
window.__capSize = (w, h) => { root.style.inset = 'auto'; root.style.left = '0'; root.style.top = '0'; root.style.width = w + 'px'; root.style.height = h + 'px'; resize(); wake(3000); };
window.__capReset = () => { root.style.inset = ''; root.style.left = ''; root.style.top = ''; root.style.width = ''; root.style.height = ''; resize(); wake(1500); };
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

// ---------- matériaux
const matCache = new Map();
const decorMats = [];
const DECOR_OPA = 0.12;
function mat(r, g, b, a, decor) {
  if (decor) { r = 176; g = 182; b = 192; a = 255; }
  const key = r + ',' + g + ',' + b + ',' + a + ',' + (decor ? 1 : 0);
  let m = matCache.get(key);
  if (!m) {
    m = new THREE.MeshLambertMaterial({ side: THREE.DoubleSide });
    m.color.setRGB(r / 255, g / 255, b / 255, THREE.SRGBColorSpace);
    m.polygonOffset = true; m.polygonOffsetFactor = 1; m.polygonOffsetUnits = 1;
    if (decor) { m.transparent = true; m.opacity = DECOR_OPA; m.depthWrite = false; m.userData.decor = true; decorMats.push(m); }
    else if (a < 255) { m.transparent = true; m.opacity = Math.max(0.3, a / 255); m.depthWrite = false; }
    matCache.set(key, m);
  }
  return m;
}
const edgeMat = new THREE.LineBasicMaterial({ color: 0x1c1f24, transparent: true, opacity: 0.55 });
const edgeMatD = new THREE.LineBasicMaterial({ color: 0x4b525c, transparent: true, opacity: 0.5 });
const whiteMat = new THREE.MeshBasicMaterial({ color: 0xffffff, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 });
const boxGeo = new THREE.BoxGeometry(1, 1, 1);
const boxEdges = (() => { const e = new THREE.EdgesGeometry(boxGeo); const a = e.getAttribute('position').array; e.dispose(); return a; })();
const unitBox = new THREE.Box3(V3(-0.5, -0.5, -0.5), V3(0.5, 0.5, 0.5));
const dummyMat = new THREE.MeshBasicMaterial({ side: THREE.DoubleSide });

let lastScene = null, picks = [], selIds = [];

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
    const d = V3(o.x2 - o.x, o.y2 - o.y, o.z2 - o.z);
    let len = d.length();
    if (len < 0.01) { d.set(0.01, 0, 0); len = 0.01; }
    const dn = d.clone().normalize();
    const side = new THREE.Vector3().crossVectors(V3(0, 0, 1), dn);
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
  lastScene = msg;
  selIds = (msg.sel || []).slice();
  clearGroup(gModel); clearGroup(gDecor); clearGroup(gEdges); clearGroup(gEdgesD); clearGroup(gLiens);
  const instB = new Map(), mergB = new Map(), boxB = new Map();
  const edgeParts = [], edgePartsD = [];
  picks = [];
  let tris = 0, nGeo = 0;
  for (const o of msg.objets) {
    const gi = geo ? geo.inst.get(o.src) : null;
    let done = false;
    if (gi) {
      const dx = o.cx - o.ax, dy = o.cy - o.ay, dz = o.cz - o.az;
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
            if (u.a === 255) (decor ? edgePartsD : edgeParts).push({ arr: unitEdges(u), M });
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
      (decor ? edgePartsD : edgeParts).push({ arr: boxEdges, M });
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
    if (decor) { m.transparent = true; m.opacity = DECOR_OPA; m.depthWrite = false; m.userData.decor = true; decorMats.push(m); }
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
  const egd = bakeEdges(edgePartsD);
  if (egd) { const l = new THREE.LineSegments(egd, edgeMatD); l.userData.own = true; l.frustumCulled = false; gEdgesD.add(l); }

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
  if (mode === 'plan') drawPlan2D();
  info(msg.objets.length + ' objets · ' + nGeo + ' avec géométrie réelle · ' + Math.round(tris / 1000) + ' k triangles · ' + Math.round(performance.now() - t0) + ' ms');
}

function applyDecorMode() {
  for (const m of matCache.values()) if (m.userData.decor) applyOne(m);
  for (const m of decorMats) applyOne(m);
  document.getElementById('bDecor').textContent = 'Décor : ' + ['transparent', 'masqué', 'opaque'][decorMode];
}
function applyOne(m) {
  m.opacity = decorMode === 2 ? 1 : (mode === 'plan' ? 0.035 : DECOR_OPA);
  m.transparent = decorMode !== 2;
  m.depthWrite = decorMode === 2;
  m.needsUpdate = true;
}

// ---------- pointage
const ray = new THREE.Raycaster();
const ndc = new THREE.Vector2();
const groundPlane = new THREE.Plane(V3(0, 0, 1), 0);
function setRay(cx, cy) {
  const r = dom.getBoundingClientRect();
  ndc.set(((cx - r.left) / r.width) * 2 - 1, -((cy - r.top) / r.height) * 2 + 1);
  ray.setFromCamera(ndc, cam);
}

function exactParts(p) {
  let best = null;
  for (const { ty, M } of p.parts) {
    for (const u of ty.units) {
      if (u.a < 60) continue;
      if (!u.mesh) u.mesh = new THREE.Mesh(u.geom, dummyMat);
      u.mesh.matrixWorld.copy(M);
      const h = ray.intersectObject(u.mesh, false);
      if (h.length && (!best || h[0].distance < best.distance)) best = h[0];
    }
  }
  return best;
}

function pick(cx, cy) {
  setRay(cx, cy);
  const cands = [];
  const tmp = new THREE.Vector3();
  const zmax = mode === 'plan' && !planM.sec ? planM.z + planM.cut : Infinity;
  const zmin = mode === 'plan' && !planM.sec ? planM.z + planM.cut - planM.depth : -Infinity;
  for (const p of picks) {
    if (p.decor && decorMode !== 2 && style !== 'cachee') continue;
    if (p.box.min.z > zmax || p.box.max.z < zmin) continue;
    if (mode === 'plan' && planM.sec && !secVis(p.box)) continue;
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

// ---------- sélection, surbrillance, manipulateur de déplacement
let gizmoOn = false;
const gizmoPos = new THREE.Vector3();
let drag = null;

function arrow(dir, color, axis) {
  const g = new THREE.Group();
  const m = new THREE.MeshBasicMaterial({ color, depthTest: false, transparent: true, opacity: 0.95 });
  const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.03, 0.03, 0.8, 10), m); shaft.position.y = 0.4;
  const head = new THREE.Mesh(new THREE.ConeGeometry(0.09, 0.25, 16), m); head.position.y = 0.925;
  const hit = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.11, 1.1, 8), new THREE.MeshBasicMaterial({ visible: false })); hit.position.y = 0.55;
  g.add(shaft, head, hit);
  g.quaternion.setFromUnitVectors(V3(0, 1, 0), dir);
  g.traverse(o => { if (o.isMesh) { o.renderOrder = 999; o.userData.axis = axis; } });
  g.userData.axis = axis;
  return g;
}
const arX = arrow(V3(1, 0, 0), 0xe53935, 'x');
const arY = arrow(V3(0, 1, 0), 0x43a047, 'y');
const arZ = arrow(V3(0, 0, 1), 0x1e88e5, 'z');
const plXY = new THREE.Mesh(new THREE.PlaneGeometry(0.24, 0.24), new THREE.MeshBasicMaterial({ color: 0xffc107, depthTest: false, transparent: true, opacity: 0.7, side: THREE.DoubleSide }));
plXY.position.set(0.38, 0.38, 0); plXY.renderOrder = 999; plXY.userData.axis = 'xy';
gGizmo.add(arX, arY, arZ, plXY);
const AXES = { x: V3(1, 0, 0), y: V3(0, 1, 0), z: V3(0, 0, 1) };

function selPicks() { const s = new Set(selIds); return picks.filter(p => s.has(p.id)); }

function refreshSel() {
  clearGroup(gSel);
  gSel.position.set(0, 0, 0);
  gizmoOn = false;
  if (!selIds.length) return;
  const sp = selPicks();
  if (!sp.length) return;
  const hm = new THREE.MeshBasicMaterial({ color: 0xffb300, transparent: true, opacity: 0.55, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2, depthWrite: false });
  const lm = new THREE.LineBasicMaterial({ color: 0xff6d00 });
  const add = (geom, arr, M) => {
    const m = new THREE.Mesh(geom, hm); m.matrixAutoUpdate = false; m.matrix.copy(M); gSel.add(m);
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(arr, 3));
    const l = new THREE.LineSegments(g, lm); l.matrixAutoUpdate = false; l.matrix.copy(M); l.userData.own = true; gSel.add(l);
  };
  const bb = new THREE.Box3();
  let n = 0;
  for (const p of sp) {
    bb.union(p.box);
    if (n++ > 300) continue;
    if (p.parts) { for (const { ty, M } of p.parts) for (const u of ty.units) add(u.geom, unitEdges(u), M); }
    else add(boxGeo, boxEdges, p.M);
  }
  bb.getCenter(gizmoPos);
  gizmoOn = true;
}

function updateGizmo() {
  if (!gizmoOn) return;
  const p = gizmoPos.clone();
  if (drag) p.add(drag.d);
  gGizmo.position.copy(p);
  const s = mode === 'plan' ? (orthoH / ortho.zoom) * 0.12 : cam.position.distanceTo(p) * 0.14;
  gGizmo.scale.setScalar(Math.max(0.01, s));
}

function dragValue(axis, c0) {
  if (axis === 'xy') {
    const pl = new THREE.Plane(V3(0, 0, 1), -c0.z);
    const out = new THREE.Vector3();
    return ray.ray.intersectPlane(pl, out) ? out : null;
  }
  const a = AXES[axis], d2 = ray.ray.direction, w0 = new THREE.Vector3().subVectors(c0, ray.ray.origin);
  const b = a.dot(d2), d = a.dot(w0), e = d2.dot(w0), den = 1 - b * b;
  if (Math.abs(den) < 1e-6) return null;
  return a.clone().multiplyScalar((b * e - d) / den);
}

const snapV = v => { const s = snaps[snapIdx]; return s > 0 ? Math.round(v / s) * s : v; };

dom.addEventListener('pointerdown', e => {
  if (e.button === 0 && gizmoOn) {
    setRay(e.clientX, e.clientY);
    gGizmo.updateMatrixWorld(true);
    const handles = mode === 'plan' ? [arX, arY, plXY] : [arX, arY, arZ, plXY];
    const hits = ray.intersectObjects(handles, true);
    if (hits.length) {
      const axis = hits[0].object.userData.axis;
      const c0 = gizmoPos.clone();
      const v0 = dragValue(axis, c0);
      if (v0) {
        drag = { axis, c0, v0, d: new THREE.Vector3() };
        ctl.enabled = false;
        try { dom.setPointerCapture(e.pointerId); } catch (x) { }
        e.stopImmediatePropagation(); e.preventDefault();
        return;
      }
    }
  }
  downInfo = { x: e.clientX, y: e.clientY, b: e.button };
}, true);

let downInfo = null, lastMove = 0;
window.addEventListener('pointermove', e => {
  if (drag) {
    setRay(e.clientX, e.clientY);
    const v = dragValue(drag.axis, drag.c0);
    if (!v) return;
    const d = new THREE.Vector3().subVectors(v, drag.v0);
    d.set(snapV(d.x), snapV(d.y), snapV(d.z));
    if (drag.axis === 'xy') d.z = 0;
    drag.d.copy(d);
    gSel.position.copy(d);
    info('Déplacement : ' + d.x.toFixed(3) + ' ; ' + d.y.toFixed(3) + ' ; ' + d.z.toFixed(3) + ' m');
  }
});
window.addEventListener('pointerup', e => {
  if (drag) {
    const d = drag.d.clone();
    drag = null;
    ctl.enabled = true;
    if (d.length() > 1e-6) post({ t: 'deplacer', ids: selIds.slice(), dx: d.x, dy: d.y, dz: d.z });
    else gSel.position.set(0, 0, 0);
    downInfo = null;
  }
});
// ---------- outils de tracé : mur (suite de segments), chemin de câbles (suite de segments), dalle (rectangle)
let outil = '', outilA = null, outilZ = 0;
const traceMat = new THREE.LineBasicMaterial({ color: 0xF00020, depthTest: false });
function traceVider() { while (gTrace.children.length) { const c = gTrace.children.pop(); c.geometry && c.geometry.dispose(); } }
function traceZ() { return mode === 'plan' && !planM.sec ? planM.z : outilZ; }
function tracePoint(e) {
  setRay(e.clientX, e.clientY);
  const v = new THREE.Vector3();
  if (!ray.ray.intersectPlane(new THREE.Plane(V3(0, 0, 1), -traceZ()), v)) return null;
  return { x: snapV(v.x), y: snapV(v.y) };
}
function traceActif() { return outil && (mode === '3d' || (mode === 'plan' && !planM.sec)); }
function traceClic(e) {
  const p = tracePoint(e); if (!p) return;
  const z = traceZ();
  if (!outilA) { outilA = p; info(outil === 'dalle' ? 'Dalle : clique le coin opposé.' : 'Clique le point suivant (Échap pour finir).'); return; }
  if (Math.hypot(p.x - outilA.x, p.y - outilA.y) < 0.05) return;
  if (outil === 'dalle') { post({ t: 'trace', k: 'dalle', ax: outilA.x, ay: outilA.y, bx: p.x, by: p.y, z }); outilA = null; traceVider(); info('Dalle créée. Clique un nouveau coin ou Échap pour finir.'); }
  else { post({ t: 'trace', k: outil, ax: outilA.x, ay: outilA.y, bx: p.x, by: p.y, z }); outilA = p; }
}
function traceBouge(e) {
  if (!traceActif() || !outilA) return;
  const p = tracePoint(e); if (!p) return;
  traceVider();
  const z = traceZ() + 0.02;
  const pts = outil === 'dalle'
    ? [V3(outilA.x, outilA.y, z), V3(p.x, outilA.y, z), V3(p.x, p.y, z), V3(outilA.x, p.y, z), V3(outilA.x, outilA.y, z)]
    : [V3(outilA.x, outilA.y, z), V3(p.x, p.y, z)];
  const l = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts), traceMat);
  l.renderOrder = 999; gTrace.add(l);
  info(outil === 'dalle' ? 'Dalle : ' + Math.abs(p.x - outilA.x).toFixed(2) + ' × ' + Math.abs(p.y - outilA.y).toFixed(2) + ' m' : 'Longueur : ' + Math.hypot(p.x - outilA.x, p.y - outilA.y).toFixed(2) + ' m');
  wake(800);
}
function traceFin(tout) { if (outilA && !tout) { outilA = null; traceVider(); info('Tracé terminé.'); return; } outil = ''; outilA = null; traceVider(); dom.style.cursor = ''; }
window.addEventListener('pointermove', traceBouge);
let toolCoupe = false, coupeA = null;
const bCoupe = document.getElementById('bCoupe');
bCoupe.onclick = () => { toolCoupe = !toolCoupe; coupeA = null; bCoupe.classList.toggle('on', toolCoupe); info(toolCoupe ? 'Coupe : clique le premier point de la ligne de coupe.' : 'Outil coupe annulé.'); };
function coupeClic(e) {
  setRay(e.clientX, e.clientY);
  const v = new THREE.Vector3();
  if (!ray.ray.intersectPlane(new THREE.Plane(V3(0, 0, 1), -planM.z), v)) return;
  const p = { x: snapV(v.x), y: snapV(v.y) };
  if (!coupeA) { coupeA = p; info('Coupe : clique le second point. La coupe regarde vers la gauche de la ligne A → B.'); return; }
  if (Math.hypot(p.x - coupeA.x, p.y - coupeA.y) < 0.2) { info('Les deux points sont trop proches.'); return; }
  post({ t: 'tracerCoupe', ax: coupeA.x, ay: coupeA.y, bx: p.x, by: p.y, z: planM.z });
  coupeA = null; toolCoupe = false; bCoupe.classList.remove('on');
}
dom.addEventListener('pointerup', e => {
  if (downInfo && downInfo.b === 0 && Math.hypot(e.clientX - downInfo.x, e.clientY - downInfo.y) < 4) {
    if (toolCoupe && mode === 'plan' && !planM.sec) { coupeClic(e); downInfo = null; return; }
    if (traceActif()) { traceClic(e); downInfo = null; return; }
    const h = pick(e.clientX, e.clientY);
    post({ t: 'clic', id: h ? h.id : '', ctrl: e.ctrlKey || e.metaKey });
  }
  downInfo = null;
});
dom.addEventListener('pointermove', e => {
  const now = performance.now();
  if (now - lastMove < 80 || e.buttons || drag) return;
  lastMove = now;
  const h = pick(e.clientX, e.clientY);
  let pt = null;
  if (h) pt = h.point;
  else {
    const gp = mode === 'plan' ? (planM.sec ? new THREE.Plane(secV.d.clone(), -secV.d.dot(secV.o)) : new THREE.Plane(V3(0, 0, 1), -planM.z)) : groundPlane;
    const v = new THREE.Vector3();
    if (ray.ray.intersectPlane(gp, v)) pt = v;
  }
  if (pt) post({ t: 'souris', x: pt.x, y: pt.y, z: pt.z });
});
dom.addEventListener('contextmenu', e => e.preventDefault());

// ---------- clavier : vol dans la maquette et raccourcis
const keys = new Set();
let shift = false;
const has = (...k) => k.some(x => keys.has(x));
window.addEventListener('keydown', e => {
  shift = e.shiftKey;
  const k = e.key.toLowerCase();
  if (e.ctrlKey || e.metaKey) {
    if (['z', 'y', 'c', 'v', 'd', 'k', 'm'].includes(k)) { e.preventDefault(); post({ t: 'touche', k, ctrl: true, maj: e.shiftKey }); }
    return;
  }
  if (e.key === 'Delete') { post({ t: 'touche', k: 'delete', ctrl: false, maj: false }); return; }
  if (e.key === 'Escape' && outil) { traceFin(!outilA); return; }
  if (e.key === 'Escape') { if (toolCoupe) { toolCoupe = false; coupeA = null; bCoupe.classList.remove('on'); info('Outil coupe annulé.'); return; } post({ t: 'clic', id: '', ctrl: false }); return; }
  if (['z', 'w', 's', 'q', 'd', 'a', 'e', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright'].includes(k)) { keys.add(k); e.preventDefault(); }
});
window.addEventListener('keyup', e => { shift = e.shiftKey; keys.delete(e.key.toLowerCase()); });
window.addEventListener('blur', () => keys.clear());

function fly(dt) {
  if (!keys.size || mode !== '3d') return;
  const f = new THREE.Vector3().subVectors(ctl3.target, persp.position).normalize();
  const r = new THREE.Vector3().crossVectors(f, persp.up).normalize();
  const v = new THREE.Vector3();
  if (has('z', 'w', 'arrowup')) v.add(f);
  if (has('s', 'arrowdown')) v.sub(f);
  if (has('d', 'arrowright')) v.add(r);
  if (has('q', 'arrowleft')) v.sub(r);
  if (has('a')) v.z += 1;
  if (has('e')) v.z -= 1;
  if (v.lengthSq() === 0) return;
  const dist = persp.position.distanceTo(ctl3.target);
  const speed = Math.max(3, dist * 0.5) * (shift ? 3 : 1);
  v.normalize().multiplyScalar(speed * dt);
  persp.position.add(v);
  ctl3.target.add(v);
}

// ---------- caméra : aller à une vue, cadrer, vues standard, plans
function setCamera(m) {
  if (mode === 'plan') exitPlan();
  const az = m.az * Math.PI / 180, inc = m.inc * Math.PI / 180;
  persp.position.set(m.x, m.y, m.z);
  const d = V3(Math.cos(inc) * Math.cos(az), Math.cos(inc) * Math.sin(az), Math.sin(inc));
  const dist = Math.max(5, persp.position.distanceTo(ctl3.target));
  ctl3.target.copy(persp.position).addScaledVector(d, dist);
  persp.fov = m.fov || 60;
  persp.updateProjectionMatrix();
  ctl3.update();
}

function bounds(list) {
  const pts = list.map(p => p.box.getCenter(new THREE.Vector3()));
  if (!pts.length) return null;
  const q = (arr, f) => { const s = arr.slice().sort((a, b) => a - b); if (s.length < 50) f = f < 0.5 ? 0 : 1; return s[Math.min(s.length - 1, Math.round(f * (s.length - 1)))]; };
  const xs = pts.map(p => p.x), ys = pts.map(p => p.y), zs = pts.map(p => p.z);
  const x0 = q(xs, 0.02), x1 = q(xs, 0.98), y0 = q(ys, 0.02), y1 = q(ys, 0.98), z0 = q(zs, 0.02), z1 = q(zs, 0.98);
  return { c: V3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r: Math.max(5, Math.hypot(x1 - x0, y1 - y0, z1 - z0) / 2), w: x1 - x0, h: y1 - y0 };
}
function modelBounds() { return bounds(picks.filter(p => !p.decor)) || bounds(picks); }

function presetView(name, instant) {
  if (mode === 'plan') exitPlan();
  const b = modelBounds();
  if (!b) return;
  setGrid(b.r * 2);
  const A = { iso: [Math.PI / 2 + 0.6, -0.5], haut: [Math.PI / 2, -1.5607], bas: [Math.PI / 2, 1.5607], face: [Math.PI / 2, 0], droite: [Math.PI, 0], gauche: [0, 0], arriere: [-Math.PI / 2, 0] }[name] || [Math.PI / 2 + 0.6, -0.5];
  const az = A[0], inc = A[1];
  const d = V3(Math.cos(inc) * Math.cos(az), Math.cos(inc) * Math.sin(az), Math.sin(inc));
  persp.position.copy(b.c).addScaledVector(d, -b.r * 1.6);
  ctl3.target.copy(b.c);
  persp.far = Math.max(4000, b.r * 30);
  persp.updateProjectionMatrix();
  ctl3.update();
}
function fit() {
  if (geoLoading) { pendingFit = true; return; }
  if (mode === 'plan') { fitPlan(); return; }
  presetView('iso');
}

let clipPlanes = [];
function fitSec() {
  const s = secV, w = planM.sec.w, h = planM.sec.h, pr = planM.sec.p;
  const cx = (w[0] + w[1]) / 2, cy = (h[0] + h[1]) / 2, cz = (pr[0] + pr[1]) / 2;
  const C = s.o.clone().addScaledVector(s.r, cx).addScaledVector(s.u, cy).addScaledVector(s.d, cz);
  setGrid(Math.max(w[1] - w[0], h[1] - h[0]));
  const a = Math.max(0.1, root.clientWidth / Math.max(1, root.clientHeight));
  orthoH = Math.max((h[1] - h[0]) * 1.2, ((w[1] - w[0]) * 1.2) / a, 3);
  ortho.zoom = 1;
  updateOrtho();
  ortho.position.copy(C).addScaledVector(s.d, 2000);
  ctlP.target.copy(C);
  ctlP.update();
}
function secVis(b) {
  const s = secV, w = planM.sec.w, h = planM.sec.h, pr = planM.sec.p;
  let a0 = 1e9, a1 = -1e9, b0 = 1e9, b1 = -1e9, c0 = 1e9, c1 = -1e9;
  const q = new THREE.Vector3();
  for (let i = 0; i < 8; i++) {
    q.set(i & 1 ? b.max.x : b.min.x, i & 2 ? b.max.y : b.min.y, i & 4 ? b.max.z : b.min.z).sub(s.o);
    const x = q.dot(s.r), y = q.dot(s.u), z = q.dot(s.d);
    a0 = Math.min(a0, x); a1 = Math.max(a1, x); b0 = Math.min(b0, y); b1 = Math.max(b1, y); c0 = Math.min(c0, z); c1 = Math.max(c1, z);
  }
  return a1 >= w[0] && a0 <= w[1] && b1 >= h[0] && b0 <= h[1] && c1 >= pr[0] && c0 <= pr[1];
}
function fitPlan() {
  if (planM.sec) { fitSec(); return; }
  const zc = planM.z + planM.cut;
  const vis = picks.filter(p => p.box.max.z >= zc - planM.depth && p.box.min.z <= zc && !p.decor);
  let b = bounds(vis.length ? vis : picks);
  if (planM.crop) { const c = planM.crop; b = { w: c[2] - c[0], h: c[3] - c[1], c: { x: (c[0] + c[2]) / 2, y: (c[1] + c[3]) / 2 } }; }
  if (b) setGrid(Math.max(b.w, b.h));
  const a = Math.max(0.1, root.clientWidth / Math.max(1, root.clientHeight));
  const cx = b ? b.c.x : 0, cy = b ? b.c.y : 0;
  orthoH = b ? Math.max(b.h * 1.25, (b.w * 1.25) / a, 10) : 40;
  ortho.zoom = 1;
  updateOrtho();
  ortho.up.set(0, 1, 0);
  ortho.position.set(cx, cy, zc + 2000);
  ctlP.target.set(cx, cy, zc);
  ctlP.update();
}
const rngCut = document.getElementById('rngCut'), valCut = document.getElementById('valCut');
function applyClip() {
  const m = planM;
  if (m.sec) {
    const s = secV, o = s.o, pl = [];
    const bornes = (ax, mn, mx) => { pl.push(new THREE.Plane(ax.clone(), -ax.dot(o) - mn), new THREE.Plane(ax.clone().negate(), ax.dot(o) + mx)); };
    bornes(s.r, m.sec.w[0], m.sec.w[1]); bornes(s.u, m.sec.h[0], m.sec.h[1]); bornes(s.d, m.sec.p[0], m.sec.p[1]);
    clipPlanes = pl;
    return;
  }
  const zc = m.z + m.cut;
  clipPlanes = [new THREE.Plane(V3(0, 0, -1), zc), new THREE.Plane(V3(0, 0, 1), -(zc - Math.max(0.1, m.depth)))];
  if (m.crop) { const c = m.crop; clipPlanes.push(new THREE.Plane(V3(1, 0, 0), -c[0]), new THREE.Plane(V3(-1, 0, 0), c[2]), new THREE.Plane(V3(0, 1, 0), -c[1]), new THREE.Plane(V3(0, -1, 0), c[3])); }
}
rngCut.oninput = () => {
  if (mode !== 'plan' || planM.sec) return;
  planM.cut = +rngCut.value; valCut.textContent = planM.cut.toFixed(2) + ' m';
  applyClip(); drawPlan2D();
  const zc = planM.z + planM.cut, cr = planM.crop;
  document.getElementById('vname').textContent = (planM.nom || 'Plan') + '  ·  coupe à ' + zc.toFixed(2) + ' m';
  const nb = picks.filter(p => !p.decor && p.box.max.z >= zc - planM.depth && p.box.min.z <= zc && (!cr || (p.box.max.x >= cr[0] && p.box.min.x <= cr[2] && p.box.max.y >= cr[1] && p.box.min.y <= cr[3]))).length;
  info(nb + ' objet(s) dans la coupe');
  wake(500);
};
rngCut.onchange = () => { if (mode === 'plan' && !planM.sec) post({ t: 'coupe', cut: +rngCut.value }); };
// ---------- dessin 2D des murs et sols créés dans DirectBIM : poché plein quand l'élément est coupé, trait et fond clair en dessous
function clearDess() { while (gDess.children.length) { const c = gDess.children.pop(); c.geometry && c.geometry.dispose(); } }
function drawPlan2D() {
  clearDess();
  if (mode !== 'plan' || planM.sec || !lastScene) return;
  const zc = planM.z + planM.cut, zlo = zc - Math.max(0.1, planM.depth);
  const fillCut = new THREE.MeshBasicMaterial({ color: 0x17171a, depthTest: false, side: THREE.DoubleSide });
  const fillBas = new THREE.MeshBasicMaterial({ color: 0xe9ecf0, depthTest: false, side: THREE.DoubleSide });
  const trait = new THREE.LineBasicMaterial({ color: 0x17171a, depthTest: false });
  for (const o of lastScene.objets) {
    if (o.cat !== 'Murs' && o.cat !== 'Sols') continue;
    if (geo && geo.inst.get(o.src)) continue;
    let pts, z0, z1;
    if (o.c) {
      const dx = o.x2 - o.x, dy = o.y2 - o.y, L = Math.hypot(dx, dy) || 1, nx = -dy / L * o.w / 2, ny = dx / L * o.w / 2;
      pts = [[o.x + nx, o.y + ny], [o.x2 + nx, o.y2 + ny], [o.x2 - nx, o.y2 - ny], [o.x - nx, o.y - ny]];
      z0 = o.z - o.h / 2; z1 = o.z + o.h / 2;
    } else {
      pts = [[o.x - o.lx / 2, o.y - o.ly / 2], [o.x + o.lx / 2, o.y - o.ly / 2], [o.x + o.lx / 2, o.y + o.ly / 2], [o.x - o.lx / 2, o.y + o.ly / 2]];
      z0 = o.z; z1 = o.z + o.lz;
    }
    if (z1 < zlo || z0 > zc) continue;
    const cut = z0 <= zc && z1 >= zc;
    const shape = new THREE.Shape(pts.map(p => new THREE.Vector2(p[0], p[1])));
    const g = new THREE.ShapeGeometry(shape);
    const m = new THREE.Mesh(g, cut ? fillCut : fillBas);
    m.position.z = zc - 0.01; m.renderOrder = cut ? 520 : 510; gDess.add(m);
    const lg = new THREE.BufferGeometry().setFromPoints(pts.concat([pts[0]]).map(p => V3(p[0], p[1], zc - 0.005)));
    const l = new THREE.Line(lg, trait); l.renderOrder = 530; gDess.add(l);
  }
  wake(800);
}
let secV = null;
function enterPlan(m) {
  if (mode === '3d') style3d = style;
  mode = 'plan'; planM = m;
  if (m.sec) {
    const t = a => V3(a[0], a[1], a[2]);
    secV = { o: t(m.sec.o), r: t(m.sec.r).normalize(), u: t(m.sec.u).normalize(), d: t(m.sec.d).normalize() };
    ortho.up.copy(secV.u);
  } else { secV = null; ortho.up.set(0, 1, 0); }
  makeCtlP();
  cam = ortho; ctl = ctlP; ctl3.enabled = false; ctlP.enabled = true;
  document.getElementById('lblCut').style.display = m.sec ? 'none' : '';
  bCoupe.style.display = m.sec ? 'none' : ''; toolCoupe = false; coupeA = null; bCoupe.classList.remove('on');
  if (m.sec) {
    applyClip();
    setStyle(m.style || 'cachee');
    applyDecorMode();
    document.body.classList.add('plan');
    document.getElementById('selScale').disabled = false;
    document.getElementById('vname').textContent = (m.nom || 'Coupe') + '  ·  coupe';
    fitPlan();
    const nb = picks.filter(p => !p.decor && secVis(p.box)).length;
    window.__diagSec = nb + ' objet(s) dans la coupe sur ' + picks.filter(p => !p.decor).length;
    info(nb ? nb + ' objet(s) dans la coupe' : 'Aucun objet dans cette coupe.');
    return;
  }
  const zc = m.z + m.cut;
  applyClip();
  rngCut.value = Math.min(6, Math.max(0.1, m.cut)); valCut.textContent = (+m.cut).toFixed(2) + ' m';
  drawPlan2D();
  grid.position.z = m.z;
  setStyle(m.style || 'cachee');
  applyDecorMode();
  document.body.classList.add('plan');
  document.getElementById('selScale').disabled = false;
  document.getElementById('vname').textContent = (m.nom || 'Plan') + '  ·  coupe à ' + zc.toFixed(2) + ' m';
  fitPlan();
  const cr = m.crop;
  const nb = picks.filter(p => !p.decor && p.box.max.z >= zc - m.depth && p.box.min.z <= zc && (!cr || (p.box.max.x >= cr[0] && p.box.min.x <= cr[2] && p.box.max.y >= cr[1] && p.box.min.y <= cr[3]))).length;
  info(nb ? nb + ' objet(s) dans la coupe' : 'Aucun objet dans cette coupe (de ' + (zc - m.depth).toFixed(1) + ' à ' + zc.toFixed(1) + ' m) : règle « Hauteur de coupe » et « Profondeur de vue » dans les propriétés du plan.');
}
function exitPlan() {
  if (mode !== 'plan') return;
  clearDess();
  mode = '3d'; planM = null; secV = null;
  ortho.up.set(0, 1, 0); makeCtlP();
  document.getElementById('lblCut').style.display = '';
  cam = persp; ctl = ctl3; ctl3.enabled = true; ctlP.enabled = false;
  clipPlanes = [];
  grid.position.z = 0;
  document.body.classList.remove('plan');
  document.getElementById('vname').textContent = '{3D}';
  document.getElementById('selScale').disabled = true;
  setStyle(style3d);
  applyDecorMode();
}
function setStyle(s) {
  style = s;
  document.getElementById('selStyle').value = s;
}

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
const pinsLayer = document.getElementById('pins');
const pins = new Map();
function setPins(list) {
  const seen = new Set();
  for (const c of list) {
    seen.add(c.id);
    let e = pins.get(c.id);
    if (!e) {
      const el = document.createElement('div');
      el.className = 'pin';
      el.innerHTML = '<div class="dot"></div><div class="bub"></div>';
      el.addEventListener('click', ev => { ev.stopPropagation(); post({ t: 'pin', id: c.id }); });
      el.addEventListener('pointerdown', ev => ev.stopPropagation());
      pinsLayer.appendChild(el);
      e = { el, p: new THREE.Vector3() };
      pins.set(c.id, e);
    }
    e.p.set(c.x, c.y, c.z);
    e.el.classList.toggle('res', !!c.res);
    e.el.querySelector('.dot').style.background = colOk(c.col);
    e.el.querySelector('.bub').textContent = (c.who ? c.who + '\n' : '') + c.txt;
  }
  for (const [k, e] of pins) if (!seen.has(k)) { e.el.remove(); pins.delete(k); }
}
function focusOn(p) {
  if (mode === 'plan' && planM.sec) return;
  if (mode === 'plan') {
    const dx = p.x - ctlP.target.x, dy = p.y - ctlP.target.y;
    ctlP.target.x += dx; ctlP.target.y += dy; ortho.position.x += dx; ortho.position.y += dy; ctlP.update();
  } else {
    const d = persp.position.clone().sub(ctl3.target);
    const dist = Math.min(Math.max(d.length(), 4), 25);
    d.setLength(dist);
    ctl3.target.copy(p); persp.position.copy(p).add(d); ctl3.update();
  }
}
const pv = new THREE.Vector3();
function updateCursors() {
  const w0 = root.clientWidth, h0 = root.clientHeight;
  for (const e of pins.values()) {
    pv.copy(e.p).project(cam);
    if (pv.z > 1 || pv.z < -1) { e.el.style.display = 'none'; continue; }
    e.el.style.display = 'block';
    e.el.style.transform = 'translate(' + ((pv.x * 0.5 + 0.5) * w0) + 'px,' + ((-pv.y * 0.5 + 0.5) * h0) + 'px)';
  }
  const w = root.clientWidth, h = root.clientHeight;
  for (const e of curs.values()) {
    pv.copy(e.p).project(cam);
    if (pv.z > 1 || pv.z < -1) { e.el.style.display = 'none'; continue; }
    e.el.style.display = 'block';
    e.el.style.transform = 'translate(' + ((pv.x * 0.5 + 0.5) * w) + 'px,' + ((-pv.y * 0.5 + 0.5) * h) + 'px)';
  }
}

// ---------- caméra vers C#
let lastCam = '', lastCamT = 0;
function reportCamera(t) {
  if (t - lastCamT < 250 || mode !== '3d') return;
  lastCamT = t;
  const d = new THREE.Vector3().subVectors(ctl3.target, persp.position).normalize();
  const m = {
    t: 'camera', x: +persp.position.x.toFixed(3), y: +persp.position.y.toFixed(3), z: +persp.position.z.toFixed(3),
    az: +(Math.atan2(d.y, d.x) * 180 / Math.PI).toFixed(1), inc: +(Math.asin(Math.max(-1, Math.min(1, d.z))) * 180 / Math.PI).toFixed(1), fov: persp.fov
  };
  const s = JSON.stringify(m);
  if (s !== lastCam) { lastCam = s; post(m); }
}

// ---------- dessin : surfaces, puis arêtes et surbrillance, puis manipulateur
function drawFrame() {
  renderer.autoClear = false;
  renderer.clear();
  const fil = style === 'filaire', cachee = style === 'cachee';
  const edgesOn = style !== 'ombre';
  const decorOn = decorMode !== 1;
  edgeMat.opacity = cachee ? 1 : (fil ? 0.9 : 0.55);
  edgeMatD.opacity = cachee ? 0.9 : 0.55;
  renderer.clippingPlanes = clipPlanes;
  if (!fil) {
    showOnly(decorOn && !cachee ? [gModel, gDecor] : [gModel]);
    scene.overrideMaterial = cachee ? whiteMat : null;
    renderer.render(scene, cam);
    scene.overrideMaterial = null;
  }
  const p2 = [gSel];
  if (uiGrid) p2.push(grid);
  if (edgesOn) { p2.push(gEdges); if (decorOn && (cachee || fil)) p2.push(gEdgesD); }
  if (!cachee) p2.push(gLiens);
  showOnly(p2);
  renderer.render(scene, cam);
  if (gizmoOn) {
    renderer.clippingPlanes = [];
    showOnly([gGizmo]);
    renderer.render(scene, cam);
  }
}

// ---------- cube de vue (comme Revit) : suit la caméra, un clic sur une face change de vue
const cubeCv = document.getElementById('cube');
const cubeR = new THREE.WebGLRenderer({ canvas: cubeCv, antialias: true, alpha: true });
cubeR.setPixelRatio(Math.min(2, window.devicePixelRatio || 1)); cubeR.setSize(132, 132, false);
const cubeS = new THREE.Scene();
const cubeC = new THREE.PerspectiveCamera(32, 1, 0.1, 50); cubeC.up.set(0, 0, 1);
function faceTex(txt) {
  const c = document.createElement('canvas'); c.width = c.height = 128;
  const g = c.getContext('2d');
  g.fillStyle = '#f6f7f9'; g.fillRect(0, 0, 128, 128);
  g.strokeStyle = '#8d97a3'; g.lineWidth = 5; g.strokeRect(2, 2, 124, 124);
  g.fillStyle = '#34404d'; g.font = 'bold 22px Segoe UI, Arial, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
  g.fillText(txt, 64, 66);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t;
}
const cubeNoms = ['droite', 'gauche', 'haut', 'bas', 'face', 'arriere'];
const cubeMesh = new THREE.Mesh(new THREE.BoxGeometry(1.7, 1.7, 1.7),
  ['DROITE', 'GAUCHE', 'DESSUS', 'DESSOUS', 'FACE', 'ARRIÈRE'].map(t => new THREE.MeshBasicMaterial({ map: faceTex(t) })));
cubeMesh.rotation.x = Math.PI / 2; cubeMesh.updateMatrixWorld(true);
cubeS.add(cubeMesh);
const cubeRay = new THREE.Raycaster();
function cubeFace(e) {
  const r = cubeCv.getBoundingClientRect();
  cubeRay.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, -(((e.clientY - r.top) / r.height) * 2 - 1)), cubeC);
  const h = cubeRay.intersectObject(cubeMesh)[0];
  return h ? cubeNoms[Math.floor(h.faceIndex / 2)] : null;
}
cubeCv.addEventListener('click', e => { const f = cubeFace(e); if (f) { presetView(f); wake(); } });
cubeCv.addEventListener('pointermove', e => { cubeCv.style.cursor = cubeFace(e) ? 'pointer' : 'default'; });
cubeCv.addEventListener('pointerdown', e => e.stopPropagation());
function drawCube() {
  if (mode !== '3d') return;
  cubeC.position.copy(persp.position).sub(ctl3.target).normalize().multiplyScalar(5.2);
  cubeC.lookAt(0, 0, 0);
  cubeR.render(cubeS, cubeC);
}

// ---------- échelle d'un plan (1 m à l'échelle 1:S = 1000/S mm à l'écran, 96 dpi)
const selScale = document.getElementById('selScale');
selScale.disabled = true;
selScale.onchange = () => {
  if (mode !== 'plan' || selScale.value === 'auto') return;
  const pxParM = (1000 / +selScale.value) * 3.7795;
  orthoH = Math.max(1, root.clientHeight) / pxParM; ortho.zoom = 1; updateOrtho(); wake();
};
function majEchelle() {
  const vis = orthoH / ortho.zoom;
  const S = 3779.5 / (Math.max(1, root.clientHeight) / vis);
  const ch = S >= 100 ? Math.round(S / 10) * 10 : Math.round(S);
  if (selScale.value !== 'auto' && Math.abs(Math.log(S / +selScale.value)) > 0.03) selScale.value = 'auto';
  selScale.options[0].textContent = '≈ 1:' + ch;
}

// dessin à la demande : on ne redessine que pendant 2,5 s après une action (souris, clavier, message, caméra), pas en continu
let hotUntil = performance.now() + 4000;
function wake(ms) { hotUntil = Math.max(hotUntil, performance.now() + (ms || 2500)); }
for (const ev of ['pointerdown', 'pointermove', 'pointerup', 'wheel', 'keydown', 'keyup', 'resize', 'contextmenu']) window.addEventListener(ev, () => wake(), { passive: true, capture: true });
ctl3.addEventListener('change', () => wake());
new ResizeObserver(() => wake()).observe(root);
let last = performance.now();
function frame(t) {
  requestAnimationFrame(frame);
  const dt = Math.min(0.1, (t - last) / 1000); last = t;
  if (t > hotUntil && !keys.size) return;
  fly(dt);
  if (mode === '3d') {
    const dist = Math.max(1, persp.position.distanceTo(ctl3.target));
    persp.near = Math.max(0.05, Math.min(2, dist * 0.003));
    persp.far = Math.max(persp.far, dist * 40, 3000);
    persp.updateProjectionMatrix();
  }
  ctl.update();
  updateGizmo();
  drawFrame();
  drawCube();
  if (mode === 'plan') majEchelle();
  updateCursors();
  reportCamera(t);
}
requestAnimationFrame(frame);

// ---------- boutons
document.getElementById('bFit').onclick = () => fit();
document.getElementById('bGrid').onclick = e => { uiGrid = !uiGrid; e.target.classList.toggle('on', uiGrid); };
document.getElementById('bDecor').onclick = () => { decorMode = (decorMode + 1) % 3; applyDecorMode(); };
document.getElementById('bSnap').onclick = e => {
  snapIdx = (snapIdx + 1) % snaps.length;
  const s = snaps[snapIdx];
  e.target.textContent = 'Pas : ' + (s === 0 ? 'libre' : (s < 0.1 ? Math.round(s * 100) + ' cm' : (s * 100) + ' cm'));
};
document.getElementById('selStyle').onchange = e => { setStyle(e.target.value); if (mode === '3d') style3d = e.target.value; wake(); };
setStyle(style);
document.getElementById('bGrid').classList.toggle('on', uiGrid);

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
  wake(4000);
  try {
    switch (m.t) {
      case 'scene': buildScene(m); break;
      case 'sel': selIds = m.ids || []; refreshSel(); break;
      case 'camera': setCamera(m); break;
      case 'cadrer': fit(); break;
      case 'pins': setPins(m.l || []); break;
      case 'outil': outil = m.k || ''; outilA = null; outilZ = m.z || 0; traceVider(); dom.style.cursor = outil ? 'crosshair' : ''; if (outil) info((outil === 'mur' ? 'Mur' : outil === 'dalle' ? 'Dalle' : 'Chemin de câbles') + ' : clique le premier point' + (mode === 'plan' ? '.' : ' (sur le plan de travail à ' + outilZ.toFixed(2) + ' m).')); break;
      case 'lentille': { const c = document.getElementById('lensChip'); c.style.display = m.nom ? 'inline' : 'none'; c.textContent = '🔍 Lentille : ' + m.nom; break; }
      case 'focus': focusOn(new THREE.Vector3(m.x, m.y, m.z)); break;
      case 'plan': enterPlan(m); break;
      case '3d': exitPlan(); break;
      case 'style': setStyle(m.s); if (mode === '3d') style3d = m.s; break;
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
  wake(4000);
});

info('Moteur 3D prêt.');
post({ t: 'pret' });
</script>
</body>
</html>

""";
    }
}
