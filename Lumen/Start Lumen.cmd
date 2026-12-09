@echo off
rem Starts Lumen's tiny local server (it stops by itself when idle) and opens Lumen in its own window.
start "" /b powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0serve.ps1"
timeout /t 1 /nobreak >nul
start "" msedge --app=http://127.0.0.1:43117/
