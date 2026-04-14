@echo off
setlocal

set "OPENSSL_111_DEFAULT_URI=https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-1.1.1w.zip"

if defined VCPKG_ROOT (
    set "VCPKG_ROOT=%VCPKG_ROOT%"
) else (
    set "VCPKG_ROOT=%USERPROFILE%\vcpkg"
)

if not exist "%VCPKG_ROOT%\.git" (
    echo Cloning vcpkg into "%VCPKG_ROOT%"...
    git clone https://github.com/microsoft/vcpkg "%VCPKG_ROOT%"
    if errorlevel 1 exit /b 1
) else (
    echo vcpkg already exists at "%VCPKG_ROOT%".
)

if not exist "%VCPKG_ROOT%\vcpkg.exe" (
    echo Bootstrapping vcpkg...
    call "%VCPKG_ROOT%\bootstrap-vcpkg.bat"
    if errorlevel 1 exit /b 1
)

echo Installing native dependencies...
call "%VCPKG_ROOT%\vcpkg.exe" install openssl:x64-windows-static
if errorlevel 1 exit /b 1
call "%VCPKG_ROOT%\vcpkg.exe" install curl[core,ssl]:x64-windows-static
if errorlevel 1 exit /b 1
call "%VCPKG_ROOT%\vcpkg.exe" install sqlite3:x64-windows-static
if errorlevel 1 exit /b 1

set "OPENSSL_111_SOURCE=%~1"
if not defined OPENSSL_111_SOURCE if defined OPENSSL_111_URI_ENV set "OPENSSL_111_SOURCE=%OPENSSL_111_URI_ENV%"
if not defined OPENSSL_111_SOURCE if exist "%USERPROFILE%\Downloads\openssl-1.1.1w.zip" set "OPENSSL_111_SOURCE=%USERPROFILE%\Downloads\openssl-1.1.1w.zip"
if not defined OPENSSL_111_SOURCE set "OPENSSL_111_SOURCE=%OPENSSL_111_DEFAULT_URI%"

set "VCPKG_TRIPLET_ROOT=%VCPKG_ROOT%\installed\x64-windows-static"
if not exist "%VCPKG_TRIPLET_ROOT%" mkdir "%VCPKG_TRIPLET_ROOT%"

echo Ensuring OpenSSL 1.1.1w compatibility files are installed...
if exist "%OPENSSL_111_SOURCE%" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fetch-openssl111.ps1" -ArchivePath "%OPENSSL_111_SOURCE%" -Destination "%VCPKG_TRIPLET_ROOT%" -Force
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fetch-openssl111.ps1" -Uri "%OPENSSL_111_SOURCE%" -Destination "%VCPKG_TRIPLET_ROOT%" -Force
)
if errorlevel 1 exit /b 1

set "VCPKG_LIB=%VCPKG_ROOT%\installed\x64-windows-static\lib"
if not exist "%VCPKG_LIB%\libssl.lib" if not exist "%VCPKG_LIB%\libeay32.lib" (
    echo WARNING: SSL static lib not found in "%VCPKG_LIB%".
    echo If your P4API package requires OpenSSL 1.1.1 specifically, install matching libs and set VCPKG_INSTALLED_ROOT before build.
)

echo OpenSSL 1.1.1w source used: %OPENSSL_111_SOURCE%
echo If needed, override source by running:
echo   native\setup.bat ^<local-zip-path-or-archive-url^>
echo   or set OPENSSL_111_URI_ENV then rerun setup

echo Setup complete.
echo Next: native\build.bat
exit /b 0
