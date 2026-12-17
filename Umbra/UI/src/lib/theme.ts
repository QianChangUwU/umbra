import { channel } from './dalamud-webview/core';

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
    const next = new Set(Object.keys(tokens));
    for (const name of applied) if (!next.has(name)) root.removeProperty(name);
    for (const [name, value] of Object.entries(tokens)) root.setProperty(name, value);
    applied = next;
  };

  const theme = channel<Record<string, string>>('umbra.theme');
  apply(theme.getSnapshot());
  theme.subscribe(value => apply(value));
}
