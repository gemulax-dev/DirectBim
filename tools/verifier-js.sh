#!/bin/sh
# Vérifie la syntaxe du JavaScript de la page 3D (Ressources/page.html) sans lancer l'application.
cd "$(dirname "$0")/.."
python3 - <<'PY'
import re,sys
h=open('Ressources/page.html',encoding='utf-8').read()
m=re.findall(r'<script type="module">(.*?)</script>',h,re.S)
if not m: print('aucun script module trouvé'); sys.exit(1)
open('/tmp/page-module.mjs','w',encoding='utf-8').write(m[-1])
PY
node --check /tmp/page-module.mjs && echo "JS : syntaxe OK"
python3 tools/verifier-autotest.py
node tools/test-dessin.js || exit 1
