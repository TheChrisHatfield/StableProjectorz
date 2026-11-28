@echo off
setlocal
set "WORKSPACE=%~dp0Live.code-workspace"
set "CURSOR_EXE=%LOCALAPPDATA%\Programs\cursor\Cursor.exe"
if exist "%CURSOR_EXE%" (
  start "" "%CURSOR_EXE%" "%WORKSPACE%"
  exit /b 0
)
where cursor >nul 2>&1
if %errorlevel%==0 (
  start "" cursor "%WORKSPACE%"
  exit /b 0
)
echo Cursor not found.
pause
exit /b 1
