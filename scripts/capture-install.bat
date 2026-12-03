@echo off
rem Double-click, or drag the entry .bat onto this file.
rem Runs scripts\capture-install.ps1 and writes the transcript to logs\install-capture\<time>\.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0capture-install.ps1" %*
echo.
pause
