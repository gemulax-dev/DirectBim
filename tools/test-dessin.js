// Test sans Windows : la fonction de hachures de page.html (node tools/test-dessin.js)
const fs = require('fs');
const src = fs.readFileSync(__dirname + '/../Ressources/page.html', 'utf8');
const a = src.indexOf('const PLUME'), b = src.indexOf('function prims2d');
const f = new Function(src.slice(a, b) + '; return { PLUME, hachurer };')();
const out = [];
f.hachurer([[0, 0], [10, 0], [10, 5], [0, 5]], 0.5, out);
let ok = out.length > 20;
for (const l of out) for (const p of [l.a, l.b]) if (p[0] < -1e-6 || p[0] > 10 + 1e-6 || p[1] < -1e-6 || p[1] > 5 + 1e-6) ok = false;
for (const l of out) if (Math.abs(Math.abs(l.b[0] - l.a[0]) - Math.abs(l.b[1] - l.a[1])) > 1e-6) ok = false;
console.log(ok ? 'hachures OK (' + out.length + ' traits)' : 'hachures ECHEC');
if (!ok) process.exit(1);

// pas des flèches : 1/2/5 × 10^n, jamais sous 1 mm
const pp = new Function(src.slice(src.indexOf('function pasPropre'), src.indexOf('const keys = new Set();')) + '; return pasPropre;')();
const att = [[0.0004, 0.001], [0.012, 0.01], [0.03, 0.02], [0.06, 0.05], [0.09, 0.1], [0.4, 0.5], [1.2, 1]];
let ok2 = att.every(([v, w]) => Math.abs(pp(v) - w) < 1e-9);
console.log(ok2 ? 'pas OK' : 'pas ECHEC');
if (!ok2) process.exit(1);

// nuage de révision : comparaison aux arcs relevés dans Revit (tests/reference/nuage-revit.json), tous les cas (échelles, sens, cercle)
const nu = new Function(src.slice(src.indexOf('function nuageArcs'), src.indexOf('function prims2d')) + '; return nuageArcs;')();
const ref = JSON.parse(fs.readFileSync(__dirname + '/../tests/reference/nuage-revit.json', 'utf8'));
const proche = (u, v) => Math.abs(u[0] - v[0]) < 2e-4 && Math.abs(u[1] - v[1]) < 2e-4;
let ok3 = true;
for (const [nom, cas] of Object.entries(ref.cas)) {
  const T = 0.02 * cas.echelle, pts = [];
  for (const s of cas.croquis) {
    if (s.type === 'Line') pts.push(s.debut.slice(0, 2));
    else {   // courbe : découpée en plafond(longueur / T) morceaux égaux, chaque corde reçoit une période
      const c = s.centre, R = s.rayon, a0 = Math.atan2(s.debut[1] - c[1], s.debut[0] - c[0]), am = Math.atan2(s.milieu[1] - c[1], s.milieu[0] - c[0]);
      const ccw = ((am - a0 + 4 * Math.PI) % (2 * Math.PI)) < Math.PI, bal = Math.PI, n = Math.max(1, Math.ceil(R * bal / T - 1e-9));
      for (let i = 0; i < n; i++) { const t = a0 + (ccw ? 1 : -1) * bal * i / n; pts.push([c[0] + R * Math.cos(t), c[1] + R * Math.sin(t)]); }
    }
  }
  const mi = nu(pts, T); let trouves = 0;
  for (const r of cas.arcs) if (mi.some(m => proche(m.c, r.centre) && Math.abs(m.r - r.rayon) < 2e-4 && ((proche(m.p, r.debut) && proche(m.q, r.fin)) || (proche(m.p, r.fin) && proche(m.q, r.debut))))) trouves++;
  const bon = trouves === cas.arcs.length && mi.length === cas.arcs.length; if (!bon) ok3 = false;
  console.log('nuage Revit ' + nom + ' : ' + trouves + ' / ' + cas.arcs.length + ' arcs identiques (' + mi.length + ' produits)' + (bon ? '' : ' ECHEC'));
}
if (!ok3) process.exit(1);

// sous-couche : emprises en demi-teinte d'un autre niveau (primsSous)
{
  const ss = new Function(src.slice(src.indexOf('const PLUME'), src.indexOf('function hachurer')) + '; const estReseau = c => c === "Chemins de câbles" || c === "Conduits";\n' + src.slice(src.indexOf('function primsSous'), src.indexOf('function prims2d')) + '; return primsSous;')();
  const mur = (z, c) => ({ cat: 'Murs', c: true, x: 0, y: 0, x2: 4, y2: 0, w: 0.2, z, z2: z, h: 3, lx: 0, ly: 0, lz: 0 });
  const o1 = { cat: 'Murs', c: true, x: 0, y: 0, x2: 4, y2: 0, w: 0.2, z: 1.5, z2: 1.5, h: 3 };      // niveau 0 : de 0 à 3 m
  const o2 = { cat: 'Sols', c: false, x: 2, y: 2, lx: 4, ly: 4, z: 3, lz: 0.2 };                        // niveau 1 : de 3 à 3,2 m
  const o3 = { cat: 'Plafonds', c: false, x: 2, y: 2, lx: 4, ly: 4, z: 2.7, lz: 0.1 };                  // plafond du niveau 0
  const o4 = { cat: 'Portes', c: false, x: 1, y: 0, lx: 1, ly: 0.2, z: 0, lz: 2.1 };
  const run = (objs, s, zlo, zhi) => { const P = { polys: [], lines: [] }; ss(P, objs, s, zlo, zhi); return P; };
  const a = run([o1, o2, o3, o4], { z0: 0, z1: 3, haut: false }, 3.5, 7.5);    // plan du niveau 1, sous-couche niveau 0 vers le bas
  const b = run([o1, o2, o3, o4], { z0: 0, z1: 3, haut: true }, 3.5, 7.5);     // vers le haut : plafond en plus
  const c = run([o1, o2], null, 3, 7.5);
  const d = run([o1], { z0: 0, z1: 3, haut: false }, -1, 1.5);               // mur déjà dans la plage de la vue : pas de doublon
  const ok4 = a.polys.length === 1 && a.polys[0].k === 'sous' && a.lines.length === 4 && a.lines.every(l => l.demi && l.pen === 0.13)
    && b.lines.length === 8 && b.polys.length === 1 && c.polys.length === 0 && c.lines.length === 0 && d.polys.length === 0;
  console.log(ok4 ? 'sous-couche OK' : 'sous-couche ECHEC ' + JSON.stringify([a.polys.length, a.lines.length, b.polys.length, b.lines.length, c.lines.length, d.lines.length]));
  if (!ok4) process.exit(1);
}
