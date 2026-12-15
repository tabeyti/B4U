# Windows native distribution

## Inputs for Windows x64

The checked-in bridge was built from the seven C++ files listed in `native/build.ps1` with MSVC 19.52.37029 x64 on Visual Studio 2026 18.12.1. The isolated build uses the Perforce headers, SDK libraries including curl and SQLite support, and the x64 OpenSSL import libraries. It does not use an installed copy of vcpkg.

| Artifact | SHA-256 |
| --- | --- |
| Tracked perforce_native.dll | `289c63d5dcfaf4fc65a7870ee57901a8b0b14d39719dc6879b40ea46e91bb46b` |
| [Windows P4API 2025.2.3148719 SDK](https://ftp.perforce.com/perforce/r25.2/bin.ntx64/p4api_vs2022_static_openssl3.5.zip) | `cce2eac5244b5e4cde84e12d379602c97dd6a1c66053618fadaf1250a90cd977` |
| [Perforce 2025.2.3148719 source](https://ftp.perforce.com/perforce/r25.2/bin.tools/p4source.tgz) | `55c611726c75e1b7535a2b6a11239da7750a0d96e86ccdef51c05354daa2fc85` |
| [FireDaemon OpenSSL 3.5.10](https://download.firedaemon.com/FireDaemon-OpenSSL/openssl-3.5.10.zip) | `4526dede16e734b270873920ff5c49b3902bdc00c63dd8fb140e76d225553c98` |

The Perforce URLs can change contents. Stop on a checksum mismatch and review the new build and notices before updating pins. Preserve copies of the exact inputs for future rebuilds. Both x64 runtime DLLs had valid FireDaemon Technologies Limited signatures at review time.

## License review

The public SDK archive was downloaded directly. No separate acceptance step or additional license file was found in that archive. This review covers the observed public distribution and cannot establish terms of any private agreement.

The [P4API license](../../third-party-licenses/Perforce-P4API-2025.2.3148719.txt) in the matching source permits source and binary redistribution subject to retaining the copyright, conditions and disclaimer. The same terms appear in the [complete client notices](../../third-party-licenses/Perforce-P4API-2025.2.3148719-client-notices.txt). The NUL-delimited block containing `P4/P4API License` was identical in libclient.lib and libp4api.lib. Before whitespace normalization it measured 39,285 bytes with SHA-256 `da8bf4f701fedb0cf0490cd0353470190d7a51217e16584087a00dc1bad1db56`.

Keep [third-party notices](../../THIRD_PARTY_NOTICES.md) and the entire license directory in the ZIP. The package includes the matching zlib notice, [curl 8.23.0 notice](https://github.com/curl/curl/blob/curl-8_23_0/COPYING) and the OpenSSL archive license. [FireDaemon's distribution terms](https://kb.firedaemon.com/support/solutions/articles/4000121705-openssl-binary-distributions-for-microsoft-windows) refer to the OpenSSL license. Users supply the Perforce server, account, workspace and CLI.

## Verification

Run `.\scripts\windows-runtime.ps1` in a Windows checkout. Use `-ArchivePath` for an offline OpenSSL ZIP. Use `-VerifyOnly -Root <extracted-folder>` against the unpacked release. The verifier checks the bridge, runtime DLLs and pinned notices.

For the release build, run `.\native\rebuild-windows.ps1` with the C++ workload installed. Supply `-SdkArchive` and `-OpenSslArchive` for local archives. Inspect the result under `.scratch/native-build/<id>/native` with `dumpbin /exports` and `dumpbin /imports` before replacing the tracked copy. Full DLL hashes can differ between builds due to compiler metadata.

The migration preserved all 18 exports. The bridge now imports libcrypto-3-x64.dll, libssl-3-x64.dll and Windows IPHLPAPI.DLL. The SDK embeds a compile-time OpenSSL 3.5.9 string. Calling OpenSSL_version on the shipped library returned 3.5.10. The extracted build created and destroyed a pool. A live TLS server handshake remains a separate check.
