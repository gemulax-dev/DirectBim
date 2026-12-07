# Fonctions communes des étapes CI (capture d'écran, lancement de l'autotest)
New-Item -ItemType Directory -Force result | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Capture($nom) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
  $bmp.Save("result\$nom.png"); $g.Dispose(); $bmp.Dispose()
}
function Lancer($projet, $dossier, $extra, $secondes, $prefixe) {
  New-Item -ItemType Directory -Force $dossier | Out-Null
  $args2 = @("--test", (Resolve-Path $projet).Path, (Resolve-Path $dossier).Path) + $extra
  $p = Start-Process -FilePath "out\DirectBIM.exe" -ArgumentList $args2 -PassThru
  $faits = @{}
  $fin = (Get-Date).AddSeconds($secondes)
  while (-not $p.HasExited -and (Get-Date) -lt $fin) {
    Get-ChildItem $dossier -Filter "etape-*.txt" | ForEach-Object {
      if (-not $faits.ContainsKey($_.Name)) { Start-Sleep -Milliseconds 800; Capture ($prefixe + $_.BaseName); $faits[$_.Name] = 1 }
    }
    Start-Sleep -Milliseconds 400
  }
  if (-not $p.HasExited) { Capture ($prefixe + "timeout"); Stop-Process -Id $p.Id -Force; "TIMEOUT" | Out-File "$dossier\timeout.txt" }
}
