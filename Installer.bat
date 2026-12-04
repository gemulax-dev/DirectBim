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
echo.
echo Termine. DirectBIM est sur le bureau et dans le menu Demarrer.
echo Pour l'epingler : lance-le, clic droit sur son icone dans la barre des taches, "Epingler a la barre des taches".
pause
