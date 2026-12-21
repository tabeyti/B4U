# B4U Product Site

This is the Astro source for the static product site and documentation. The migrated documentation lives under `src/content/docs` and is rendered at `/docs/`.

## Local development

Use Node.js 24 to match GitHub Pages CI. From the repository root, run `npm.cmd ci --prefix docs` after dependency changes, then `.\scripts\serve-docs.ps1` to preview the site. Run `.\scripts\build-docs.ps1` for a static build.

The Markdown processor uses Remark plugins to rewrite documentation links and render Mermaid blocks. Mermaid loads only on pages containing diagrams. Check the diagrams and zoom controls on the shader pipeline page after upgrades.

The npm override for SVGO pins its CSS selector parser to `css-what` 8.1.0 because SVGO 4.1.0 requests the vulnerable 7.x series. Revisit this override when upgrading SVGO and run `npm audit` from this directory.

## Editing

The download panel reads the latest published GitHub release on page load. Publishing a full release with a tag such as `v0.1.0` updates the version label without a site rebuild. If the public API is unavailable or the tag has a different format, the panel keeps its platform and ZIP details alone.

The Windows button and SHA-256 link use the stable asset names `B4U-win-x64.zip` and `B4U-win-x64.zip.sha256` on the latest full GitHub release. Keep the `#download` anchor for existing links. Only promote a specific binary after verifying its checksum, notices, and anonymous download. Check media for private data before pushing changes because the Pages workflow deploys from main.

- Add or reorder carousel tools in `src/data/tools.ts`.
- Add or reorder highlight pills in `src/data/features.ts`.
- Update documentation Markdown in `src/content/docs`.
- Keep `src/content/docs` customer-facing. Repository architecture, development, design, and planning material belongs in [`../engineering`](../engineering/README.md).
- Keep documentation images and media in `public/docs-assets`.
- The desktop app opens the published docs in the user's browser at `https://tabeyti.github.io/B4U/docs/`; do not bundle `dist/` into routine app releases.
- Keep tool icons in `public/media/icons`.
- Keep screenshots and videos in `public/media/main`.
- Keep layered artwork in `design/`. Astro copies everything under `public/` into the deployed site.
- Shared layout lives in `src/layouts/SiteLayout.astro`.
- Reusable markup lives in `src/components`.

## GitHub Pages Notes

Astro needs the right `base` value when deployed to a GitHub Pages project URL such as:

```text
https://<user>.github.io/<repo>/
```

For those project pages, set:

```text
ASTRO_BASE=/<repo>
```

For user or organization pages such as:

```text
https://<user>.github.io/
```

do not set `ASTRO_BASE`.

The included workflow handles that distinction automatically for the normal GitHub Pages URL shape.
