/** What Umbra writes into overview-data.js (WebUiThemeKit.cs). Channel name → the JSON the page would receive. */
export interface OverviewData {
  version: number;
  created: string;
  current: string;
  follow: boolean;
  palettes: Record<string, Record<string, string>>;
  /** WebUI themes: id ("builtin:paper-light", "user:mine") → name and CSS; webTheme is the picked one ("" = none). */
  webThemes?: Record<string, { name: string; css: string }>;
  webTheme?: string;
  toolbar: Record<string, unknown>;
  popups: Record<string, { title: string; channel: unknown }>;
  settings: Record<string, unknown>;
  resources: Record<string, string>;
}

declare global {
  interface Window {
    UMBRA_OVERVIEW?: OverviewData;
  }
}

export const overview = (): OverviewData | undefined => window.UMBRA_OVERVIEW;

/** "webui": the WebUI's own default colors (what "follow the color theme: off" shows). */
export const OWN_PALETTE = 'webui';

export interface FrameParams {
  view: 'toolbar' | 'popup' | 'settings';
  sample: string;
  palette: string;
  theme: string;
}

export function frameUrl(p: FrameParams): string {
  const q = new URLSearchParams({ view: p.view, sample: p.sample, palette: p.palette, theme: p.theme });
  const route = p.view === 'popup' ? 'popup' : p.view === 'toolbar' ? 'toolbar' : 'settings';
  return `${location.pathname.split('/').pop() || 'overview.html'}?${q}#/${route}`;
}
