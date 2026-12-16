import { defineConfig } from 'astro/config';
import { unified } from '@astrojs/markdown-remark';
import path from 'node:path';

const base = process.env.ASTRO_BASE || undefined;
const site = process.env.ASTRO_SITE || undefined;
const basePath = base ? `${base.replace(/\/$/, '')}/` : '/';

function rewriteDocMarkdownLinks() {
  const docsRoot = path.resolve('src/content/docs');

  function visit(node, visitor) {
    if (!node || typeof node !== 'object') return;
    visitor(node);
    if (!Array.isArray(node.children)) return;
    for (const child of node.children) {
      visit(child, visitor);
    }
  }

  function normalizeDocsRoute(target) {
    let route = target.replace(/\\/g, '/').replace(/\.md$/i, '');
    route = route.replace(/(^|\/)README$/i, '');
    return route.replace(/^\/+/, '').replace(/\/+$/, '');
  }

  function rewriteMdUrl(url, filePath) {
    if (!url || /^(?:[a-z]+:|#)/i.test(url)) return url;

    const [target, hash = ''] = url.split('#');
    const hashSuffix = hash ? `#${hash}` : '';

    if (/\.(png|jpg|jpeg|gif|svg|mp4|webm)$/i.test(target)) {
      const publicPath = target.replace(/^(?:\.\.\/)*public\//, '');
      if (publicPath !== target) return `${basePath}${publicPath}${hashSuffix}`;

      const asset = target
        .replace(/^(\.\.\/)*images\//, '')
        .replace(/^images\//, '')
        .replace(/^\/+/, '');
      return `${basePath}docs-assets/${asset}${hashSuffix}`;
    }

    if (!target.toLowerCase().endsWith('.md')) return url;

    const sourceDir = path.dirname(filePath);
    const resolved = path.resolve(sourceDir, target);
    const relative = path.relative(docsRoot, resolved);
    if (relative.startsWith('..')) return url;

    const route = normalizeDocsRoute(relative);
    return `${basePath}docs/${route ? `${route}/` : ''}${hashSuffix}`;
  }

  return (tree, file) => {
    const filePath = file.history?.[0] ?? file.path;
    if (!filePath) return;

    visit(tree, (node) => {
      if ((node.type === 'link' || node.type === 'image') && typeof node.url === 'string') {
        node.url = rewriteMdUrl(node.url, filePath);
      }
    });
  };
}

function renderMermaidCodeBlocks() {
  function escapeHtml(value) {
    return value
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;');
  }

  function visitChildren(parent) {
    if (!parent || !Array.isArray(parent.children)) return;

    for (let index = 0; index < parent.children.length; index++) {
      const child = parent.children[index];
      if (child?.type === 'code' && child.lang === 'mermaid') {
        parent.children[index] = {
          type: 'html',
          value: `<pre class="mermaid" data-mermaid-diagram>${escapeHtml(child.value)}</pre>`,
        };
        continue;
      }

      visitChildren(child);
    }
  }

  return (tree) => {
    visitChildren(tree);
  };
}

export default defineConfig({
  base: basePath,
  site,
  output: 'static',
  markdown: {
    processor: unified({
      remarkPlugins: [rewriteDocMarkdownLinks, renderMermaidCodeBlocks],
    }),
  },
});
