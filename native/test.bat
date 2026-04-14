@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
set "DLL=%SCRIPT_DIR%perforce_native.dll"

if not exist "%DLL%" (
    echo ERROR: "%DLL%" not found.
    echo Run: native\build.bat
    exit /b 1
)

where dumpbin >nul 2>&1
if errorlevel 1 (
    echo WARNING: dumpbin not found. Native smoke test skipped.
    exit /b 0
)

dumpbin /exports "%DLL%" | findstr /C:"p4_"
if errorlevel 1 (
    echo ERROR: No exported p4_ symbols found in perforce_native.dll.
    exit /b 1
)

echo Native smoke test passed.
exit /b 0
