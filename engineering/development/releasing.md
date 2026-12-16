# Releasing B4U

Read the [native provenance and verification guide](native-distribution.md) before packaging Windows builds. Use a fresh output folder. The ZIP omits loose PDB files. Verify the extracted DLLs and notices before publishing a draft.

CI builds the Windows solution and runs the non-functional tests against the same build output. The release workflow uses the same native dependency setup, then publishes a self-contained Windows x64 ZIP and SHA-256 checksum.

The ZIP contains the single-file B4U executable, native Perforce dependencies, and a separate Windows notification provider under `Platform/Windows`. This layout lets B4U load the provider dynamically when the app runs on Windows.

Keep the release assets named `B4U-win-x64.zip` and `B4U-win-x64.zip.sha256`. The product page follows GitHub’s latest full release automatically. Drafts and prereleases do not provide a public latest download. Verify both links signed out before promoting the site.

## Rehearse or Draft a Release

From a branch available on GitHub, use the release script with an authenticated GitHub CLI account.

```powershell
.\scripts\release.ps1 -Version 1.0.0 -Ref main -PackageOnly
.\scripts\release.ps1 -Version 1.0.0 -Ref main
```

`-PackageOnly` uploads the ZIP and checksum as workflow artifacts. The second command creates a draft GitHub release. Use `gh run list --workflow release.yml` to find the run and `gh run view <run-id>` to check its result.

For a local rehearsal, run the following command with the native dependencies in place.

```powershell
.\scripts\publish.ps1 -ReleaseVersion 1.0.0 -ArtifactsPath .scratch/publish-build -SingleFile -Zip
```

Extract the ZIP and pass its executable to `.\scripts\verify-desktop.ps1 -AppPath <path-to-B4U.exe> -Capture` from Windows PowerShell.

## Before Public Distribution

- Review the source snapshot and the history that will become public for credentials, private notes, local data, and redistributable assets. The source license is in [LICENSE](../../LICENSE).
- Review the exact binary inputs and include their required license and attribution files. The packaging script includes B4U's license and the repository notice summary. See [Third-Party Notices](../../THIRD_PARTY_NOTICES.md).
- Download the candidate archive, verify the checksum, and run the desktop smoke test on the extracted executable. Check the draft release before publishing.
