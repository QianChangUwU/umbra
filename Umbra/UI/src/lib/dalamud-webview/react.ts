// Vendored from Dalamud-DailyRoutines/Dalamud.WebView packages/webview/src/react.ts @ b936e1309
// MIT License, Copyright (c) the Dalamud.WebView authors. See ./LICENSE.
// The package is not published to npm, so it is copied here unchanged.

import { useEffect, useMemo, useRef, useSyncExternalStore } from 'react';
import {
  channel,
  getThemeSnapshot,
  getWindowFocusSnapshot,
  getWindowSnapshot,
  getWindowVisibilitySnapshot,
  subscribeTheme,
  subscribeWindow,
} from './core';
import type {
  DalamudChannelOptions,
  DalamudThemeTokens,
  DalamudWindowState,
} from './types';

export function useDalamudWindow(): DalamudWindowState {
  return useSyncExternalStore(subscribeWindow, getWindowSnapshot, getWindowSnapshot);
}

export function useDalamudWindowVisibility(): boolean {
  return useSyncExternalStore(
    subscribeWindow,
    getWindowVisibilitySnapshot,
    getWindowVisibilitySnapshot,
  );
}

export function useDalamudWindowFocus(): boolean {
  return useSyncExternalStore(subscribeWindow, getWindowFocusSnapshot, getWindowFocusSnapshot);
}

export function useDalamudTheme(): DalamudThemeTokens {
  return useSyncExternalStore(subscribeTheme, getThemeSnapshot, getThemeSnapshot);
}

export function useDalamudChannel<T = unknown>(
  name: string,
  options?: DalamudChannelOptions<T>,
): T | undefined {
  const optsRef = useRef(options);
  optsRef.current = options;

  const handle = useMemo(
    () => channel<T>(name, optsRef.current),
    [name, options?.transport],
  );

  return useSyncExternalStore(
    (onStoreChange) => handle.subscribe(() => onStoreChange()),
    handle.getSnapshot,
    handle.getSnapshot,
  );
}

export function useDalamudEvent<T = unknown>(
  eventName: string,
  handler: (payload: T, eventName: string) => void,
): void {
  const handlerRef = useRef(handler);
  handlerRef.current = handler;

  useEffect(() => {
    const runtime = typeof window !== 'undefined' ? window.dalamud : undefined;
    if (!runtime?.events) return;
    return runtime.events.listen<T>(eventName, (payload, name) => {
      handlerRef.current(payload, name);
    });
  }, [eventName]);
}
