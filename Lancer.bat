@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo === DirectBIM : compilation et lancement ===
if exist bin rmdir /s /q bin
if exist obj rmdir /s /q obj
dotnet build -c Release
if errorlevel 1 (
  echo.
  echo ECHEC DE LA COMPILATION. Envoyez une capture de cette fenetre.
  pause
  exit /b 1
)
start "" "bin\Release\net10.0-windows\DirectBIM.exe"
