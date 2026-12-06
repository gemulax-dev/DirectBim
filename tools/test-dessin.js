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
