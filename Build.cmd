@echo off
setlocal
powershell.exe -NoLogo -NoProfile -File "%~dp0plugins\token-lens\build.ps1" -Output "%~dp0TokenLens.exe"
if errorlevel 1 (pause & exit /b 1)
echo Built TokenLens.exe
