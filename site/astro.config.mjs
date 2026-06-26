import { defineConfig } from 'astro/config';

const base = process.env.ASTRO_BASE || undefined;
const site = process.env.ASTRO_SITE || undefined;

export default defineConfig({
  base,
  site,
  output: 'static',
});
