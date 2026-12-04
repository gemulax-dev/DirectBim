#!/bin/bash
# Vérification complète avant livraison. Usage : tools/verifier.sh <dossier DirectBIM> <dossier ExecuteBim> <dossier DLL Revit>
set -u
D=${1:-/mnt/user-data/outputs/DirectBIM}; E=${2:-/mnt/user-data/outputs/ExecuteBim}; R=${3:-/tmp/rv}
export DOTNET_CLI_TELEMETRY_OPTOUT=1; ECHEC=0
for SDK in /opt/dotnet /opt/dotnet11; do
  [ -x $SDK/dotnet ] || continue
  V=$($SDK/dotnet --version)
  rm -rf /tmp/v_d /tmp/v_o /tmp/v_e; cp -r "$D" /tmp/v_d; cp -r "$E" /tmp/v_e; rm -rf /tmp/v_d/obj /tmp/v_d/bin /tmp/v_e/obj /tmp/v_e/bin
  # même commande que Installer.bat (hors dossier de sortie)
  CMD=$(tr -d '\r' < "$D/Installer.bat" | grep "dotnet publish" | sed 's/-o "%DEST%"//')
  (cd /tmp/v_d && $SDK/$CMD -p:EnableWindowsTargeting=true -o /tmp/v_o >/tmp/v_d.log 2>&1) && echo "OK   DirectBIM publish (SDK $V)" || { echo "ECHEC DirectBIM publish (SDK $V)"; grep -E "error" /tmp/v_d.log | sort -u | head; ECHEC=1; }
  (cd /tmp/v_e && $SDK/dotnet build -p:EnableWindowsTargeting=true -p:RevitDir=$R >/tmp/v_e.log 2>&1) && echo "OK   ExecuteBim build (SDK $V)" || { echo "ECHEC ExecuteBim build (SDK $V)"; grep -E "error" /tmp/v_e.log | sort -u | head; ECHEC=1; }
done
# page 3D : extraction du HTML, three en local, chrome headless sur la vraie maquette
python3 - "$D" <<'PY'
import re,sys
s=open(sys.argv[1]+'/PageWeb.cs',encoding='utf-8').read()
h=re.search(r'"""\s*\n(.*)\n\s*"""',s,re.S).group(1)
h=re.sub(r'<script type="importmap">.*?</script>','<script type="importmap">{"imports":{"three":"/t/build/three.module.js","three/addons/":"/t/examples/jsm/"}}</script>',h,flags=re.S)
h=h.replace('<head>','<head><script>window.__log=[];window.chrome={webview:{postMessage:o=>window.__log.push(o),addEventListener:(t,f)=>{window.__send=f;}}};</script>',1)
open('/tmp/t3/page.html','w').write(h)
PY
(curl -s localhost:8765 >/dev/null 2>&1) || (cd /tmp/t3 && setsid nohup python3 -m http.server 8765 >/dev/null 2>&1 </dev/null &); sleep 1
if [ -f /tmp/proj/real.dbim ]; then
  python3 "$D/tools/test_page.py" 3d 0 0 0 >/tmp/p3d.log 2>&1 && echo "OK   page 3D sur la vraie maquette" || { echo "ECHEC page 3D"; tail -3 /tmp/p3d.log; ECHEC=1; }
  python3 "$D/tools/test_page.py" plan -7.52 3.5 4.5 >/tmp/pplan.log 2>&1 && echo "OK   page plan sur la vraie maquette" || { echo "ECHEC page plan"; tail -3 /tmp/pplan.log; ECHEC=1; }
fi
echo; [ $ECHEC = 0 ] && echo "TOUT EST VERT" || echo "ECHECS A CORRIGER"; exit $ECHEC
