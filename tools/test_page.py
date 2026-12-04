import json,base64,sys
from playwright.sync_api import sync_playwright
d=json.load(open('/tmp/proj/real.dbim',encoding='utf-8'))
def brut(o):
    cdc=o['Type']=='cdc'
    c=((o['X']+o['X2'])/2,(o['Y']+o['Y2'])/2,(o['Z']+o['Z2'])/2) if cdc else (o['X'],o['Y'],o['Z']+o['LZ']/2)
    return dict(id=o['Id'],src=o.get('Source') or o['Id'],c=cdc,x=o['X'],y=o['Y'],z=o['Z'],lx=o['LX'],ly=o['LY'],lz=o['LZ'],x2=o['X2'],y2=o['Y2'],z2=o['Z2'],w=o['Largeur'],h=o['Hauteur'],col=o['Couleur'],cat=o['Dossier'].split('/')[-1],cx=c[0],cy=c[1],cz=c[2],ax=o['AX'] if o.get('AncreOk') else c[0],ay=o['AY'] if o.get('AncreOk') else c[1],az=o['AZ'] if o.get('AncreOk') else c[2])
A=['Origine interne','Point de topographie','Point de base du projet','Feuilles','Nuages de points','Composants de légende','Eléments de détail','<Esquisse>',"Ligne d'axe"]
objs=[brut(o) for o in d['Objets'] if o['Dossier'].split('/')[-1] not in A]
geo=open('/tmp/proj/real.dbim.geo','rb').read()
mode=sys.argv[1]; z=float(sys.argv[2]); cut=float(sys.argv[3]); depth=float(sys.argv[4])
with sync_playwright() as p:
    b=p.chromium.launch(executable_path="/usr/bin/google-chrome",args=["--no-sandbox","--use-gl=swiftshader","--enable-unsafe-swiftshader","--ignore-gpu-blocklist"])
    pg=b.new_page(viewport={"width":1300,"height":800})
    ERR=[]
    pg.on("pageerror",lambda e:ERR.append(str(e)[:300]))
    pg.on("console",lambda m: ERR.append("console:"+m.text[:200]) if m.type=="error" and "404" not in m.text else None)
    pg.goto("http://localhost:8765/page.html"); pg.wait_for_timeout(2500)
    send=lambda o: pg.evaluate("o=>window.__send({data:o})",o)
    CH=1500000; n=(len(geo)+CH-1)//CH
    send({"t":"geo-debut","n":n,"len":len(geo)})
    for i in range(n): send({"t":"geo","i":i,"d":base64.b64encode(geo[i*CH:(i+1)*CH]).decode()})
    pg.wait_for_timeout(3000)
    send({"t":"scene","objets":objs,"liens":[],"sel":[]}); pg.wait_for_timeout(2500)
    if mode=="plan":
        send({"t":"plan","z":z,"cut":cut,"depth":depth,"style":"cachee","nom":"Plan test"}); pg.wait_for_timeout(2500)
    if mode=="3d": pg.click("text=Iso"); pg.wait_for_timeout(1500)
    pg.screenshot(path="/tmp/t3/real_%s.png"%mode)
    print(pg.evaluate("document.getElementById('info')?document.getElementById('info').textContent:''"))
    print('ERREURS_PAGE:',ERR if ERR else 'aucune')
    b.close()
    sys.exit(1 if ERR else 0)
