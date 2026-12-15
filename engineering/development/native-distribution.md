# Windows native distribution

## What is in the repository

The Windows x64 build uses the checked-in `native/perforce_native.dll`. The repository also contains the C++ wrapper sources. Commit [e8dbd24](https://github.com/tabeyti/B4U/commit/e8dbd24ff30ce6539073cb9f2198f31413f4f724) last changed both the DLL and wrapper sources. This records the checked-in snapshot. It does not prove which compiler, flags, or dependency tree produced that binary.

The bridge identifies P4API/NTX64/2025.2/2907753 and curl 8.16.0. The [Windows SDK](https://ftp.perforce.com/perforce/r25.2/bin.ntx64/p4api_vs2022_static_openssl1.1.1.zip) archive root is `p4api-2025.2.2907753-vs2022_static`. The matching Perforce source archive describes its LICENSE as covering the command line and API. The project carries that text and the bundled zlib notice in [third-party notices](../../THIRD_PARTY_NOTICES.md). The project MIT license applies to B4U-owned code. Users supply their own P4 CLI, server access, and credentials.

| Input | SHA-256 |
| --- | --- |
| Tracked bridge | `7fc5dbc9372beb0eedc831c3d8885ddc1f5f81788b1caa035f4f8c98ba015776` |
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

## Remaining checks

- Rebuild from an isolated toolchain and compare the dependencies and exports. The existing developer setup requests a static vcpkg triplet and expects legacy OpenSSL runtime DLLs. A stock current checkout may not supply these files.
- Confirm the acquisition terms for the prebuilt SDK and the provenance of all linked libraries before public distribution. The source license and matching version are evidence, not a full clearance of the historical DLLs. Review older bridge revisions before making the Git history public.
- Plan migration off the legacy OpenSSL line. Do not swap major versions of the runtime in isolation.
