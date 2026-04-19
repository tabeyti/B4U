git clone https://github.com/microsoft/vcpkg %USERPROFILE%\vcpkg
%USERPROFILE%\vcpkg\bootstrap-vcpkg.bat
cd %USERPROFILE%\vcpkg
vcpkg install openssl:x64-windows-static
vcpkg install curl[core,ssl]:x64-windows-static
vcpkg install sqlite3:x64-windows-static
@REM need to download  https://github.com/openssl/openssl/releases/download/OpenSSL_1_1_1w/openssl-1.1.1w.tar.gz and extract lib/include/bin folders to %USERPROFILE%\vcpkg\installed\x64-windows-static