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

## 3. Desktop polish in reviewable passes

1. **Filters.** Users, Workspaces, Bookmarks, History and Command Log now share the tool-filter and filter-totals styles in [Expander.axaml](../B4U/Styles/Controls/Expander.axaml). The content panel owns the inset because the expander template does not forward padding. Check expanded and collapsed states, long counts, refresh and keyboard focus. History still places two fixed-width fields side by side. Prioritize wrapping or overflow for narrow docks.
2. **Main window.** In the Users capture the ribbon passes behind connection text, while the path bar, tool rail and grid start at different horizontal positions. Try a quieter background behind connection details and align the path field with the content edge. Compare available grid rows before and after.
3. **Tool headers and details.** Compare Users, Workspaces and Pending side by side. Align toolbar heights, search fields, pagination and details margins with existing AppVar tokens. Keep status colors and editor surfaces intact. Extend the treatment only after reviewing the first three tools.

For each pass, capture the same synthetic workspace at normal and narrow dock widths, 100% and 150% scaling, in light, dark and high contrast. Check text clipping, tab order and visible focus. Save approved examples for future comparisons.

## Local baseline

The Windows wrapper passed 892 tests with the Functional category excluded. The Astro production build emitted 52 pages under the project base path. A static check resolved 3,172 local href, src and poster references after fixing the Blame image. These checks used the existing development environment. They do not exercise a fresh install, external downloads, live Perforce, or rendered layout.
