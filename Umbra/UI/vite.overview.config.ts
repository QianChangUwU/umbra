import { defineConfig, type Plugin } from 'vite';
import react from '@vitejs/plugin-react';

/**
 * The overview page (overview.html): one self-contained file, because users open it from disk (file://), where a
 * module script or a stylesheet next to it would be blocked. Built after the main build into the same UIRoot;
 * Umbra copies it into the user's theme folder (WebUiThemeKit.cs).
 */
function inlineIntoHtml(): Plugin {
  return {
    name: 'umbra-inline-overview',
    enforce: 'post',
    generateBundle(_, bundle) {
      const html = Object.values(bundle).find(f => f.type === 'asset' && f.fileName === 'overview.html');
      if (!html || html.type !== 'asset') return;
      let page = String(html.source);

      for (const [name, file] of Object.entries(bundle)) {
        if (file.type === 'chunk' && file.isEntry) {
          const tag = new RegExp(`<script type="module" crossorigin src="[^"]*${file.fileName.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}"></script>`);
          // A function replacement: the code contains "$" sequences that a string replacement would expand.
          page = page.replace(tag, () => `<script type="module">${file.code.replace(/<\/script/gi, '<\\/script')}</script>`);
          delete bundle[name];
        } else if (file.type === 'asset' && file.fileName.endsWith('.css')) {
          const tag = new RegExp(`<link rel="stylesheet" crossorigin href="[^"]*${file.fileName.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}">`);
          page = page.replace(tag, () => `<style>${String(file.source)}</style>`);
          delete bundle[name];
        }
      }

      html.source = page;
    },
  };
}

export default defineConfig({
  base: './',
  plugins: [react(), inlineIntoHtml()],
  publicDir: false,
  build: {
    outDir: '../UIRoot',
    emptyOutDir: false,
    target: 'chrome120',
    sourcemap: false,
    cssCodeSplit: false,
    assetsInlineLimit: 100_000_000,
    modulePreload: false,
    rollupOptions: {
      input: 'overview.html',
      output: { inlineDynamicImports: true },
    },
  },
});
