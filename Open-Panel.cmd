@echo off
setlocal
if not exist "%~dp0TokenLens.exe" call "%~dp0Build.cmd"
if not exist "%~dp0TokenLens.exe" exit /b 1
start "" "%~dp0TokenLens.exe" --dashboard
