@echo off
call "%~dp0BUILD_AND_TEST.cmd" -Smoke
exit /b %ERRORLEVEL%
