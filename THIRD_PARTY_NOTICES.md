# Third-Party Notices

B4U's MIT license covers project-owned source. Third-party packages, vendor libraries, and assets retain their applicable license terms.

## Native and managed dependencies

- The checked-in `native/perforce_native.dll` identifies its Perforce P4 C/C++ API as `P4API/NTX64/2025.2/2907753`. The license and zlib notice come from the matching Perforce source archive, verified against the FreeBSD ports checksum. The bridge also identifies libcurl 8.16.0. [P4 API license](third-party-licenses/Perforce-P4API-2025.2.2907753.txt), [zlib notice](third-party-licenses/Perforce-P4API-zlib-1.2.11.txt), [curl license](third-party-licenses/curl-8.16.0.txt), [FreeBSD distfile checksum](https://github.com/freebsd/freebsd-ports/blob/2026Q3/devel/p4/distinfo)
- [Complete P4API client notices](third-party-licenses/Perforce-P4API-2025.2.2907753-client-notices.txt) reproduce the license statements embedded in the matching Windows SDK, including the OpenSSL 1.x branch. This collection covers the SDK as a whole. Individual features may use a subset.
- The Windows release workflow uses OpenSSL 1.1.1w. This product includes software developed by the OpenSSL Project for use in the OpenSSL Toolkit and cryptographic software written by Eric Young (eay@cryptsoft.com). [OpenSSL 1.1.1w license](third-party-licenses/OpenSSL-1.1.1w.txt)
- The repository includes local builds of [Dock](https://github.com/wieslawsoltes/Dock) and [NodifyAvalonia](https://github.com/BAndysc/nodify-avalonia). [Dock license](third-party-licenses/Dock.txt), [NodifyAvalonia license](third-party-licenses/NodifyAvalonia.txt)
- The HotAvalonia and ReactiveUI SourceGenerators packages under `packages/` include their license files. Review the release dependency graph for any additional notices required by the bundled runtime packages.
- The Windows toast provider uses CommunityToolkit.WinUI.Notifications, System.Drawing.Common, Microsoft.Win32.SystemEvents, C#/WinRT, and the Windows SDK for .NET projection. [Community Toolkit license](third-party-licenses/CommunityToolkit.WinUI.Notifications-7.1.2.md), [System.Drawing license](third-party-licenses/System.Drawing.Common-10.0.10.txt), [System.Drawing notices](third-party-licenses/System.Drawing.Common-10.0.10-NOTICES.txt), [SystemEvents notices](third-party-licenses/Microsoft.Win32.SystemEvents-10.0.10-NOTICES.txt), [C#/WinRT license](third-party-licenses/CsWinRT.txt), [Windows SDK license](https://learn.microsoft.com/legal/windows-sdk/license)

## Distribution

B4U includes the wrapper source and the Windows x64 bridge. The Windows runtime script restores two OpenSSL DLLs. Building the bridge locally also requires the vendor SDK. Keep this file and the third-party-licenses directory together when redistributing the application. The Windows ZIP includes them alongside LICENSE.
