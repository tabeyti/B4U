# Windows native distribution

## What is in the repository

The Windows x64 bridge in this revision was built from the seven C++ translation units listed in `native/build.ps1` using MSVC 19.52.37029 x64, Visual Studio 2026 18.12.1 and the two pinned Windows archives below. The build runs in an isolated directory. It uses P4API headers and libraries, including the SDK's curl and SQLite support libraries, and the OpenSSL x64 import libraries. It requires no vcpkg installation.

The bridge identifies P4API/NTX64/2025.2/2907753 and curl 8.16.0. The [Windows SDK](https://ftp.perforce.com/perforce/r25.2/bin.ntx64/p4api_vs2022_static_openssl1.1.1.zip) archive root is `p4api-2025.2.2907753-vs2022_static`. The matching Perforce source archive describes its LICENSE as covering the command line and API. The project carries that text and the bundled zlib notice in [third-party notices](../../THIRD_PARTY_NOTICES.md). The project MIT license applies to B4U-owned code. Users supply their own P4 CLI, server access, and credentials.

| Input | SHA-256 |
| --- | --- |
| Tracked bridge | `b410b68ad16758cb1ae1e063d3b816c2a5e3037769c706e595c0937afb9f8ec6` |
| Windows SDK archive | `9f0b409b3422055ff7234c85b0c214c0f7865590cece0f53b85da1a26e5ef39e` |
| [Source archive, FreeBSD 2026Q3 checksum](https://github.com/freebsd/freebsd-ports/blob/2026Q3/devel/p4/distinfo) | `c5c15a57612791ce833ae0e181d6234e85a8b175321e3b819d38f66e0c981803` |
| [FireDaemon OpenSSL 1.1.1w archive](https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-1.1.1w.zip) | `1870b15bf6749e65ffbbadf52cdff3ee0e9f02943550bf4395574bb432af3eb8` |

## Matching the client notices

The client license block in both `lib/libclient.lib` and `lib/libp4api.lib` is identical. In the pinned archive, locate the NUL-delimited string containing `P4/P4API License`. The original 35,296 bytes, excluding the NUL terminator, have SHA-256 `bcec43bc443fe575887ffda265743f310c326973937ab31e1d0eab63646d4020`. This matches the legal text in `client/clientlegal.cc` for OpenSSL below 3.0 and copyright year 2026. The [checked-in notice](../../third-party-licenses/Perforce-P4API-2025.2.2907753-client-notices.txt) normalizes whitespace at line ends and omits leading and trailing blank lines. Compare both libraries and the source text again when upgrading.

## Release checks

Run `.\scripts\windows-runtime.ps1` from a Windows checkout. It verifies the bridge and the Perforce, zlib, curl and OpenSSL notices, restores only missing x64 DLLs and checks their hashes. Supply `-ArchivePath` for an offline copy of the pinned OpenSSL ZIP. A mismatched installed DLL is left untouched.

Both Windows workflows run this step. The ZIP publisher checks the staged files again. To check an extracted ZIP, run the following from a trusted checkout.

```powershell
.\scripts\windows-runtime.ps1 -VerifyOnly -Root <extracted-folder>
```

Before changing a pin, independently identify the new artifact and compare its notices. Keep the copyright, conditions and disclaimer with redistributions. Verify the matching zlib, curl and OpenSSL notices too. Record the toolchain, SDK, source revision, dependency versions and build command for the replacement. Avoid using a moving download URL as proof of identity.

## Rebuild and compare

Run `.\native\rebuild-windows.ps1` on Windows with the MSVC C++ workload. Supply `-SdkArchive` and `-OpenSslArchive` to use local ZIPs. The script checks SHA-256 before extraction and writes the candidate under `.scratch/native-build/<id>/native`. Inspect the DLL before replacing the tracked copy. Use `dumpbin /exports` and `dumpbin /imports` from a developer prompt to compare exports and imported libraries.

Two builds in fresh directories produced the same 5,118,976-byte size and identical raw PE `.text` section (SHA-256 `5a8dfd7e82b11abbc0c083526f419062d5a6712917feb71d6cc544790bfb8bb7`). The full DLLs differed by 64 bytes in anonymous namespace identifiers and PE build metadata. Compare the full hash to the tracked artifact only. Compiler or SDK changes may also change the executable code.

All 18 historical export names remain. The release build omits debug information and the old absolute PDB path. The nine imported libraries include the same two OpenSSL runtime DLLs. The direct bcrypt.dll import present in earlier debug-symbol builds is absent. The bridge loaded and passed a pool creation and destruction check.

## Remaining checks

Confirm any separate SDK acquisition terms before distribution. The source license and client notices document the inputs used here. Historical builds have unknown toolchains and are excluded from the proposed public snapshot. Plan migration off legacy OpenSSL as a separate SDK and runtime update.
