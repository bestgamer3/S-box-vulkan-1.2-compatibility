@echo off
setlocal
cd /d "%~dp0"
call "%~dp0TEST_SBOX_ALPHA8.cmd" -BuildOnly %*
exit /b %ERRORLEVEL%
