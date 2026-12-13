@echo off
setlocal
powershell.exe -NoLogo -NoProfile -File "%~dp0Install-Plugin.ps1"
if errorlevel 1 (pause & exit /b 1)
pause
