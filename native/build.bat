@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "REPO_ROOT=%%~fI"

if "%VSCMD_ARG_TGT_ARCH%"=="x64" goto :vcvars_done
if defined VisualStudioVersion goto :vcvars_done

set "VCVARS_BAT="
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%VSWHERE%" (
    for /f "usebackq delims=" %%I in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find VC\Auxiliary\Build\vcvars64.bat`) do (
        set "VCVARS_BAT=%%I"
    )
)

if not defined VCVARS_BAT if exist "C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS_BAT=C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS_BAT if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS_BAT=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS_BAT if exist "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS_BAT=C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat"

if not defined VCVARS_BAT (
    echo ERROR: Could not find vcvars64.bat.
    echo Install Visual Studio 2022 C++ tools, then retry.
    exit /b 1
)

call "%VCVARS_BAT%" >nul 2>&1
if errorlevel 1 (
    echo ERROR: Failed to initialize MSVC environment.
    exit /b 1
)

:vcvars_done
if not exist "%SCRIPT_DIR%perforce_native.cpp" (
    echo ERROR: Missing source file: %SCRIPT_DIR%perforce_native.cpp
    exit /b 1
)

if defined P4API_ROOT (
    set "P4API=%P4API_ROOT%"
) else (
    set "P4API=%SCRIPT_DIR%p4api"
)
for %%I in ("%P4API%") do set "P4API=%%~fI"
set "P4LIB=%P4API%\lib"
set "P4INCLUDE=%P4API%\include"

if not exist "%P4INCLUDE%\p4\clientapi.h" (
    echo ERROR: P4API headers not found under "%P4INCLUDE%".
    echo Run: pwsh -File native/fetch-p4api.ps1 -Uri ^<official-p4api-url^> -Force
    exit /b 1
)

set "VCPKG_TRIPLET=x64-windows-static"
set "VCPKG="
if defined VCPKG_INSTALLED_ROOT (
    if exist "%VCPKG_INSTALLED_ROOT%\lib" set "VCPKG=%VCPKG_INSTALLED_ROOT%"
)
if not defined VCPKG if exist "%USERPROFILE%\vcpkg\installed\%VCPKG_TRIPLET%\lib" (
    set "VCPKG=%USERPROFILE%\vcpkg\installed\%VCPKG_TRIPLET%"
)
if not defined VCPKG if defined VCPKG_ROOT (
    if exist "%VCPKG_ROOT%\installed\%VCPKG_TRIPLET%\lib" set "VCPKG=%VCPKG_ROOT%\installed\%VCPKG_TRIPLET%"
)
if not defined VCPKG (
    set "VCPKG=%USERPROFILE%\vcpkg\installed\%VCPKG_TRIPLET%"
)
for %%I in ("%VCPKG%") do set "VCPKG=%%~fI"

set "OPENSSL_BASE="
if defined OPENSSL_ROOT (
    set "OPENSSL_BASE=%OPENSSL_ROOT%"
) else if exist "%SCRIPT_DIR%openssl-1.1.1\lib" (
    set "OPENSSL_BASE=%SCRIPT_DIR%openssl-1.1.1"
) else if exist "%REPO_ROOT%\third_party\openssl-1.1.1\lib" (
    set "OPENSSL_BASE=%REPO_ROOT%\third_party\openssl-1.1.1"
)
if defined OPENSSL_BASE for %%I in ("%OPENSSL_BASE%") do set "OPENSSL_BASE=%%~fI"

if defined OPENSSL_BASE (
    set "SSL_LIB=%OPENSSL_BASE%\lib\libssl.lib"
    set "CRYPTO_LIB=%OPENSSL_BASE%\lib\libcrypto.lib"
    set "OPENSSL_INCLUDE=%OPENSSL_BASE%\include"
) else (
set "SSL_LIB=%VCPKG%\lib\libssl.lib"
set "CRYPTO_LIB=%VCPKG%\lib\libcrypto.lib"
set "OPENSSL_INCLUDE=%VCPKG%\include"
)
if not exist "%SSL_LIB%" if exist "%OPENSSL_BASE%\lib\libeay32.lib" set "SSL_LIB=%OPENSSL_BASE%\lib\libeay32.lib"
if not exist "%CRYPTO_LIB%" if exist "%OPENSSL_BASE%\lib\ssleay32.lib" set "CRYPTO_LIB=%OPENSSL_BASE%\lib\ssleay32.lib"
if not exist "%SSL_LIB%" if exist "%VCPKG%\lib\libeay32.lib" set "SSL_LIB=%VCPKG%\lib\libeay32.lib"
if not exist "%CRYPTO_LIB%" if exist "%VCPKG%\lib\ssleay32.lib" set "CRYPTO_LIB=%VCPKG%\lib\ssleay32.lib"

if not exist "%SSL_LIB%" (
    echo ERROR: SSL library not found under "%VCPKG%\lib".
    echo Expected one of: libssl.lib, libeay32.lib
    echo Run: native\setup.bat
    exit /b 1
)
if not exist "%CRYPTO_LIB%" (
    echo ERROR: Crypto library not found under "%VCPKG%\lib".
    echo Expected one of: libcrypto.lib, ssleay32.lib
    echo Run: native\setup.bat
    exit /b 1
)
if not exist "%OPENSSL_INCLUDE%\openssl\ssl.h" (
    echo ERROR: Missing OpenSSL headers under "%OPENSSL_INCLUDE%".
    echo Set OPENSSL_ROOT to your OpenSSL install folder.
    exit /b 1
)
if not exist "%VCPKG%\lib\libcurl.lib" (
    echo ERROR: Missing "%VCPKG%\lib\libcurl.lib".
    echo Run: native\setup.bat
    exit /b 1
)

where dumpbin >nul 2>&1
if not errorlevel 1 (
    dumpbin /linkermember:1 "%CRYPTO_LIB%" | findstr /C:"FIPS_mode_set" >nul
    if errorlevel 1 (
        echo ERROR: "%CRYPTO_LIB%" is missing FIPS_mode_set.
        echo Your P4API libs are OpenSSL 1.1.1-based, but this crypto lib is likely OpenSSL 3.x.
        echo Fix options:
        echo   1^) Auto-fetch OpenSSL 1.1.1w static package:
        echo      native\setup.bat
        echo      then rerun native\build.bat
        echo   2^) Use OpenSSL 1.1.1 static libs and set OPENSSL_ROOT to that location.
        echo   3^) Use a P4API package built for OpenSSL 3 and re-run build.
        exit /b 1
    )
)
if not exist "%VCPKG%\lib\sqlite3.lib" (
    echo ERROR: Missing "%VCPKG%\lib\sqlite3.lib".
    echo Run: native\setup.bat
    exit /b 1
)

set "OPENSSL_BIN="
if defined OPENSSL_BASE if exist "%OPENSSL_BASE%\bin" set "OPENSSL_BIN=%OPENSSL_BASE%\bin"
if not defined OPENSSL_BIN if exist "%VCPKG%\bin" set "OPENSSL_BIN=%VCPKG%\bin"

pushd "%SCRIPT_DIR%"
cl /nologo /std:c++17 /EHsc /MT /LD perforce_native.cpp ^
  /Zi ^
  /I "%P4INCLUDE%" ^
  /I "%OPENSSL_INCLUDE%" ^
  /I "%VCPKG%\include" ^
  "%P4LIB%\libclient.lib" ^
  "%P4LIB%\librpc.lib" ^
  "%P4LIB%\libsupp.lib" ^
  "%P4LIB%\libp4api.lib" ^
  "%SSL_LIB%" ^
  "%CRYPTO_LIB%" ^
  "%VCPKG%\lib\libcurl.lib" ^
  "%VCPKG%\lib\sqlite3.lib" ^
  ws2_32.lib advapi32.lib crypt32.lib iphlpapi.lib bcrypt.lib user32.lib shell32.lib ole32.lib ^
  /link /machine:x64 /out:perforce_native.dll
if errorlevel 1 (
    popd
    exit /b 1
)

set "NATIVE_OUT=%REPO_ROOT%\B4U.Perforce\Native"
if not exist "%NATIVE_OUT%" mkdir "%NATIVE_OUT%"
copy /Y ".\perforce_native.cpp" "%NATIVE_OUT%\perforce_native.cpp" >nul
copy /Y ".\perforce_native.dll" "%NATIVE_OUT%\perforce_native.dll" >nul
if exist ".\perforce_native.pdb" copy /Y ".\perforce_native.pdb" "%NATIVE_OUT%\perforce_native.pdb" >nul
if defined OPENSSL_BIN (
    if exist "%OPENSSL_BIN%\libcrypto-1_1-x64.dll" copy /Y "%OPENSSL_BIN%\libcrypto-1_1-x64.dll" "%NATIVE_OUT%\libcrypto-1_1-x64.dll" >nul
    if exist "%OPENSSL_BIN%\libssl-1_1-x64.dll" copy /Y "%OPENSSL_BIN%\libssl-1_1-x64.dll" "%NATIVE_OUT%\libssl-1_1-x64.dll" >nul
)
if not exist "%NATIVE_OUT%\libcrypto-1_1-x64.dll" echo WARNING: Missing runtime dependency libcrypto-1_1-x64.dll in %NATIVE_OUT%
if not exist "%NATIVE_OUT%\libssl-1_1-x64.dll" echo WARNING: Missing runtime dependency libssl-1_1-x64.dll in %NATIVE_OUT%
popd

echo Build complete: %SCRIPT_DIR%perforce_native.dll
echo Synced outputs to: %NATIVE_OUT%
exit /b 0
