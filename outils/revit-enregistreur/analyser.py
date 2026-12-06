#!/usr/bin/env python3
"""Résume un enregistrement de Revit (*.jsonl) : pour chaque commande, ce qui a bougé (déplacement, rotation, extrémités, faces).
Usage : python3 analyser.py fichier.jsonl [essai]"""
import json, math, sys

def ang(v):  # angle (deg) d'un vecteur plan
    return math.degrees(math.atan2(v[1], v[0])) if v else None

def delta(a, b):
    return [round(y - x, 4) for x, y in zip(a, b)] if a and b else None

def resume(av, ap):
    out = []
    if not av:
        return ['(pas d\'état avant : élément créé ou hors photo de départ)']
    for k in ('point', 'debut', 'fin'):
        if av.get(k) and ap.get(k):
            d = delta(av[k], ap[k])
            if any(abs(x) > 1e-4 for x in d): out.append('%s : déplacé de %s m' % (k, d))
    if 'rotation_deg' in av and 'rotation_deg' in ap and abs(ap['rotation_deg'] - av['rotation_deg']) > 1e-3:
        out.append('rotation : %.3f° -> %.3f° (Δ %.3f°)' % (av['rotation_deg'], ap['rotation_deg'], ap['rotation_deg'] - av['rotation_deg']))
    ta, tb = av.get('transform'), ap.get('transform')
    if ta and tb:
        d = delta(ta['origine'], tb['origine'])
        if any(abs(x) > 1e-4 for x in d): out.append('origine : déplacée de %s m' % d)
        da = ang(tb['x']) - ang(ta['x'])
        if abs(da) > 1e-3: out.append('axe X tourné de %.3f°' % da)
        if av.get('miroir') != ap.get('miroir'): out.append('miroir : %s -> %s' % (av.get('miroir'), ap.get('miroir')))
    if av.get('debut') and ap.get('debut') and av.get('fin') and ap.get('fin'):
        la = math.dist(av['debut'], av['fin']); lb = math.dist(ap['debut'], ap['fin'])
        if abs(la - lb) > 1e-4: out.append('longueur : %.4f -> %.4f m (prolongé/raccourci de %.4f)' % (la, lb, lb - la))
        da = ang(delta(ap['debut'], ap['fin'])) - ang(delta(av['debut'], av['fin']))
        if abs(da) > 1e-3: out.append('direction tournée de %.3f°' % da)
    fa, fb = av.get('faces') or [], ap.get('faces') or []
    if fa and fb:
        out.append('faces verticales : %d -> %d ; normales avant %s ; après %s' % (len(fa), len(fb), [round(ang(f['normale']), 2) for f in fa[:6]], [round(ang(f['normale']), 2) for f in fb[:6]]))
    return out or ['(aucun changement de position détecté : paramètres ou géométrie seulement)']

def main():
    chemin = sys.argv[1]; filtre = sys.argv[2] if len(sys.argv) > 2 else None
    for ligne in open(chemin, encoding='utf-8'):
        r = json.loads(ligne)
        if 'marque' in r: print('\n=== ESSAI :', r['marque']); continue
        if filtre and r.get('essai') != filtre: continue
        print('\n[%s] commandes : %s · vue %s (%s)' % (r.get('t'), ', '.join(r.get('commandes', [])), r.get('vue'), r.get('typeVue')))
        for m in r.get('modifies', []):
            ap = m['apres']; print('  modifié #%s %s « %s »' % (m['id'], ap.get('cat'), ap.get('nom')))
            for l in resume(m.get('avant'), ap): print('     ', l)
        for a in r.get('ajoutes', []): print('  ajouté #%s %s' % (a['id'], a['apres'].get('cat')))
        for s in r.get('supprimes', []): print('  supprimé #%s' % s['id'])

if __name__ == '__main__': main()
