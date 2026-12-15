# Open-source readiness

**Keep the original repository private.** Its Git author metadata contains a personal address, and earlier snapshots contain private media. Publish only a reviewed snapshot with a new root commit. Changing the visibility of the original would expose the old history and assets.

## 1. Before making the repository public

- [x] **Scan private text history.** Gitleaks 8.30.1 reported 144 generic-key matches. Review identified 125 XAML resources, 18 palette identifiers and one keyboard gesture. Repeat against the final candidate.
- [x] **Review public media.** Replaced the Users capture with a [synthetic example](../docs/public/media/main/users-demo.svg) and removed a personal profile path from the external probe. OCR covered 26 remaining PNGs and one frame per second from seven silent videos. Author and demo connection details are intentional. OCR can miss small text or brief frames. Keep layered design files and earlier snapshots private.
- [x] **Replace the historical bridge.** The [native distribution record](development/native-distribution.md) documents the replacement, verified SDK, runtime, import and export comparison, and release hashes. The rebuild uses pinned archives without local vcpkg dependencies.
- [x] **Audit the local feed.** Retained 13 required NuGet packages. All matched the SHA-512 values in the empty-cache restore. Removed obsolete packages and symbol archives from tracking. Included [source patches, provenance and hashes](development/compatibility-packages.md).
- [x] **Review public distribution inputs.** The OpenSSL 3.5.10 migration and public SDK checks are recorded in [native distribution](development/native-distribution.md). The application notice inventory covers 117 resolved packages including build dependencies. The Windows notification provider has separate notices. Review any private agreements separately.
- [ ] **Check the publication target.** Verify one root commit, a GitHub noreply author and committer, no legacy tags, remote history, PSDs, local profile paths or private captures. Keep future commits on that public line. Check links using the chosen repository name before publishing.
- [ ] **Provide a private contact.** Confirm a monitored channel for [security](../SECURITY.md) and [conduct reports](../CODE_OF_CONDUCT.md). Enable [private vulnerability reporting](https://docs.github.com/en/code-security/security-advisories/working-with-repository-security-advisories/configuring-private-vulnerability-reporting-for-a-repository) when available.
- [ ] **Check Linux separately.** Windows is the packaged desktop target.

## 2. Before promoting a download

- [ ] Prepare a new [draft release](development/releasing.md) from the public source revision. Verify the extracted ZIP and notices with the replacement bridge. Check onboarding on a machine without the developer SDK.
- [x] **Rehearse locally.** The 0.1.0 candidate ZIP matched its checksum, contained the complete client notices, passed the native runtime verifier, omitted loose PDBs and launched with an isolated profile. Settings opened and closed without an access key.
- [x] **Prepare the product page.** The primary Windows ZIP and checksum links follow the latest full release. The site also links to the source build, contribution guide and license. It no longer hardcodes a version or requires an access key. Desktop and phone previews were checked at the /B4U/ base path.
- [ ] **Verify signed-out access.** Check the deployed site, repository, release notes, ZIP and checksum after publication.

## 3. Desktop review

- [x] Share grid headers, row states, filter insets, empty list guidance and dialog spacing. Preserve semantic file and review colors.
- [x] Check the shell, Settings, Connection Manager and the primary tool tabs in a clean profile. Compare a populated Pending view against the empty one.
- [ ] Repeat the narrow and wide dock checks at 100% and 150% scaling in light, dark and high contrast. Check keyboard focus, long values, multi-selection, column resizing and both orientations of the Pending splitter.
- [ ] Check long text and validation messages in dialogs. Keep destructive actions distinct. Verify the Windows accessibility metadata for the masked password field.

## Local baseline

The Windows wrapper previously passed 896 tests with the Functional category excluded. The Astro production build emitted 52 pages under the project base path. Desktop checks covered wide dark mode, narrow Aquatic high contrast and populated views on a local Perforce connection, including compact light mode. The site check resolved 3,160 local links, anchors and media references. The runtime verifier rejected a modified client notice in a test copy. The new Windows Release build used a clean source export and empty user package cache. Fresh installation and signed-out access still need verification.
