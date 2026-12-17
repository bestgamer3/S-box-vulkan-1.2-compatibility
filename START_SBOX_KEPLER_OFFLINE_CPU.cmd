@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Test-Sbox.ps1" -Native -Preset Performance -LocalSandbox -CpuGeometry %*
set RC=%ERRORLEVEL%
echo Exit code: %RC% -- Send Alpha 11 logs
pause
exit /b %RC%
