import { OWN_PALETTE, overview } from './data';
import { installMockRuntime } from './mock';

/**
 * Runs before every other module of the overview (main.tsx imports it first): some modules read resource URLs
 * when they load (the Font Awesome @font-face in IconPicker), so the stand-in runtime has to exist by then.
 */
const params = new URLSearchParams(location.search);
export const view = params.get('view');
export const data = overview();

if (view && data) {
  const palette = params.get('palette') ?? data.current;
  const tokens = palette === OWN_PALETTE ? { '@theme': 'webui' } : (data.palettes[palette] ?? {});
  const sample = params.get('sample') ?? '';

  const themeId = params.get('theme') ?? data.webTheme ?? '';
  const webTheme = data.webThemes?.[themeId];

  const channels: Record<string, unknown> = {
    'umbra.theme': tokens,
    'umbra.webTheme': webTheme ? { id: themeId, css: webTheme.css } : { id: '', css: '' },
  };
  let pad = { x: 0, y: 0 };
  if (view === 'toolbar') Object.assign(channels, data.toolbar);
  if (view === 'settings') Object.assign(channels, data.settings);
  if (view === 'popup') {
    const content = data.popups[sample]?.channel as { pad?: { left: number; top: number; right: number; bottom: number } } | undefined;
    channels['popup.content'] = content;
    // The page reports the box; the frame also holds the shadow margin around it.
    if (content?.pad) pad = { x: content.pad.left + content.pad.right, y: content.pad.top + content.pad.bottom };
  }

  installMockRuntime(channels, data.resources ?? {}, pad);
}
