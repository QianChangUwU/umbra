import { channel, resourceUrl } from './dalamud-webview/core';

/** One of Umbra's font slots (Una font id: 0 default, 1 monospace, 3 emphasis). Mirrors LiveFont in bridge.ts. */
export interface UmbraFont {
  id: number;
  family: string;
  file: boolean;
  sizeOffset: number;
  version: number;
}

function escapeFamily(family: string): string {
  return family.replace(/["\\]/g, '\\$&');
}

/**
 * Applies Umbra's configured fonts to every WebUI page (the toolbar has its own copy of the same data). The C# side
 * pushes them on "umbra.fonts" whenever a font setting changes, see WebUiWindow.PushFonts.
 *
 * Provides --una-font-<id> / --una-fso-<id> for the font slots and points --umbra-font at the default slot so
 * menus, popups and settings render with the user's chosen font instead of the hardcoded fallback.
 */
export function installFonts() {
  const style = document.createElement('style');
  style.id = 'umbra-fonts';
  document.head.appendChild(style);

  const apply = (fonts: UmbraFont[] | undefined) => {
    if (!fonts?.length) return;

    const faces = fonts
      .filter(f => f.file)
      .map(f => `@font-face { font-family: "UmbraUna${f.id}"; src: url("${resourceUrl(`ufont/${f.id}?v=${f.version}`)}"); font-display: block; }`)
      .join('\n');

    const vars = fonts
      .map(f => {
        const family = `"${escapeFamily(f.family)}"`;
        const value = f.file ? `"UmbraUna${f.id}", ${family}, "Microsoft YaHei UI", sans-serif` : `${family}, "Microsoft YaHei UI", sans-serif`;
        return `--una-font-${f.id}: ${value}; --una-fso-${f.id}: ${f.sizeOffset || 0}px;`;
      })
      .join(' ');

    const defaultFont = fonts.find(f => f.id === 0);
    const umbraFont = defaultFont
      ? `${defaultFont.file ? `"UmbraUna0", ` : ''}"${escapeFamily(defaultFont.family)}", "Microsoft YaHei UI", "Segoe UI", sans-serif`
      : 'var(--una-font-0, "Microsoft YaHei UI", "Segoe UI", sans-serif)';

    const css = `${faces}\n:root { ${vars} --umbra-font: ${umbraFont}; }`;
    if (style.textContent !== css) style.textContent = css;
  };

  const fonts = channel<UmbraFont[]>('umbra.fonts');
  apply(fonts.getSnapshot());
  fonts.subscribe(value => apply(value));
}
