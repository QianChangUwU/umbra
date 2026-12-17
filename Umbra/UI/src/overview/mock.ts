import type { DalamudRuntimeApi, DalamudWindowState } from '../lib/dalamud-webview/types';
import { FALLBACK_THEME_TOKENS, FALLBACK_WINDOW_STATE } from '../lib/dalamud-webview/core';

/** A transparent 1×1 image for resources the export did not include. */
const EMPTY = 'data:image/gif;base64,R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw==';

/**
 * Stands in for Soil's window.dalamud so the real views render outside the game: channels return the exported
 * snapshots, resources come from the exported data URIs, commands do nothing (popup.size resizes the frame).
 */
export function installMockRuntime(channels: Record<string, unknown>, resources: Record<string, string>, pad = { x: 0, y: 0 }) {
  const state: DalamudWindowState = { ...FALLBACK_WINDOW_STATE, isFocused: true };
  const noop = () => {};

  const runtime = {
    version: 1,
    CommandError: class extends Error {},
    window: {
      getSnapshot: () => state,
      subscribe: () => noop,
      setTopMost: noop, setPinned: noop, setClickthrough: noop, setOpacity: noop, setBackgroundBlur: noop,
      setShowTitleBar: noop, setShowBorder: noop, setResizable: noop, beginDrag: noop, beginResize: noop,
      openDevTools: noop, close: noop,
    },
    events: { listen: () => noop, once: () => noop, emit: noop },
    state: {},
    stream: {},
    theme: { getSnapshot: () => FALLBACK_THEME_TOKENS, subscribe: () => noop },
    resourceUrl: (path: string) => {
      const clean = String(path || '').replace(/^\/+/, '');
      return resources[clean] ?? resources[clean.split('?')[0]] ?? EMPTY;
    },
    channel: (name: string, options?: { initialValue?: unknown }) => ({
      transport: 'ipc' as const,
      getSnapshot: () => (name in channels ? channels[name] : options?.initialValue),
      subscribe: () => noop,
    }),
    invoke: async (command: string, payload?: { width?: number; height?: number }) => {
      if (command === 'popup.size' && payload?.width && payload?.height) {
        parent.postMessage({ umbraOverview: 'size', width: payload.width + pad.x, height: payload.height + pad.y }, '*');
      }
      return null;
    },
    refreshRegions: noop,
  };

  window.dalamud = runtime as unknown as DalamudRuntimeApi;
}
