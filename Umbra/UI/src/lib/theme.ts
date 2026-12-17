import { channel } from './dalamud-webview/core';

/**
 * The user's WebUI theme file (pluginConfigs/Umbra/WebUI/theme.css), pushed on "umbra.userTheme" when it is saved.
 * It goes into one <style> at the end of <head>, after the built-in styles. The toolbar's per-profile CSS is
 * rendered later in the page, so it still wins over this file.
 */
export function installUserTheme() {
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
 */
export function installTheme() {
  const root = document.documentElement.style;
  let applied = new Set<string>();

  const apply = (tokens: Record<string, string> | undefined) => {
    if (!tokens) return;
    const next = new Set<string>();
    for (const [name, value] of Object.entries(tokens)) {
      // "@theme" is the active theme's slug ("yorha-dark"): html[data-umbra-theme="yorha-dark"] for theme styles.
      if (name === '@theme') {
        document.documentElement.dataset.umbraTheme = value;
        continue;
      }
      root.setProperty(name, value);
      next.add(name);
    }
    for (const name of applied) if (!next.has(name)) root.removeProperty(name);
    applied = next;
  };

  const theme = channel<Record<string, string>>('umbra.theme');
  apply(theme.getSnapshot());
  theme.subscribe(value => apply(value));
}
