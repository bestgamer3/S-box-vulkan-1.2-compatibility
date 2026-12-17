@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Test-Sbox.ps1" -PrepareNative -Preset Keep %*
set RC=%ERRORLEVEL%
echo Exit code: %RC%
pause
exit /b %RC%
