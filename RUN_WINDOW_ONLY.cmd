@echo off
setlocal
cd /d "%~dp0"
if not exist "%~dp0build\KeplerProbe.dll" (
  echo Run BUILD_AND_TEST.cmd first.
  pause
  exit /b 1
)
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Run-Window.ps1" %*
set RC=%ERRORLEVEL%
echo Exit code: %RC% -- see Kepler_Alpha5_Window.txt
pause
exit /b %RC%
