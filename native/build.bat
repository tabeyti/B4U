@echo off
rem Builds the native Perforce bridge in the repo-root native folder.
rem This folder is the source of truth for:
rem   - perforce_native.cpp
rem   - perforce_native.dll
rem   - perforce_native.pdb
rem
rem B4U.Perforce links these files directly at build time, so no copy step is needed.
rem
rem Adjust paths:
rem   P4API  -> where you unzipped Perforce's vs2022_static_openssl1.1.1 package
rem   VCPKG  -> the x64-windows-static folder you just built
rem
rem Optional bootstrap:
rem   pwsh -File native/fetch-p4api.ps1 -Uri "<official-perforce-p4api-archive-url>" -Force

cd /d "%~dp0"

rem Set up environment variables - try multiple VS installation paths
set "VCVARS_FOUND="

rem Try VS 2022 Professional
if exist "C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat" (
    call "C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
    set "VCVARS_FOUND=1"
    goto :vcvars_done
)

rem Try VS 2022 Community
if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" (
    call "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
    set "VCVARS_FOUND=1"
    goto :vcvars_done
)

rem Try VS 2022 Enterprise
if exist "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat" (
    call "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat"
    set "VCVARS_FOUND=1"
    goto :vcvars_done
)

rem If none found, show error and exit
if not defined VCVARS_FOUND (
    echo ERROR: Visual Studio 2022 vcvars64.bat not found in any standard location
    echo Please install Visual Studio 2022 or update the path in this script
    exit /b 1
)

:vcvars_done

if exist "%~dp0p4api\include\p4\clientapi.h" (
  set "P4API=%~dp0p4api"
) else (
  set "P4API=C:\dev\proejects\B4U\native\p4api"
)
set P4LIB=%P4API%\lib
set VCPKG=%USERPROFILE%\vcpkg\installed\x64-windows-static

cl /std:c++17 /EHsc /MT /LD ^
  perforce_native.cpp ^
  perforce_native_shared.cpp ^
  json_user.cpp ^
  single_connection.cpp ^
  ticket_utils.cpp ^
  pool.cpp ^
  /Zi ^
  /I "%P4API%\include" ^
  /I "%VCPKG%\include" ^
  "%P4LIB%\libclient.lib" ^
  "%P4LIB%\librpc.lib" ^
  "%P4LIB%\libsupp.lib" ^
  "%P4LIB%\libp4api.lib" ^
  "%VCPKG%\lib\libssl.lib" ^
  "%VCPKG%\lib\libcrypto.lib" ^
  "%VCPKG%\lib\libcurl.lib" ^
  "%VCPKG%\lib\sqlite3.lib" ^
  ws2_32.lib advapi32.lib crypt32.lib iphlpapi.lib bcrypt.lib user32.lib shell32.lib ole32.lib ^
  /link /machine:x64 /out:perforce_native.dll

if errorlevel 1 exit /b %errorlevel%

echo.
echo Native build complete.
echo Artifacts remain in %CD%.
echo B4U.Perforce now links directly to native\perforce_native.* during dotnet build.
