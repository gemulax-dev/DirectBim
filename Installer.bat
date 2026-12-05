@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo === DirectBIM : creation de l'application ===
set DEST=%LOCALAPPDATA%\DirectBIM\app
taskkill /f /im DirectBIM.exe >nul 2>&1
timeout /t 1 /nobreak >nul
if exist obj rmdir /s /q obj
dotnet publish -c Release -r win-x64 --self-contained false -o "%DEST%"
if errorlevel 1 (
  echo.
  echo ECHEC. Envoyez une capture de cette fenetre.
  pause
  exit /b 1
)
copy /y DirectBIM.ico "%DEST%\DirectBIM.ico" >nul
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell); foreach($d in @([Environment]::GetFolderPath('Desktop'),[Environment]::GetFolderPath('Programs'))){ $l=$s.CreateShortcut($d+'\DirectBIM.lnk'); $l.TargetPath='%DEST%\DirectBIM.exe'; $l.WorkingDirectory='%DEST%'; $l.IconLocation='%DEST%\DirectBIM.ico'; $l.Save() }"
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell); $p=Join-Path $env:APPDATA 'Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar'; if(Test-Path $p){ Get-ChildItem $p -Filter 'DirectBIM*.lnk' | ForEach-Object { $l=$s.CreateShortcut($_.FullName); $l.IconLocation='%DEST%\DirectBIM.ico'; $l.Save() } }"
ie4uinit.exe -ClearIconCache >nul 2>&1
ie4uinit.exe -show >nul 2>&1
echo.
echo Termine. DirectBIM est sur le bureau et dans le menu Demarrer.
echo Si l'ancien logo reste dans la barre des taches : clic droit sur l'icone, "Detacher de la barre des taches", puis relance DirectBIM et epingle-le de nouveau.
pause
