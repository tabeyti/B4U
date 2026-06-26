# B4U Product Site

This is the Astro source for the static product site. The generated site can be hosted by GitHub Pages.

## Editing

- Add or reorder carousel tools in `src/data/tools.ts`.
- Add or reorder highlight pills in `src/data/features.ts`.
- Keep tool icons in `public/media/icons`.
- Keep screenshots and videos in `public/media/main`.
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
