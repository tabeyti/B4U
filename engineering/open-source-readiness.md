# Open-source readiness

Hold public visibility until the repository checks below are complete. A Windows download can follow the source launch. The existing MIT license, contribution guide, code of conduct, issue templates, Windows CI and manual release workflow give maintainers a starting point.

## 1. Before making the repository public

- [ ] **Review what becomes public.** Scan all branches and tags intended for publication with a history-aware secret scanner. Inspect local paths, sample configuration, logs, package contents and symbol archives. Rotate any exposed credentials before publication. A limited check of tracked text for common token and private key formats and a filename review of local history did not surface matches. This leaves historical contents and binary assets unchecked.
- [ ] **Approve the media.** [Users](../docs/public/media/main/users.png) displays an email address, server name and workspace. Review screenshots, videos, avatars and layered originals with the people concerned. Replace unapproved material with synthetic data and check older revisions too. The two Photoshop files in [design](../docs/design/) stay out of the site build but remain visible in a public clone.
- [ ] **Resolve native distribution.** [Windows CI and release setup](../.github/actions/windows-runtime/action.yml) requires the tracked native/perforce_native.dll and fetches OpenSSL runtime files. Record the bridge source revision, SDK version, build inputs, checksums and applicable permissions in [third-party notices](../THIRD_PARTY_NOTICES.md). If the binary cannot ship, build the bridge in both workflows before dropping it from the repository and review history before publication. Check the 29 local NuGet packages and their symbols for provenance, notices and rebuild instructions, especially patched Dock packages.
- [ ] **Provide private reporting.** Enable and verify a private vulnerability reporting channel, document it in SECURITY.md and give the code of conduct a monitored private contact. Test the reporting path from a contributor account.
- [ ] **Rehearse a clean clone.** On Windows x64 with an empty package cache, follow the [README](../README.md) through native setup, build, tests and first launch. Confirm the local feed supplies every patched dependency. Repeat the Linux instructions on a clean Linux or WSL environment and record which platforms have been validated. Existing Windows CI consumes a prebuilt bridge, so it cannot validate native compilation.

## 2. Before advertising a download

- [ ] Run the [release workflow](development/releasing.md) in draft mode. Check the ZIP, notices, SHA-256 and first launch on a clean Windows profile without a developer SDK. Compare onboarding with [Quick Start](../docs/src/content/docs/quick-start.md).
- [ ] [DownloadRelease.astro](../docs/src/components/DownloadRelease.astro) points to v0.0.0 and describes a signed access key. No local tags were present. Verify the key requirement against the packaged build and get author approval for any copy changes. Set the real version and verify the public ZIP, checksum and release notes from a signed-out browser before promoting the site.
- [ ] Build the site with ASTRO_BASE=/B4U. Check desktop and phone widths, keyboard focus, reduced motion, carousel controls and screenshot dialogs. Test the published links after deployment.

## 3. Desktop review

- [x] Share grid headers, row states, filter insets, empty list guidance and dialog spacing. Preserve semantic file and review colors.
- [x] Check the shell, Settings, Connection Manager and the primary tool tabs in a clean profile. Compare a populated Pending view against the empty one.
- [ ] Repeat the narrow and wide dock checks at 100% and 150% scaling in light, dark and high contrast. Check keyboard focus, long values, multi-selection, column resizing and both orientations of the Pending splitter.
- [ ] Check long text and validation messages in dialogs. Keep destructive actions distinct. Verify the Windows accessibility metadata for the masked password field.

## Local baseline

The Windows wrapper passed 896 tests with the Functional category excluded. The Astro production build emitted 52 pages under the project base path. Desktop checks covered wide dark mode, narrow Aquatic high contrast and populated views on a local Perforce connection, including compact light mode. The earlier site check resolved 3,172 local links and media references. These checks used an existing development environment. Fresh installation and external downloads still need verification.
