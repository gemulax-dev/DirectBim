# Test de la page sans Windows : sélection, déplacement, fenêtre, fantôme de pose (Chrome headless + three.js local)
# Prérequis : /tmp/t3/package (three@0.160), google-chrome, playwright. Usage : python3 tools/test_interaction.py
import re, json, subprocess, time, sys
from playwright.sync_api import sync_playwright
src = open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)), '..', 'Ressources', 'page.html'), encoding='utf-8').read()
src = re.sub(r'<script type="importmap">.*?</script>', '<script type="importmap">{"imports":{"three":"/package/build/three.module.js","three/addons/":"/package/examples/jsm/"}}</script>', src, flags=re.S)
src = src.replace('<head>', '<head><script>window.__log=[];window.chrome={webview:{postMessage:o=>window.__log.push(o),addEventListener:(t,f)=>{window.__send=f;}}};</script>', 1)
open('/tmp/t3/page.html', 'w', encoding='utf-8').write(src)
subprocess.Popen('cd /tmp/t3 && (curl -s localhost:8765 >/dev/null || setsid nohup python3 -m http.server 8765 >/dev/null 2>&1 </dev/null &)', shell=True); time.sleep(1)
def o(i, x, y, lx, ly, lz, z=-7.5):
    return dict(id=i, src=i, c=False, x=x, y=y, z=z, lx=lx, ly=ly, lz=lz, x2=0, y2=0, z2=0, w=0, h=0, col='#B8C0CC', cat='Équipements électriques', cx=x, cy=y, cz=z + lz / 2, ax=x, ay=y, az=z + lz / 2,
                parts=[dict(x=0, y=0, z=0, lx=lx, ly=ly, lz=lz, col='#B8C0CC')])
mur = dict(id='w', src='w', c=True, x=-4, y=4, z=-6.1, x2=4, y2=4, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=0, cy=4, cz=-6.1, ax=0, ay=4, az=-6.1)
objs = [o('a', 0, 0, 2.4, 0.6, 2), o('b', 6, 3, 0.6, 0.25, 0.8), o('c', -6, -2, 0.6, 0.6, 0.1), mur, o('e', -6, -2, 0.3, 0.3, 0.5)]
REEL = len(sys.argv) > 1 and sys.argv[1] == 'reel'
with sync_playwright() as p:
    b = p.chromium.launch(executable_path="/usr/bin/google-chrome", args=["--no-sandbox", "--use-gl=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist"])
    pg = b.new_page(viewport={"width": 1300, "height": 800})
    ERR = []
    pg.on("pageerror", lambda e: ERR.append(str(e)[:300]))
    pg.on("console", lambda m: ERR.append("console:" + m.text[:200]) if m.type == "error" and "404" not in m.text else None)
    pg.goto("http://localhost:8765/page.html"); pg.wait_for_timeout(2500)
    send = lambda m: pg.evaluate("o=>window.__send({data:o})", m)
    if REEL:   # vraie maquette (comme la CI) : /tmp/proj/real.dbim[.geo]
        import base64
        d = json.load(open('/tmp/proj/real.dbim', encoding='utf-8'))
        def brut(q):
            cdc = q['Type'] == 'cdc'
            c = ((q['X'] + q['X2']) / 2, (q['Y'] + q['Y2']) / 2, (q['Z'] + q['Z2']) / 2) if cdc else (q['X'], q['Y'], q['Z'] + q['LZ'] / 2)
            return dict(id=q['Id'], src=q.get('Source') or q['Id'], c=cdc, x=q['X'], y=q['Y'], z=q['Z'], lx=q['LX'], ly=q['LY'], lz=q['LZ'], x2=q['X2'], y2=q['Y2'], z2=q['Z2'], w=q['Largeur'], h=q['Hauteur'], col=q['Couleur'], cat=q['Dossier'].split('/')[-1], cx=c[0], cy=c[1], cz=c[2], ax=c[0], ay=c[1], az=c[2])
        objs2 = [brut(q) for q in d['Objets']]
        geo = open('/tmp/proj/real.dbim.geo', 'rb').read(); CH = 1500000; n = (len(geo) + CH - 1) // CH
        send({"t": "geo-debut", "n": n, "len": len(geo)})
        for i in range(n): send({"t": "geo", "i": i, "d": base64.b64encode(geo[i * CH:(i + 1) * CH]).decode()})
        pg.wait_for_timeout(3000)
        send({"t": "scene", "objets": objs2 + objs, "liens": [], "sel": []}); pg.wait_for_timeout(2500)
        send({"t": "plan", "z": -7.52, "cut": 3.5, "depth": 4.5, "style": "cachee", "nom": "Plan reel"}); pg.wait_for_timeout(3000)
        print('scène :', pg.evaluate("document.getElementById('info').textContent"))
        print('perf :', pg.evaluate("window.__perf ? window.__perf() : 'pas de __perf'"))
        pg.evaluate("window.__sim('')"); pg.wait_for_timeout(1500)
        # rotation d'un objet importé (Espace) : l'emprise de la géométrie réelle doit tourner d'un quart de tour
        e0 = pg.evaluate("window.__emprise('')"); pid = e0['id']; av = e0['d']
        o = dict(next(q for q in objs2 if q['id'] == pid)); o['rot'] = 90
        send({"t": "patch", "objets": [o], "sel": [pid]}); pg.wait_for_timeout(1500)
        ap = pg.evaluate("window.__emprise('%s')" % pid)['d']
        pg.mouse.move(400, 300); pg.evaluate('window.__log.length=0'); pg.keyboard.press('Space'); print('msgs', pg.evaluate('JSON.stringify(window.__log.map(m=>m.t))')); pg.wait_for_timeout(500)
        loc = pg.evaluate("window.__emprise('%s')" % pid)['d']
        print('dbg', pg.evaluate("window.__emprise('%s')" % pid), 'rotation locale (Espace) :', loc, 'OK' if abs(loc[0]-av[0]) < 1e-3 else 'ECHEC')
        gi = pg.evaluate("window.__geoIds()")
        pat = []
        for k, gid in enumerate(gi):
            q = dict(next(z for z in objs2 if z['id'] == gid)); q['rot'] = [7, -4, 0][k]; pat.append(q)
        send({"t": "patch", "objets": pat, "sel": []}); pg.wait_for_timeout(1500)
        inc = pg.evaluate("window.__inclines()"); print('objets inclinés :', inc)
        import math
        ids = [x['id'] for x in inc]; ok = bool(ids)
        for i in range(len(ids)):
            for j in range(len(ids)):
                if i == j: continue
                res = pg.evaluate("window.__alignTest('%s','%s')" % (ids[i], ids[j]))
                if not res: continue
                r = res['r']; rn = res['ref']['n']; tn = res['tg']['n']; a = math.radians(r['ang'])
                n2 = [tn[0]*math.cos(a)-tn[1]*math.sin(a), tn[0]*math.sin(a)+tn[1]*math.cos(a)]
                par = abs(n2[0]*rn[1]-n2[1]*rn[0]); m = res['tg']['m']
                dist = rn[0]*(m[0]+r['dx']) + rn[1]*(m[1]+r['dy']) - res['ref']['d']
                print('aligner face : angle %.2f°, parallélisme %.5f, distance après %.5f' % (r['ang'], par, dist)); ok = ok and par < 1e-6 and abs(dist) < 1e-6
        print('aligner (faces réelles) :', 'OK' if ok else 'ECHEC')
        print('rotation importé : avant', av, 'après', ap, 'OK' if abs(av[0]-ap[1]) < 1e-3 and abs(av[1]-ap[0]) < 1e-3 else 'ECHEC')
    else:
        send({"t": "scene", "objets": objs, "liens": [], "sel": []}); pg.wait_for_timeout(1500)
        send({"t": "plan", "z": -7.5, "cut": 1.2, "depth": 3, "style": "cachee", "nom": "Plan test"}); pg.wait_for_timeout(2000)
        pg.evaluate("window.__sim('a')"); pg.wait_for_timeout(500)
    if not REEL:   # boîte de coupe d'une vue 3D : 6 plans de coupe, puis retour sans boîte
        send({"t": "3d", "box": [-3, -3, -9, 3, 3, -5]}); pg.wait_for_timeout(500)
        b1 = pg.evaluate("window.__boite()"); send({"t": "3d", "box": "auto"}); pg.wait_for_timeout(500); b2 = pg.evaluate("window.__boite()")
        send({"t": "3d"}); pg.wait_for_timeout(500); b3 = pg.evaluate("window.__boite()")
        print('boîte de coupe :', b1['n'], b2['n'], b3['n'], 'OK' if (b1['n'], b2['n'], b3['n']) == (6, 6, 0) and b1['mode'] == '3d' else 'ECHEC')
        send({"t": "plan", "z": -7.5, "cut": 1.2, "depth": 3, "style": "cachee", "nom": "Plan test"}); pg.wait_for_timeout(1000)
    sims = [m for m in pg.evaluate("window.__log") if m.get('t') == 'sim']
    for m in sims: print(m['d'])
    print(pg.evaluate("JSON.stringify({px: pxWorld(), step: snapStep(), zoom: cam.zoom, w: dom.clientWidth})") if False else '')
    if not REEL:   # outil Déplacer (comme MV de Revit) avec la vraie souris : 2 clics, l'original disparaît pendant le mouvement
        pg.evaluate("window.__log.length = 0")
        send({"t": "scene", "objets": objs, "liens": [], "sel": ["a"]}); pg.wait_for_timeout(800)
        send({"t": "outil", "k": "deplacer", "z": -7.5}); pg.wait_for_timeout(300)
        pg.mouse.click(650, 440); pg.wait_for_timeout(200)
        pg.mouse.move(700, 420); pg.mouse.move(790, 400); pg.wait_for_timeout(500)
        pg.screenshot(path='/tmp/t3/deplacer_en_cours.png')
        print('pendant :', pg.evaluate("document.getElementById('info').textContent"))
        pg.mouse.click(790, 400); pg.wait_for_timeout(300)
        print('deplacer :', [m for m in pg.evaluate("window.__log") if m.get('t') == 'deplacer'])
        print('pastille :', pg.evaluate("document.getElementById('outilChip').style.display"))
    if not REEL:   # outils Revit : miroir, aligner, décalage, Tab
        def clic(x, y):
            px, py = pg.evaluate("window.__ecran(%f,%f)" % (x, y)); pg.mouse.click(px, py); pg.wait_for_timeout(250)
        def vers(x, y):
            px, py = pg.evaluate("window.__ecran(%f,%f)" % (x, y)); pg.mouse.move(px, py); pg.wait_for_timeout(250)
        def derniers(t): return [m for m in pg.evaluate("window.__log") if m.get('t') == t]
        pg.keyboard.press('z'); pg.keyboard.press('e'); pg.wait_for_timeout(300); print('vue', pg.evaluate('window.__cam()'))
        pg.evaluate("window.__log.length=0")
        send({"t": "sel", "ids": ["a"]}); pg.wait_for_timeout(200)
        pg.keyboard.press('m'); pg.keyboard.press('m'); clic(3, -3); clic(3, 3)
        mi = derniers('miroir'); print('miroir :', mi, 'OK' if mi and abs(mi[0]['ax'] - 3) < 0.2 and abs(mi[0]['bx'] - 3) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('a'); pg.keyboard.press('l'); ba = pg.evaluate("window.__emprise('a')")['b']; bb2 = pg.evaluate("window.__emprise('b')")['b']; clic(ba[2] - 0.1, (ba[1] + ba[3]) / 2); clic(bb2[0] + 0.05, (bb2[1] + bb2[3]) / 2)
        de = [m for m in derniers('aligner')]; print('aligner :', de, 'OK' if de and abs(de[-1]['dx'] - (ba[2] - bb2[0])) < 0.01 and abs(de[-1]['ang']) < 1e-6 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "sel", "ids": ["w"]}); pg.wait_for_timeout(200)
        send({"t": "outil", "k": "fractionnerG", "z": -7.5}); pg.wait_for_timeout(300); clic(1, 4)   # Fractionner avec espace : le premier clic demande l'espace côté C#
        fg = derniers('fractionnerG'); print('fractionner avec espace :', fg, 'OK' if fg and fg[0].get('demande') is True else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('r'); pg.keyboard.press('e'); clic(1, 2)   # Échelle (RE) : un clic = origine, le facteur est demandé côté C#
        ec = derniers('echelle'); print('échelle :', ec, 'OK' if ec and abs(ec[0]['x'] - 1) < 0.2 and abs(ec[0]['y'] - 2) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('r'); pg.keyboard.press('o'); clic(1, 2)   # Pivoter (RO) : un clic = centre, l'angle est demandé côté C#
        pv = derniers('pivoter'); print('pivoter :', pv, 'OK' if pv and abs(pv[0]['x'] - 1) < 0.2 and abs(pv[0]['y'] - 2) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "escalier", "z": -7.5}); pg.wait_for_timeout(300); clic(-3, -3); clic(-1, -3); clic(2, 1)   # Escalier : deux clics = un message (pas de parcours), le clic suivant recommence
        es = [m for m in pg.evaluate("window.__log") if m.get('t') == 'trace' and m.get('k') == 'escalier']; print('escalier :', es, 'OK' if len(es) == 1 and abs(es[0]['ax'] + 3) < 0.2 and abs(es[0]['bx'] + 1) < 0.2 else 'ECHEC')
        send({"t": "outil", "k": "garde", "z": -7.5}); pg.wait_for_timeout(300); clic(-3, -3); clic(-1, -3); clic(0, -1)   # Garde-corps : parcours, un message par segment
        gd = [m for m in pg.evaluate("window.__log") if m.get('t') == 'trace' and m.get('k') == 'garde']; print('garde-corps :', gd, 'OK' if len(gd) == 2 and abs(gd[0]['bx'] + 1) < 0.2 and abs(gd[1]['ax'] + 1) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "reseauR", "z": -7.5}); pg.wait_for_timeout(300); clic(1, 2)   # Réseau radial : un clic = centre, nombre et angle demandés côté C#
        rr = derniers('reseauR'); print('réseau radial :', rr, 'OK' if rr and abs(rr[0]['x'] - 1) < 0.2 and abs(rr[0]['y'] - 2) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('m'); pg.keyboard.press('a'); ca = pg.evaluate("window.__emprise('a')")['b']; cb = pg.evaluate("window.__emprise('b')")['b']   # Reproduire le type (MA) : source puis cible
        clic((ca[0] + ca[2]) / 2, (ca[1] + ca[3]) / 2); n0 = len(derniers('reproduire')); clic((cb[0] + cb[2]) / 2, (cb[1] + cb[3]) / 2)
        rp = derniers('reproduire'); print('reproduire le type :', rp, 'OK' if n0 == 0 and rp and rp[0]['src'] == 'a' and rp[0]['id'] == 'b' else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('o'); pg.keyboard.press('f'); clic(0, 4); clic(0, 5.5)
        dc = derniers('decaler'); print('décalage :', dc, 'OK' if dc and dc[0]['id'] == 'w' and abs(dc[0]['d'] - 1.5) < 0.3 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('l'); pg.keyboard.press('i'); clic(-2, -3); clic(2, -3)
        li = [m for m in derniers('trace') if m.get('k') == 'ligne']; print('ligne :', li, 'OK' if li and abs(li[0]['bx'] - 2) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "fil", "z": -7.5}); pg.wait_for_timeout(300); clic(-2, -3); clic(2, -3)
        fi = [m for m in derniers('trace') if m.get('k') == 'fil']; print('fil :', fi, 'OK' if fi and abs(fi[0]['bx'] - 2) < 0.2 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('r'); pg.keyboard.press('c'); clic(-2, -3); clic(2, -1)
        rc = [m for m in derniers('trace') if m.get('k') == 'rect']; print('rectangle :', rc, 'OK' if rc else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "cercle", "z": -7.5}); pg.wait_for_timeout(300); clic(0, -2); clic(1.5, -2)
        ce = [m for m in derniers('trace') if m.get('k') == 'cercle']; print('cercle :', ce, 'OK' if ce and abs(ce[0]['bx'] - ce[0]['ax'] - 1.5) < 0.3 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('t'); pg.keyboard.press('r'); clic(0, 4); clic(-4, 4)
        print('coin (2 clics) :', derniers('coin'), '(attendu : vide si les 2 clics ne touchent pas deux murs différents)')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        pg.keyboard.press('p'); pg.keyboard.press('n'); print('épingler :', derniers('epingler'))
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        send({"t": "outil", "k": "ligne", "z": -7.5}); pg.wait_for_timeout(300)
        vers(3.95, 4.05); s1 = pg.evaluate("window.__snap()"); print('accroche extrémité :', s1, 'OK' if s1 and s1['k'] == 'end' and abs(s1['x'] - 4) < 0.02 and abs(s1['y'] - 4) < 0.12 else 'ECHEC')
        vers(0.05, 4.04); s2 = pg.evaluate("window.__snap()"); print('accroche milieu :', s2, 'OK' if s2 and s2['k'] == 'mid' and abs(s2['x']) < 0.02 else 'ECHEC')
        pg.keyboard.press('s'); pg.keyboard.press('o'); vers(3.95, 4.05); s3 = pg.evaluate("window.__snap()"); print('SO désactive :', s3, 'OK' if not s3 else 'ECHEC'); pg.keyboard.press('s'); pg.keyboard.press('o')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        send({"t": "outil", "k": "grille", "z": -7.5}); pg.wait_for_timeout(300); clic(-3, -2.5); clic(3, -2.5)
        gr = [m for m in derniers('trace') if m.get('k') == 'grille']; print('dbg', pg.evaluate("document.getElementById('info').textContent"), derniers('trace')[-2:]); print('quadrillage :', gr, 'OK' if gr else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        send({"t": "outil", "k": "mesure", "z": -7.5}); pg.wait_for_timeout(300); clic(0, -2); clic(3, -2)
        print('mesure :', pg.evaluate("document.getElementById('info')?document.getElementById('info').textContent:''"))
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('d'); pg.keyboard.press('m'); clic(3, -3); clic(3, 3)
        dm = derniers('miroir'); print('DM :', dm, 'OK' if dm else 'ECHEC'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        pg.keyboard.press('m'); pg.keyboard.press('m'); send({"t": "sel", "ids": ["a"]}); pg.keyboard.press('Escape')
        send({"t": "sel", "ids": ["a"]}); pg.keyboard.press('m'); pg.keyboard.press('m'); clic(0, 4)
        mm = derniers('miroir'); print('MM sur mur :', mm, 'OK' if mm and abs(mm[0]['ay'] - 4) < 1e-6 and abs(mm[0]['by'] - 4) < 1e-6 else 'ECHEC'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        vers(-6, -2); i1 = pg.evaluate("document.getElementById('info').textContent"); pg.keyboard.press('Tab'); pg.wait_for_timeout(200)
        i2 = pg.evaluate("document.getElementById('info').textContent"); pg.mouse.down(); pg.mouse.up(); pg.wait_for_timeout(300)
        cl = derniers('clic'); print('tab :', i2, cl[-1:] , 'OK' if 'Tab' in i2 and cl else 'ECHEC')
    if not REEL:   # navigation Revit : ZR, ZP, ZO, HH/HR
        c0 = pg.evaluate("window.__cam()")
        pg.mouse.move(300, 300); pg.keyboard.press('z'); pg.keyboard.press('r')
        pg.mouse.move(400, 300); pg.mouse.down(); pg.mouse.move(500, 380, steps=4); pg.mouse.up(); pg.wait_for_timeout(300)
        c1 = pg.evaluate("window.__cam()")
        pg.keyboard.press('z'); pg.keyboard.press('p'); pg.wait_for_timeout(200)
        c2 = pg.evaluate("window.__cam()")
        pg.keyboard.press('z'); pg.keyboard.press('o'); pg.wait_for_timeout(200)
        c3 = pg.evaluate("window.__cam()")
        print('zoom région :', 'OK' if c1['orthoH'] < c0['orthoH'] * 0.5 else 'ECHEC', '; précédent :', 'OK' if abs(c2['orthoH'] - c0['orthoH']) < 1e-6 else 'ECHEC', '; réduire :', 'OK' if abs(c3['orthoH'] - 2 * c0['orthoH']) < 1e-6 else 'ECHEC', c0, c1)
        pg.evaluate("window.__sim('a')") if False else None
        n0 = pg.evaluate("window.__cam().picks")
        send({"t": "sel", "ids": ["a"]}); pg.wait_for_timeout(300)
        pg.keyboard.press('h'); pg.keyboard.press('h'); pg.wait_for_timeout(300); n1 = pg.evaluate("window.__cam().picks")
        pg.keyboard.press('h'); pg.keyboard.press('r'); pg.wait_for_timeout(300); n2 = pg.evaluate("window.__cam().picks")
        print('masquer/rétablir :', n0, n1, n2, 'OK' if n1 == n0 - 1 and n2 == n0 else 'ECHEC')
    if not REEL:   # correctif léger : seul l'objet déplacé est renvoyé
        a2 = dict(objs[0]); a2['x'] = 3.0; a2['cx'] = 3.0; a2['ax'] = 3.0
        send({"t": "patch", "objets": [a2], "sel": ["a"]}); pg.wait_for_timeout(600)
        print('correctif :', pg.evaluate("document.getElementById('info').textContent"))
    if not REEL:   # repère de coupe dans le plan : ligne, flèches, tête numérotée (aussi dans l'export vectoriel du PDF)
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 4.5, "style": "cachee", "nom": "Plan repere"}); pg.wait_for_timeout(500)
        n0 = json.loads(pg.evaluate("window.__vecteur()"))
        send({"t": "annots", "den": 100, "l": [], "rep": [{"id": "v1", "nom": "Coupe 7", "num": "7", "ax": -3, "ay": 1, "bx": 3, "by": 1}]}); pg.wait_for_timeout(500)
        v = json.loads(pg.evaluate("window.__vecteur()"))
        ok = len(v['lines']) - len(n0['lines']) == 1 + 2 * 3 + 24 and any(t['txt'] == '7' for t in v['texts'])
        print('repère de coupe :', len(v['lines']) - len(n0['lines']), 'traits', 'OK' if ok else 'ECHEC')
        send({"t": "annots", "den": 100, "l": [], "rep": []}); pg.wait_for_timeout(300)
        n1 = json.loads(pg.evaluate("window.__vecteur()"))
        g = dict(id='g1', src='g1', c=True, x=-5, y=-4, z=-7.5, x2=5, y2=-4, z2=-7.5, lx=0, ly=0, lz=0, w=0.02, h=0.02, col='#85858D', cat='Quadrillages', nom='A', cx=0, cy=-4, cz=-7.5, ax=0, ay=-4, az=-7.5)
        send({"t": "patch", "objets": [g], "sel": []}); pg.wait_for_timeout(500)
        send({"t": "annots", "den": 100, "l": [{"id": "e1", "k": "etiq", "x1": 1, "y1": 1, "x2": 0, "y2": 0, "txt": "TGBT-3"}], "rep": []}); pg.wait_for_timeout(500)
        v2 = json.loads(pg.evaluate("window.__vecteur()"))
        print('quadrillage + étiquette dans le plan :', len(v2['lines']) - len(n1['lines']), 'traits ;', [t_['txt'] for t_ in v2['texts'] if t_['txt'] in ('A', 'TGBT-3')],
              'OK' if len(v2['lines']) - len(n1['lines']) > 30 and any(t_['txt'] == 'A' for t_ in v2['texts']) and any(t_['txt'] == 'TGBT-3' for t_ in v2['texts']) else 'ECHEC')
    if not REEL:   # pièce : 4 murs fermés (centres 6 x 4, épaisseur 0,2) -> intérieur 5,8 x 3,8 = 22,04 m²
        def mur4(i, ax, ay, bx, by): return dict(id='pm%d' % i, src='pm%d' % i, c=True, x=ax, y=ay, z=-6.1, x2=bx, y2=by, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=(ax + bx) / 2, cy=(ay + by) / 2, cz=-6.1, ax=(ax + bx) / 2, ay=(ay + by) / 2, az=-6.1)
        ms = [mur4(1, 10, 10, 16, 10), mur4(2, 16, 10, 16, 14), mur4(3, 16, 14, 10, 14), mur4(4, 10, 14, 10, 10)]
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 4.5, "style": "cachee", "nom": "Plan piece"}); pg.wait_for_timeout(500)
        send({"t": "patch", "objets": ms, "sel": []}); pg.wait_for_timeout(500)
        pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "piece", "z": -7.5}); pg.wait_for_timeout(300)
        pg.evaluate("window.__cadre(13,12,12)"); pg.wait_for_timeout(500)
        clic(13, 12); pc = derniers('piece')
        print('pièce :', [(m['aire'], len(m['contour'])) for m in pc], 'OK' if pc and abs(pc[0]['aire'] - 22.04) < 0.4 and 4 <= len(pc[0]['contour']) <= 8 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "plafondAuto", "z": -7.5}); pg.wait_for_timeout(300); clic(13, 12); pa = derniers('plafondAuto')
        print('plafond automatique :', [(m['aire'], len(m['contour'])) for m in pa], 'OK' if pa and abs(pa[0]['aire'] - 22.04) < 0.4 and not derniers('piece') else 'ECHEC')
        send({"t": "outil", "k": "solAuto", "z": -7.5}); pg.wait_for_timeout(300); clic(13, 12); pa = derniers('solAuto')
        print('sol automatique :', [(m['aire'], len(m['contour'])) for m in pa], 'OK' if pa and abs(pa[0]['aire'] - 22.04) < 0.4 and not derniers('piece') else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape'); pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "piece", "z": -7.5}); pg.wait_for_timeout(300); clic(20, 12)   # hors des murs : non fermée
        print('pièce non fermée :', pg.evaluate("document.getElementById('info').textContent"), 'OK' if not derniers('piece') else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
    if not REEL:   # séparateur de pièces : trois murs + un séparateur ferment la zone (sans lui, la pièce n'est pas fermée)
        def mur5(i, ax, ay, bx, by): return dict(id='sm%d' % i, src='sm%d' % i, c=True, x=ax, y=ay, z=-6.1, x2=bx, y2=by, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=(ax + bx) / 2, cy=(ay + by) / 2, cz=-6.1, ax=(ax + bx) / 2, ay=(ay + by) / 2, az=-6.1)
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 4.5, "style": "cachee", "nom": "Plan separateur"}); pg.wait_for_timeout(500)
        send({"t": "patch", "objets": [mur5(1, 30, 10, 36, 10), mur5(2, 36, 10, 36, 14), mur5(3, 36, 14, 30, 14)], "sel": []}); pg.wait_for_timeout(500)
        pg.evaluate("window.__cadre(33,12,12)"); pg.wait_for_timeout(400)
        pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "piece", "z": -7.5}); pg.wait_for_timeout(300); clic(33, 12)
        print('pièce ouverte sans séparateur :', pg.evaluate("document.getElementById('info').textContent"), 'OK' if not derniers('piece') else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        sep = dict(id='sp1', src='sp1', c=True, x=30, y=9.9, z=-7.5, x2=30, y2=14.1, z2=-7.5, lx=0, ly=0, lz=0, w=0.03, h=0.03, col='#F00020', cat='Séparateurs de pièces', nom='Séparateur de pièces', cx=30, cy=12, cz=-7.5, ax=30, ay=12, az=-7.5)
        send({"t": "patch", "objets": [sep], "sel": []}); pg.wait_for_timeout(500)
        v4 = json.loads(pg.evaluate("window.__vecteur()")); print('séparateur dessiné dans le plan :', any(l.get('sep') for l in v4['lines']))
        pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "piece", "z": -7.5}); pg.wait_for_timeout(300); clic(33, 12)
        ps = derniers('piece'); print('pièce fermée par un séparateur :', [m['aire'] for m in ps], 'OK' if ps and abs(ps[0]['aire'] - 5.9 * 3.8) < 0.5 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        pg.evaluate("window.__log.length=0")
        pg.keyboard.press('r'); pg.keyboard.press('s'); clic(31, 12); clic(35, 12)
        ts = [m for m in derniers('trace') if m.get('k') == 'separateur']; print('outil RS :', ts, 'OK' if ts else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
    if not REEL:   # porte dans un mur : le poché est interrompu, symbole de porte ; la pièce, elle, ignore l'ouverture
        send({"t": "plan", "z": -7.5, "cut": 1.2, "depth": 3, "style": "cachee", "nom": "Plan porte"}); pg.wait_for_timeout(400)
        n2 = json.loads(pg.evaluate("window.__vecteur()"))
        porte = dict(id='pt1', src='pt1', c=False, x=0, y=4, z=-7.5, lx=0.9, ly=0.04, lz=2.1, x2=0, y2=0, z2=0, w=0, h=0, col='#C9A27A', cat='Portes', cx=0, cy=4, cz=-6.4, ax=0, ay=4, az=-6.4, parts=[dict(x=0, y=0, z=0, lx=0.9, ly=0.04, lz=2.1, col='#C9A27A')])
        porte2 = dict(porte); porte2.update(id='pt2', src='pt2', x=13, y=10, cx=13, cy=10, ax=13, ay=10)
        send({"t": "patch", "objets": [porte, porte2], "sel": []}); pg.wait_for_timeout(500)
        v3 = json.loads(pg.evaluate("window.__vecteur()"))
        nm0 = len([q for q in n2['polys'] if q['k'] == 'mur']); nm1 = len([q for q in v3['polys'] if q['k'] == 'mur'])
        print('porte dans un mur : polys mur', nm0, '->', nm1, ', traits +', len(v3['lines']) - len(n2['lines']), 'OK' if nm1 == nm0 + 2 and len(v3['lines']) - len(n2['lines']) > 30 else 'ECHEC')
        nbw = pg.evaluate("window.__cam().picks"); print('mur percé en 3D : picks', nbw, '(murs d origine + portes ; chaque mur percé compte plusieurs segments)', 'OK' if nbw >= 14 else 'ECHEC')
        pg.evaluate("window.__log.length=0")
        send({"t": "outil", "k": "piece", "z": -7.5}); pg.wait_for_timeout(300)
        pg.evaluate("window.__cadre(13,12,12)"); pg.wait_for_timeout(300)
        px_, py_ = pg.evaluate("window.__ecran(13,12)"); pg.mouse.click(px_, py_); pg.wait_for_timeout(400)
        pc2 = derniers('piece'); print('pièce avec porte dans un de ses murs :', [m['aire'] for m in pc2], 'OK' if pc2 and abs(pc2[0]['aire'] - 22.04) < 0.4 else 'ECHEC')
        pg.keyboard.press('Escape'); pg.keyboard.press('Escape')
        pts_ = [pt for q in v3['polys'] for pt in q['pts']]
        coins_ = [(9.9, 9.9), (16.1, 9.9), (16.1, 14.1), (9.9, 14.1)]
        ok_ = [any(abs(pt[0] - cx_) < 1e-3 and abs(pt[1] - cy_) < 1e-3 for pt in pts_) for cx_, cy_ in coins_]
        print('jonctions d angle des murs (coins extérieurs comblés) :', ok_, 'OK' if all(ok_) else 'ECHEC')
        def cdc4(i, ax, ay, az, bx, by, bz, w=0.3): return dict(id='cd%d' % i, src='cd%d' % i, c=True, x=ax, y=ay, z=az, x2=bx, y2=by, z2=bz, lx=0, ly=0, lz=0, w=w, h=0.06, col='#E8A33D', cat='Chemins de câbles', cx=(ax + bx) / 2, cy=(ay + by) / 2, cz=(az + bz) / 2, ax=(ax + bx) / 2, ay=(ay + by) / 2, az=(az + bz) / 2)
        send({"t": "patch", "objets": [cdc4(1, 30, 10, -7, 36, 10, -7), cdc4(2, 36, 10, -7, 36, 14, -7), cdc4(3, 36, 14, -7, 36, 14, -6.7)], "sel": []}); pg.wait_for_timeout(500)
        v4 = json.loads(pg.evaluate("window.__vecteur()"))
        def poly_a(pts, ax, ay, bx, by): return any(all(abs(pt[0] - c[0]) < 1e-3 and abs(pt[1] - c[1]) < 1e-3 for pt, c in zip(sorted(q['pts']), sorted(pts))) for q in v4['polys'] if len(q['pts']) == len(pts))
        tr1 = [(30, 10.15), (36, 10.15), (36, 9.85), (30, 9.85)]
        riser = [(35.97, 13.85), (36.03, 13.85), (36.03, 14.15), (35.97, 14.15)]
        coin_c = any(abs(pt[0] - 36.15) < 1e-3 and abs(pt[1] - 9.85) < 1e-3 for q in v4['polys'] for pt in q['pts'])
        print('CDC dessinés dans le plan (tronçon, montée, coude en onglet) :', poly_a(tr1, 0, 0, 0, 0), poly_a(riser, 0, 0, 0, 0), coin_c, 'OK' if poly_a(tr1, 0, 0, 0, 0) and poly_a(riser, 0, 0, 0, 0) and coin_c else 'ECHEC')
        def piece4(i, nom, dep, x0, y0, x1, y1): return dict(id='pc%d' % i, src='pc%d' % i, c=False, x=(x0 + x1) / 2, y=(y0 + y1) / 2, z=-7.52, lx=0, ly=0, lz=0, col='#ffffff', cat='Pièces', nom=nom, dep=dep, contour='%s,%s;%s,%s;%s,%s;%s,%s' % (x0, y0, x1, y0, x1, y1, x0, y1), sub='1  ·  8 m²', cx=(x0 + x1) / 2, cy=(y0 + y1) / 2, cz=-7.52, ax=(x0 + x1) / 2, ay=(y0 + y1) / 2, az=-7.52)
        send({"t": "patch", "objets": [piece4(1, 'Bureau', 'Tertiaire', 50, 10, 54, 14), piece4(2, 'Salle', 'Tertiaire', 55, 10, 59, 14), piece4(3, 'Local TGBT', 'Technique', 60, 10, 64, 14)], "sel": []}); pg.wait_for_timeout(300)
        v5 = json.loads(pg.evaluate("window.__vecteur()")); n5 = len([q for q in v5['polys'] if q['k'] == 'coul'])
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 4.5, "style": "cachee", "nom": "Plan couleurs", "couleurs": "Département"}); pg.wait_for_timeout(600)
        v6 = json.loads(pg.evaluate("window.__vecteur()")); cl = [q for q in v6['polys'] if q['k'] == 'coul']; cols = sorted(set(q['col'] for q in cl))
        tx = [t['txt'] for t in v6['texts']]
        print('plan de couleurs par département : sans schéma', n5, 'polygone(s) ; avec schéma', len(cl), '(3 pièces + 2 carrés de légende) ; couleurs', len(cols), '(2 attendues) ; légende', 'Tertiaire' in tx, 'Technique' in tx, 'OK' if n5 == 0 and len(cl) == 5 and len(cols) == 2 and 'Tertiaire' in tx and 'Technique' in tx else 'ECHEC')
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 4.5, "style": "cachee", "nom": "Plan couleurs", "couleurs": "Nom"}); pg.wait_for_timeout(600)
        v7 = json.loads(pg.evaluate("window.__vecteur()")); print('plan de couleurs par nom :', len(set(q['col'] for q in v7['polys'] if q['k'] == 'coul')), 'couleurs (3 attendues)', 'OK' if len(set(q['col'] for q in v7['polys'] if q['k'] == 'coul')) == 3 else 'ECHEC')
        send({"t": "annots", "den": 100, "l": [dict(id='n1', k='nuage', x1=30, y1=10, x2=34, y2=13, txt='2', aff='Nuage et repère'), dict(id='n2', k='nuage', x1=40, y1=10, x2=44, y2=13, txt='3', aff='Repère'), dict(id='n3', k='nuage', x1=50, y1=20, x2=54, y2=23, txt='4', aff='Aucun')], "rep": []}); pg.wait_for_timeout(500)
        v8 = json.loads(pg.evaluate("window.__vecteur()")); tn = [t['txt'] for t in v8['texts']]
        nl = len(v8['lines'])
        send({"t": "annots", "den": 100, "l": [], "rep": []}); pg.wait_for_timeout(400)
        v9 = json.loads(pg.evaluate("window.__vecteur()")); nl0 = len(v9['lines'])
        print('nuages de révision : repères', [x for x in tn if x in ('2', '3', '4')], '(2 et 3 attendus, 4 masqué), traits ajoutés', nl - nl0, '(> 100 : boucles + 2 triangles)', 'OK' if '2' in tn and '3' in tn and '4' not in tn and nl - nl0 > 100 else 'ECHEC')
        send({"t": "annots", "den": 100, "l": [dict(id='a1', k='alt', x1=60, y1=30, x2=58, y2=28, txt='+2,80')], "rep": []}); pg.wait_for_timeout(500)
        v10 = json.loads(pg.evaluate("window.__vecteur()")); ta = [t['txt'] for t in v10['texts']]
        print('cote d altitude : texte', '+2,80' in ta, ', traits', len(v10['lines']) - nl0, '(> 18 : cercle, croix, repère, soulignement)', 'OK' if '+2,80' in ta and len(v10['lines']) - nl0 > 18 else 'ECHEC')
        send({"t": "annots", "den": 100, "l": [], "rep": [dict(id='c1', nom='Coupe 1', num='1', det='3', fol='A101', ax=70, ay=10, bx=76, by=10), dict(id='c2', nom='Coupe 2', num='2', ax=70, ay=20, bx=76, by=20)]}); pg.wait_for_timeout(500)
        v11 = json.loads(pg.evaluate("window.__vecteur()")); tt = [t['txt'] for t in v11['texts']]
        print('repère de coupe avec numéro de détail et planche : texte', [x for x in tt if x in ('1', '2', '3', 'A101')], '(3 et A101 pour la coupe sur planche, 2 pour l autre)', 'OK' if '3' in tt and 'A101' in tt and '2' in tt and '1' not in tt else 'ECHEC')
    if not REEL:   # coupe vectorielle : mur coupé (poché), dalle coupée (hachures), mur derrière (trait fin) ; dans le PDF des planches
        mc = dict(id='sc1', src='sc1', c=True, x=2, y=-3, z=-6.1, x2=2, y2=3, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=2, cy=0, cz=-6.1, ax=2, ay=0, az=-6.1)
        sol = dict(id='sc2', src='sc2', c=False, x=0, y=0, z=-7.7, lx=10, ly=10, lz=0.2, x2=0, y2=0, z2=0, w=0, h=0, col='#B8C0CC', cat='Sols', cx=0, cy=0, cz=-7.6, ax=0, ay=0, az=-7.6)
        mb = dict(id='sc3', src='sc3', c=True, x=-4, y=4, z=-6.1, x2=4, y2=4, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=0, cy=4, cz=-6.1, ax=0, ay=4, az=-6.1)
        send({"t": "patch", "objets": [mc, sol, mb], "sel": []}); pg.wait_for_timeout(500)
        send({"t": "plan", "z": 0, "cut": 0, "depth": 1, "style": "cachee", "nom": "Coupe test", "sec": dict(o=[0, 0, -7.5], r=[1, 0, 0], u=[0, 0, 1], d=[0, -1, 0], w=[-5, 5], h=[-0.5, 4], p=[-15, 0])}); pg.wait_for_timeout(800)
        vs = json.loads(pg.evaluate("window.__vecteur()"))
        ks = [q['k'] for q in vs['polys']]
        mu = [q for q in vs['polys'] if q['k'] == 'mur']
        ok = len(mu) == 1 and abs(min(p[0] for p in mu[0]['pts']) - 1.9) < 0.02 and abs(max(p[0] for p in mu[0]['pts']) - 2.1) < 0.02 and abs(max(p[1] for p in mu[0]['pts']) - 2.8) < 0.02
        print('coupe vectorielle :', ks, 'traits', len(vs['lines']), 'rect', [round(x, 2) for x in vs['rect']], 'OK' if ok and ks.count('sol') == 1 and ks.count('bas') >= 1 and len(vs['lines']) > 30 else 'ECHEC')
        # niveaux dans la coupe : un trait mixte horizontal par niveau dans la hauteur de la vue, nom et altitude écrits ; niveau hors cadre ignoré
        send({"t": "plan", "z": 0, "cut": 0, "depth": 1, "style": "cachee", "nom": "Coupe niveaux", "sec": dict(o=[0, 0, -7.5], r=[1, 0, 0], u=[0, 0, 1], d=[0, -1, 0], w=[-5, 5], h=[-0.5, 4], p=[-15, 0]), "niv": [dict(nom="RDC", alt=0.0, z=-7.5), dict(nom="R+1", alt=2.8, z=-4.7), dict(nom="Toit", alt=40.0, z=9.0)]}); pg.wait_for_timeout(800)
        vn = json.loads(pg.evaluate("window.__vecteur()"))
        tn = [t['txt'] for t in vn['texts']]
        hz = [l for l in vn['lines'] if abs(l['a'][1] - l['b'][1]) < 1e-9 and abs(l['a'][1] - 2.8) < 1e-6]
        print('niveaux dans la coupe :', tn, 'traits au niveau R+1', len(hz), 'OK' if 'RDC  ±0,00' in tn and 'R+1  +2,80' in tn and not any('Toit' in t for t in tn) and len(hz) >= 5 and max(l['b'][0] for l in hz) <= 5.0001 else 'ECHEC')
        send({"t": "plan", "z": 0, "cut": 0, "depth": 1, "style": "cachee", "nom": "Coupe sans niveaux", "sec": dict(o=[0, 0, -7.5], r=[1, 0, 0], u=[0, 0, 1], d=[0, -1, 0], w=[-5, 5], h=[-0.5, 4], p=[-15, 0]), "niv": []}); pg.wait_for_timeout(500)
        vn0 = json.loads(pg.evaluate("window.__vecteur()")); print('sans niveaux :', len(vn0['texts']), 'texte(s) (0)', 'OK' if not vn0['texts'] else 'ECHEC')
        def luminaire(i, x, y, z): return dict(id='lu%d' % i, src='lu%d' % i, c=False, x=x, y=y, z=z, lx=0.6, ly=0.6, lz=0.1, col='#FFFFFF', cat='Appareils d\'éclairage', cx=x, cy=y, cz=z, ax=x, ay=y, az=z, parts=[dict(x=0, y=0, z=0, lx=0.6, ly=0.6, lz=0.1, col='#FFFFFF')])
        plaf = dict(id='pf1', src='pf1', c=False, x=0, y=0, z=-4.84, lx=8, ly=6, lz=0.02, col='#E9ECF0', cat='Plafonds', cx=0, cy=0, cz=-4.83, ax=0, ay=0, az=-4.83)
        send({"t": "patch", "objets": [luminaire(1, -1, 1, -4.92), luminaire(2, 2, -1, -4.92), plaf], "sel": []}); pg.wait_for_timeout(300)
        send({"t": "annots", "den": 100, "l": [], "rep": []}); pg.wait_for_timeout(200)
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 2.5, "style": "cachee", "nom": "Plan normal", "haut": False}); pg.wait_for_timeout(500)
        def lum(v): return len([q for q in v['polys'] if q['k'] == 'fam' and any(abs(sum(p[0] for p in q['pts']) / 4 - cx) < 0.01 and abs(sum(p[1] for p in q['pts']) / 4 - cy) < 0.01 for cx, cy in ((-1, 1), (2, -1)))])
        def contour(v): return len([l for l in v['lines'] if all(abs(abs(c[0]) - 4) < 0.01 and abs(c[1]) <= 3.01 or abs(abs(c[1]) - 3) < 0.01 and abs(c[0]) <= 4.01 for c in (l['a'], l['b']))])
        vb = json.loads(pg.evaluate("window.__vecteur()"))
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 2.5, "style": "cachee", "nom": "Plan plafond", "haut": True}); pg.wait_for_timeout(500)
        vh = json.loads(pg.evaluate("window.__vecteur()"))
        print('plan de plafond : luminaires en plan normal', lum(vb), '(0), en plan de plafond', lum(vh), '(2) ; traits du contour du plafond en plus', contour(vh) - contour(vb), '(4)', 'OK' if lum(vb) == 0 and lum(vh) == 2 and contour(vh) - contour(vb) == 4 else 'ECHEC')
        cd = dict(id='cd1', src='cd1', c=True, x=-2, y=-2, z=-5.0, x2=2, y2=-2, z2=-5.0, lx=0, ly=0, lz=0, w=0.02, h=0.02, col='#7A8A99', cat='Conduits', cx=0, cy=-2, cz=-5.0, ax=0, ay=-2, az=-5.0)
        send({"t": "patch", "objets": [cd], "sel": []}); pg.wait_for_timeout(300)
        send({"t": "plan", "z": -7.52, "cut": 3.0, "depth": 3.0, "style": "cachee", "nom": "Plan conduit", "haut": False}); pg.wait_for_timeout(500)
        vc = json.loads(pg.evaluate("window.__vecteur()"))
        pc = [q for q in vc['polys'] if q['k'] in ('bas', 'fam') and all(abs(c[1] + 2) <= 0.0101 for c in q['pts']) and abs(max(c[0] for c in q['pts']) - 2) < 0.02]
        print('conduit dans le plan :', len(pc), 'polygone(s) (1)', 'OK' if len(pc) == 1 else 'ECHEC')
        # style de ligne des lignes de détail : plume et motif (StylesLigne.cs, suppositions d'épaisseur et de tirets)
        def ldet(i, y, x2, sty):
            q = dict(id='ld%d' % i, src='ld%d' % i, c=True, x=0, y=y, z=-7.52, x2=x2, y2=y, z2=-7.52, lx=0, ly=0, lz=0, w=0.03, h=0.03, col='#000000', cat='Lignes', cx=x2 / 2, cy=y, cz=-7.52, ax=x2 / 2, ay=y, az=-7.52)
            if sty: q['sty'] = sty
            return q
        send({"t": "patch", "objets": [ldet(1, 21, 4, 'Lignes fines'), ldet(2, 22, 4, None), ldet(3, 23, 4, 'Lignes larges'), ldet(4, 24, 4, 'Lignes cachées'), ldet(5, 25, 6, 'Axe'), ldet(6, 26, 4, 'Inconnu')], "sel": []}); pg.wait_for_timeout(300)
        send({"t": "annots", "den": 100, "l": [], "rep": []}); pg.wait_for_timeout(200)
        send({"t": "plan", "z": -7.52, "cut": 1.2, "depth": 2.5, "style": "cachee", "nom": "Plan lignes", "haut": False}); pg.wait_for_timeout(500)
        vs = json.loads(pg.evaluate("window.__vecteur()"))
        def ys(y): return [l for l in vs['lines'] if abs(l['a'][1] - y) < 1e-6 and abs(l['b'][1] - y) < 1e-6]
        def lg(l): return abs(l['b'][0] - l['a'][0])
        fine, moy, lar, cach, axe, inc = ys(21), ys(22), ys(23), ys(24), ys(25), ys(26)
        ok_pl = len(fine) == 1 and fine[0]['pen'] == 0.13 and len(moy) == 1 and moy[0]['pen'] == 0.25 and len(lar) == 1 and lar[0]['pen'] == 0.5 and len(inc) == 1 and inc[0]['pen'] == 0.25
        print('style de ligne : plumes fine/moyenne(défaut)/large/inconnu', [len(fine), len(moy), len(lar), len(inc)], 'OK' if ok_pl else 'ECHEC')
        ok_ca = len(cach) == 9 and all(l['pen'] == 0.18 for l in cach) and abs(lg(cach[0]) - 0.3) < 1e-6 and abs(cach[1]['a'][0] - 0.45) < 1e-6 and abs(sum(lg(l) for l in cach) - 2.7) < 1e-6
        print('style de ligne : lignes cachées', len(cach), 'tirets (9), premier', round(lg(cach[0]), 4), '(0,3), longueur totale', round(sum(lg(l) for l in cach), 4), '(2,7)', 'OK' if ok_ca else 'ECHEC')
        longs = [l for l in axe if lg(l) > 0.5]; pts_ = [l for l in axe if lg(l) <= 0.5]
        ok_ax = len(longs) == 4 and len(pts_) == 3 and abs(lg(longs[0]) - 1.2) < 1e-6 and abs(lg(pts_[0]) - 0.05) < 1e-6 and abs(pts_[0]['a'][0] - 1.4) < 1e-6 and abs(max(l['b'][0] for l in axe) - 6) < 1e-6
        print('style de ligne : axe', len(longs), 'traits (4) et', len(pts_), 'points (3)', 'OK' if ok_ax else 'ECHEC')
        # découpage lointain : un mur oblique traversant le plan lointain (y = 5) est tronqué ; « avec ligne » trace en plus sa section (4 traits)
        ob = dict(id='sc9', src='sc9', c=True, x=-2, y=3, z=-6.1, x2=2, y2=7, z2=-6.1, lx=0, ly=0, lz=0, w=0.2, h=2.8, col='#C9CED6', cat='Murs', cx=0, cy=5, cz=-6.1, ax=0, ay=5, az=-6.1)
        send({"t": "patch", "objets": [ob], "sel": []}); pg.wait_for_timeout(300)
        res = {}
        for lg_ in (False, True):
            send({"t": "plan", "z": 0, "cut": 0, "depth": 1, "style": "cachee", "nom": "Coupe lointaine", "sec": dict(o=[0, 0, -7.5], r=[1, 0, 0], u=[0, 0, 1], d=[0, -1, 0], w=[-5, 5], h=[-0.5, 4], p=[-5, 0], l=lg_)}); pg.wait_for_timeout(500)
            vf = json.loads(pg.evaluate("window.__vecteur()"))
            ob_ = [q for q in vf['polys'] if q['k'] == 'bas' and -2.3 < min(p[0] for p in q['pts']) < -1.9]
            res[lg_] = (len(vf['lines']), max(p[0] for q in ob_ for p in q['pts']) if ob_ else 99)
        print('découpage lointain : mur oblique tronqué à x <=', round(res[False][1], 2), '(< 0,3), traits sans ligne', res[False][0], 'avec ligne', res[True][0], '(+4)', 'OK' if res[False][1] < 0.3 and res[True][1] < 0.3 and res[True][0] - res[False][0] == 4 else 'ECHEC')
    pg.screenshot(path='/tmp/t3/interaction.png')
    print('ERREURS_PAGE:', ERR if ERR else 'aucune')
    b.close()
