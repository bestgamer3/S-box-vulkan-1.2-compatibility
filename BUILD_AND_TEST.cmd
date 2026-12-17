@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build-And-Test.ps1" %*
set RC=%ERRORLEVEL%
echo.
echo Exit code: %RC% -- Please send Kepler_Alpha5.txt and Alpha5_720p.bmp / Alpha5_1080p.bmp
pause
exit /b %RC%
