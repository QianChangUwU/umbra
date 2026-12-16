// Vendored from Dalamud-DailyRoutines/Dalamud.WebView packages/webview/src/core.ts @ b936e1309
// MIT License, Copyright (c) the Dalamud.WebView authors. See ./LICENSE.
// The package is not published to npm, so it is copied here unchanged.

import type {
  DalamudChannelApi,
  DalamudChannelOptions,
  DalamudRuntimeApi,
  DalamudThemeTokens,
  DalamudWindowApi,
  DalamudWindowState,
} from './types';

export const FALLBACK_WINDOW_STATE: DalamudWindowState = Object.freeze({
  isOpen: true,
  isVisible: true,
  isTopMost: false,
  isPinned: false,
  isClickthrough: false,
  opacity: 1.0,
  backgroundBlurFactor: null,
  showTitleBar: true,
  showBorder: true,
  allowResize: true,
  isFocused: false,
  isExternalViewport: false,
  isDevToolsOpen: false,
  isAudioMuted: false,
});

export const FALLBACK_THEME_TOKENS: DalamudThemeTokens = Object.freeze({
  colorScheme: 'dark',
  windowBg: 'rgba(15, 17, 23, 0.94)',
  childBg: 'rgba(20, 23, 31, 0.72)',
  text: '#f3f4f8',
  textMuted: '#9aa4b8',
  border: 'rgba(255, 255, 255, 0.14)',
  accent: '#4a85e6',
  accentHover: '#5e96f2',
  accentActive: '#3a72cf',
  header: 'rgba(56, 98, 170, 0.45)',
  frameBg: 'rgba(34, 40, 54, 0.72)',
  windowRounding: 8,
  frameRounding: 4,
  scale: 1,
  fontSize: 13,
});

export function getDalamud(): DalamudRuntimeApi | undefined {
  return typeof window !== 'undefined' ? window.dalamud : undefined;
}

export function getCurrentWindow(): DalamudWindowApi | undefined {
  return getDalamud()?.window;
}

export function getWindowSnapshot(): DalamudWindowState {
  const win = getCurrentWindow();
  return win ? win.getSnapshot() : FALLBACK_WINDOW_STATE;
}

export function getWindowVisibilitySnapshot(): boolean {
  const snap = getWindowSnapshot();
  return snap.isVisible ?? snap.isOpen;
}

export function getWindowFocusSnapshot(): boolean {
  return getWindowSnapshot().isFocused;
}

export function subscribeWindow(listener: () => void): () => void {
  const win = getCurrentWindow();
  return win ? win.subscribe(() => listener()) : () => {};
}

export function getThemeSnapshot(): DalamudThemeTokens {
  const runtime = getDalamud();
  return runtime?.theme ? runtime.theme.getSnapshot() : FALLBACK_THEME_TOKENS;
}

export function subscribeTheme(listener: () => void): () => void {
  const runtime = getDalamud();
  return runtime?.theme ? runtime.theme.subscribe(() => listener()) : () => {};
}

export function invoke<T = unknown>(command: string, payload?: unknown): Promise<T> {
  const runtime = getDalamud();
  if (!runtime) {
    return Promise.reject(new Error(`Dalamud runtime unavailable for command: ${command}`));
  }
  return runtime.invoke<T>(command, payload);
}

export function listen<T = unknown>(
  eventName: string,
  handler: (payload: T, eventName: string) => void,
): () => void {
  const runtime = getDalamud();
  return runtime?.events ? runtime.events.listen(eventName, handler) : () => {};
}

export function once<T = unknown>(
  eventName: string,
  handler: (payload: T, eventName: string) => void,
): () => void {
  const runtime = getDalamud();
  return runtime?.events ? runtime.events.once(eventName, handler) : () => {};
}

export function emit(eventName: string, payload?: unknown): void {
  getDalamud()?.events?.emit(eventName, payload);
}

export function channel<T = unknown>(
  name: string,
  options?: DalamudChannelOptions<T>,
): DalamudChannelApi<T> {
  const runtime = getDalamud();
  if (runtime?.channel) {
    return runtime.channel<T>(name, options);
  }
  const fallback = options?.initialValue;
  return Object.freeze({
    transport: options?.transport === 'stream' ? 'stream' : 'ipc',
    getSnapshot: () => fallback,
    subscribe: () => () => {},
  });
}

export function resourceUrl(path: string): string {
  const runtime = getDalamud();
  if (runtime?.resourceUrl) {
    return runtime.resourceUrl(path);
  }
  const clean = String(path || '').replace(/^\/+/, '');
  return `https://dalamud.local/res/${clean}`;
}

export type * from './types';
