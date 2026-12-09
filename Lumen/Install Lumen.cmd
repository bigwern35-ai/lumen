@echo off
rem Installs Lumen for you only (no admin). Adds Desktop and Start menu shortcuts.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1"
timeout /t 3 >nul
