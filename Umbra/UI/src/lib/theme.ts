import { channel } from './dalamud-webview/core';

/**
 * The WebUI theme picked on the appearance page (built-in or a file in WebUI/themes), pushed on "umbra.webTheme" as
 * { id, css }. Its <style> sits after the color theme and before theme.css, so the color theme is the base, the
 * picked theme overrides it, and the user's theme.css overrides both. The id is also set as
 * html[data-umbra-web-theme="builtin:midnight-glass"] for rules that only apply to one theme.
 */
export function installWebTheme() {
  const style = document.createElement('style');
  style.id = 'umbra-web-theme';
  document.head.appendChild(style);

  const apply = (value: { id?: string; css?: string } | undefined) => {
    const css = value?.css ?? '';
    if (style.textContent !== css) style.textContent = css;
    const id = value?.id ?? '';
    if (id) document.documentElement.dataset.umbraWebTheme = id;
    else delete document.documentElement.dataset.umbraWebTheme;
  };

  const theme = channel<{ id?: string; css?: string }>('umbra.webTheme');
  apply(theme.getSnapshot());
  theme.subscribe(value => apply(value));
}

/**
 * The user's WebUI theme file (pluginConfigs/Umbra/WebUI/theme.css), pushed on "umbra.userTheme" when it is saved.
 * It goes into one <style> at the end of <head>, after the built-in styles. The toolbar's per-profile CSS is
 * rendered later in the page, so it still wins over this file.
 */
export function installUserTheme() {
  installWebTheme();

  const style = document.createElement('style');
  style.id = 'umbra-user-theme';
  document.head.appendChild(style);

  const apply = (value: { css?: string } | undefined) => {
    const css = value?.css ?? '';
    if (style.textContent !== css) style.textContent = css;
  };

  const theme = channel<{ css?: string }>('umbra.userTheme');
  apply(theme.getSnapshot());
  theme.subscribe(value => apply(value));
}

/**
 * Applies Umbra's active color theme: C# pushes every theme color as a CSS custom property
 * (--umbra-c-window-background, ...) on the "umbra.theme" channel, see src/WebUi/Internal/ThemeTokens.cs.
 * styles/umbra.css maps its own variables onto these, with Umbra's built-in theme as the fallback.
 *
 * The properties go into a `:root { }` rule in a <style> in <head>, not inline on <html>: an inline style would beat
 * every stylesheet, so the user's theme.css (installUserTheme, appended after this) could not override them (O-47).
 */
export function installTheme() {
  const style = document.createElement('style');
  style.id = 'umbra-color-theme';
  document.head.appendChild(style);

  const apply = (tokens: Record<string, string> | undefined) => {
    if (!tokens) return;
    const lines: string[] = [];
    for (const [name, value] of Object.entries(tokens)) {
      // "@theme" is the active theme's slug ("yorha-dark"): html[data-umbra-theme="yorha-dark"] for theme styles.
      if (name === '@theme') {
        document.documentElement.dataset.umbraTheme = value;
        continue;
      }
      if (name.startsWith('--')) lines.push(`${name}: ${value};`);
    }
    const css = lines.length > 0 ? `:root {\n  ${lines.join('\n  ')}\n}` : '';
    if (style.textContent !== css) style.textContent = css;
  };

  const theme = channel<Record<string, string>>('umbra.theme');
  apply(theme.getSnapshot());
  theme.subscribe(value => apply(value));
}
