@echo off
cd /d "%~dp0"

REM One-click IL2CPP build -> Build_IL2CPP\StableProjectorz.exe
REM User guide: BUILD_INSTRUCTIONS.md (section "Using build_for_testing.bat")
REM Double-click, or: build_for_testing.bat [clean]
REM If PowerShell is missing, falls back to Unity directly (no progress bar).

if /i "%~1"=="clean" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_for_testing.ps1" -Clean
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_for_testing.ps1"
)
if "%ERRORLEVEL%"=="9009" goto RunUnityDirectly
exit /b %ERRORLEVEL%

:RunUnityDirectly
echo PowerShell not available. Running Unity directly...
set "PROJECT_PATH_NO_TRAIL=%~dp0"
set "PROJECT_PATH_NO_TRAIL=%PROJECT_PATH_NO_TRAIL:~0,-1%"
set "LOG_TEMP=%~dp0build_log_temp.txt"
set "LOG_FILE=%~dp0build_output.txt"
if not defined UNITY_EXE (
    for /f "usebackq delims=" %%U in (`call "%~dp0scripts\resolve_unity_editor.cmd"`) do set "UNITY_EXE=%%U"
)
if not defined UNITY_EXE (echo ERROR: Unity not found. Set UNITY_EXE or copy build_for_testing.local.ps1.example to build_for_testing.local.ps1 & pause & exit /b 1)
if not exist "%UNITY_EXE%" (echo ERROR: Unity not found at "%UNITY_EXE%". & pause & exit /b 1)
if not defined SPZ_BUILD_ALLOW_UNITY_RUNNING (
    tasklist /FI "IMAGENAME eq Unity.exe" 2>nul | find /I "Unity.exe" >nul
    if not errorlevel 1 (
        echo Unity is already running. Closing Unity.exe, UnityCrashHandler64.exe, and UnityShaderCompiler.exe...
        taskkill /F /IM Unity.exe /T >nul 2>&1
        taskkill /F /IM UnityCrashHandler64.exe /T >nul 2>&1
        taskkill /F /IM UnityShaderCompiler.exe /T >nul 2>&1
        timeout /t 2 /nobreak >nul
        tasklist /FI "IMAGENAME eq Unity.exe" 2>nul | find /I "Unity.exe" >nul
        if not errorlevel 1 (
            echo ERROR: Could not close Unity.exe. End it in Task Manager, then run the build again.
            pause
            exit /b 1
        )
        echo Unity closed. Continuing the build.
    )
)
if exist "%~dp0Library\lock" del /f /q "%~dp0Library\lock" 2>nul
echo Launching Unity...
"%UNITY_EXE%" -batchmode -quit -projectPath "%PROJECT_PATH_NO_TRAIL%" -executeMethod BuildForTesting.BuildWin64 -logFile "%LOG_TEMP%"
set "UNITY_EXIT=%ERRORLEVEL%"
if exist "%LOG_TEMP%" copy /y "%LOG_TEMP%" "%LOG_FILE%" >nul
echo.
echo *** BUILD FINISHED. Unity exit code: %UNITY_EXIT% ***
echo.
if exist "%~dp0Build_IL2CPP\StableProjectorz.exe" (
    echo Build succeeded.
    pause
    exit /b 0
)
echo ERROR: No exe produced. Check build_output.txt for errors.
echo.
if exist "%LOG_FILE%" (
    echo Full log: %LOG_FILE%
    echo PowerShell is unavailable, so this window does not print a log tail.
)
pause
exit /b 1
