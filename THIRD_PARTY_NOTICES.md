# Third-Party Notices

B4U's MIT license covers project-owned source. Third-party packages, vendor libraries, and assets retain their applicable license terms.

## Native and managed dependencies

- The Windows bridge uses P4API/NTX64/2025.2/3148719, curl 8.23.0 and zlib 1.2.11. [P4API license](third-party-licenses/Perforce-P4API-2025.2.3148719.txt), [complete SDK notices](third-party-licenses/Perforce-P4API-2025.2.3148719-client-notices.txt), [zlib license](third-party-licenses/Perforce-P4API-zlib-1.2.11.txt), [curl license](third-party-licenses/curl-8.23.0.txt)
- The Windows package includes OpenSSL 3.5.10 from FireDaemon. [Apache 2.0 license](third-party-licenses/OpenSSL-3.5.10.txt)
- The [application dependency inventory and notices](third-party-licenses/Application-dependencies.txt) cover the managed application, native graphics libraries, fonts and icons. Includes Font Awesome 6 Free by Fonticons, Inc. under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), Material Design Icons by Pictogrammers and Inter by the Inter Project Authors.
- Self-contained Windows packages include Microsoft runtime components. [.NET license and notices](third-party-licenses/microsoft.netcore.app.runtime.win-x64-11.0.0.txt), [Windows Desktop license](third-party-licenses/microsoft.windowsdesktop.app.runtime.win-x64-11.0.0.txt)
- The local NuGet feed contains patched [Dock](https://github.com/wieslawsoltes/Dock) and [ReactiveUI.SourceGenerators](https://github.com/reactiveui/ReactiveUI.SourceGenerators) builds. [Dock license](third-party-licenses/Dock.txt), [ReactiveUI.SourceGenerators license](third-party-licenses/ReactiveUI.SourceGenerators.txt)
- The Windows toast provider uses CommunityToolkit.WinUI.Notifications, System.Drawing.Common, Microsoft.Win32.SystemEvents, C#/WinRT, and the Windows SDK for .NET projection. [Community Toolkit license](third-party-licenses/CommunityToolkit.WinUI.Notifications-7.1.2.md), [System.Drawing license](third-party-licenses/System.Drawing.Common-10.0.10.txt), [System.Drawing notices](third-party-licenses/System.Drawing.Common-10.0.10-NOTICES.txt), [SystemEvents notices](third-party-licenses/Microsoft.Win32.SystemEvents-10.0.10-NOTICES.txt), [C#/WinRT license](third-party-licenses/CsWinRT.txt), [Windows SDK license](https://learn.microsoft.com/legal/windows-sdk/license)

## Distribution

B4U includes the wrapper source and the Windows x64 bridge. The Windows runtime script restores two OpenSSL DLLs. Building the bridge locally also requires the vendor SDK. Keep this file and the third-party-licenses directory together when redistributing the application. The Windows ZIP includes them alongside LICENSE.
