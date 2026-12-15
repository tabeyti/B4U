# Open-source readiness

**Keep the repository private until the remaining disclosure and distribution checks are resolved.** The repository, earlier commits, release assets and Pages site are separate public surfaces.

## 1. Before making the repository public

- [x] **Scan text history.** Gitleaks 8.30.1 scanned 539 commits across local refs with redaction enabled. All 144 generic-key matches were XAML resources (125), palette identifiers (18) or a keyboard gesture (1). The remote main branch and v0.0.0 tag pointed to the same commit at review time. Repeat the scan just before publication.
- [ ] **Review binary history.** Three historical bridge blobs identify P4API 2025.2/2907753. All contain local path references. Local paths also appear in DLLs in 23 vendored packages. Check the 29 NuGet and 22 symbol packages for provenance, licenses, path disclosure and rebuild instructions. A text scan cannot clear binary content.
- [ ] **Approve public media.** [Users](../docs/public/media/main/users.png) shows an email address, server and workspace. Review screenshots, recordings, avatars, [layered originals](../docs/design/) and prior revisions. Use synthetic replacements for unapproved material. Pushing site changes to main can trigger deployment.
- [x] **Match the Windows SDK and notices.** The [native distribution record](development/native-distribution.md) includes source and SDK checksums. Both SDK libraries contain the same client notices as the matching source. CI verifies the pinned bridge, OpenSSL runtime and notices. Windows ZIP creation verifies the staged payload again.
- [ ] **Confirm native distribution scope.** Confirm the historical build inputs, linked components and rights to redistribute the binary, including any separate acquisition terms. Resolve the legacy OpenSSL dependency. If the bridge cannot be distributed, build it from source in CI and address binary history and release assets before going public.
- [ ] **Provide a private contact.** Confirm a monitored address for [security reports](../SECURITY.md) and [conduct reports](../CODE_OF_CONDUCT.md). Enable [private vulnerability reporting](https://docs.github.com/en/code-security/security-advisories/working-with-repository-security-advisories/configuring-private-vulnerability-reporting-for-a-repository) when GitHub makes it available on the public repository. Verify the form from a contributor account.
- [ ] **Repeat clean builds.** A fresh Windows clone restored the pinned DLLs. A cold NuGet restore exhausted local disk space. The same clone restored the solution using the existing package cache and produced a working release ZIP with the candidate packaging changes. Repeat with an empty cache and sufficient disk space. Check Linux separately.

## 2. Before promoting a download

- [x] **Inspect the earlier release.** The private v0.0.0 ZIP matched its checksum and contained the bridge and primary notices. It predates the latest desktop changes, contains loose symbols and lacks the full client notices. Changing the latest release does not hide older assets.
- [ ] **Review or retire old assets.** Decide what to do with v0.0.0 before changing visibility. Prepare a new [draft release](development/releasing.md), verify the extracted files and check onboarding on a machine without the developer SDK.
- [x] **Rehearse locally.** The new ZIP matched its checksum, contained the complete client notices, passed the native runtime verifier, omitted loose PDBs and launched with an isolated profile. Settings opened and closed without an access key.
- [x] **Prepare the product page.** The site links to the source build, contribution guide, license and releases index. It no longer hardcodes a version or requires an access key. Desktop and phone previews were checked at the /B4U/ base path.
- [ ] **Verify signed-out access.** Check the deployed site, repository, release notes, ZIP and checksum after publication.

## 3. Desktop review

- [x] Share grid headers, row states, filter insets, empty list guidance and dialog spacing. Preserve semantic file and review colors.
- [x] Check the shell, Settings, Connection Manager and the primary tool tabs in a clean profile. Compare a populated Pending view against the empty one.
- [ ] Repeat the narrow and wide dock checks at 100% and 150% scaling in light, dark and high contrast. Check keyboard focus, long values, multi-selection, column resizing and both orientations of the Pending splitter.
- [ ] Check long text and validation messages in dialogs. Keep destructive actions distinct. Verify the Windows accessibility metadata for the masked password field.

## Local baseline

The Windows wrapper passed 896 tests with the Functional category excluded. The Astro production build emitted 52 pages under the project base path. Desktop checks covered wide dark mode, narrow Aquatic high contrast and populated views on a local Perforce connection, including compact light mode. The site check resolved 3,160 local links, anchors and media references. The runtime verifier rejected a modified client notice in a test copy. These checks used an existing development environment. Fresh installation and signed-out access still need verification.
