@echo off
rem Removes Lumen and its shortcuts.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Uninstall
timeout /t 3 >nul
