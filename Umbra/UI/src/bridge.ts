// Channel and command names shared with Umbra/src/WebUi/WebUiContracts.cs. Keep both in sync.

import { invoke, resourceUrl } from './lib/dalamud-webview/core';

export const Channels = {
  settingsTabs: 'settings.tabs',
  widgetEditor: 'widget.editor',
  toolbar: 'toolbar.widgets',
  popup: 'popup.content',
  liveToolbar: 'toolbar.live',
  toolbarCss: 'toolbar.css',
  /** The user's theme file (pluginConfigs/Umbra/WebUI/theme.css) as { css }: every window. */
  userTheme: 'umbra.userTheme',
  /** Umbra's configured fonts (LiveFont[]): every window. */
  fonts: 'umbra.fonts',
  /** Settings: { folder, themeFile, overview } of the theme folder. */
  themeKit: 'theme.kit',
} as const;

export const formChannel = (formId: string) => `form.${formId}`;

export const Commands = {
  settingsOpenClassic: 'settings.openClassic',
  windowClose: 'window.close',
  scriptHelp: 'scriptHelp.get',
  clipboardSet: 'clipboard.set',
  popupSize: 'popup.size',
  popupClick: 'popup.click',
  popupContext: 'popup.context',
  popupValue: 'popup.value',
  popupBlank: 'popup.blank',
  toolbarInput: 'toolbar.live.input',
  toolbarRects: 'toolbar.live.rects',
  toolbarCssSet: 'toolbar.css.set',
  toolbarCssRefresh: 'toolbar.css.refresh',
  themeOpenFolder: 'theme.openFolder',
  /** Starts the overview export; the result arrives as the event of the same name: { ok, path | error }. */
  themeExport: 'theme.export',
  formSet: 'form.set',
  formReset: 'form.reset',
  formRefresh: 'form.refresh',
  formAction: 'form.action',
  toolbarMove: 'toolbar.move',
  toolbarWidget: 'toolbar.widget',
  toolbarColumn: 'toolbar.column',
  toolbarBar: 'toolbar.bar',
  widgetCopy: 'widget.copy',
  widgetPaste: 'widget.paste',
  widgetRefresh: 'widget.refresh',
  widgetOpenClassic: 'widget.openClassic',
} as const;

export interface WidgetEditorState {
  title: string;
  formId: string;
  /** The clipboard holds settings copied from a widget of the same kind. */
  canPaste: boolean;
}

export interface SettingsTab {
  id: string;
  name: string;
  /** The form shown for this tab. Absent while the tab only exists in the classic (ImGui) settings window. */
  form?: string;
  /** A view of its own instead of a form ("toolbar"). */
  view?: string;
}

export interface SettingsTabsState {
  version: string;
  /** A request from C# to show a tab; seq changes with every request. */
  focus?: { tab: string; seq: number };
  tabs: SettingsTab[];
}

export const openClassicSettings = (tabId: string) => invoke(Commands.settingsOpenClassic, { tabId });
export const closeWindow = () => invoke(Commands.windowClose);
export const setClipboard = (text: string) => invoke<boolean>(Commands.clipboardSet, { text });
export const getScriptHelp = () => invoke<ScriptHelp>(Commands.scriptHelp);
export const reportPopupSize = (seq: number, width: number, height: number) => invoke<boolean>(Commands.popupSize, { seq, width, height });
export const clickPopupItem = (seq: number, path: string) => invoke<boolean>(Commands.popupClick, { seq, path });
export const setPopupValue = (seq: number, path: string, value: number | boolean | string) =>
  invoke<boolean>(Commands.popupValue, { seq, path, value });
/** The empty content of a closed popup is on screen; the window may hide now (O-40). */
export const reportPopupBlank = (seq: number) => invoke<null>(Commands.popupBlank, { seq });
export const getPopupContext = (seq: number, path: string) => invoke<MenuContent | null>(Commands.popupContext, { seq, path });

/** A toolbar popup's content, see src/WebUi/Popups/PopupModel.cs. */
export interface PopupContent {
  seq: number;
  edge: 'top' | 'bottom' | 'floating';
  rounded: boolean;
  shadow: boolean;
  pad: { left: number; top: number; right: number; bottom: number };
  menu: MenuContent | null;
  gearsets?: GearsetContent | null;
  volume?: VolumeContent | null;
  weather?: WeatherContent | null;
  companion?: CompanionContent | null;
}

/** A game icon / FontAwesome / glyph / bitmap icon (as the icon picker), or a ULD texture part ("path:partsId:part"). */
export interface PopupIcon {
  kind: 'gameIcon' | 'faIcon' | 'glyph' | 'bitmapIcon' | 'uld';
  value: number;
  uld?: string;
}

/** The chocobo companion, see CompanionPopup.WebUi.cs. */
export interface CompanionContent {
  name: string;
  info: string | null;
  timeLeft: string;
  stances: CompanionButton[];
  foods: CompanionButton[] | null;
  actions: { path: string; label: string; disabled: boolean }[];
}

export interface CompanionButton {
  path: string;
  icon: number;
  tooltip: string;
  active: boolean;
  usable: boolean;
  count?: number | null;
}

/** The weather forecast, see WeatherWidgetPopup.WebUi.cs. */
export interface WeatherContent {
  icon: number;
  name: string;
  zone: string;
  /** "#rrggbb", dominant color of the current weather icon. */
  color: string;
  items: { icon: number; name: string; time: string }[];
}

/** The volume mixer, see VolumeWidgetPopup.WebUi.cs. */
export interface VolumeContent {
  presets: { id: string; icon: number; active: boolean }[];
  presetName: string | null;
  renameLabel: string;
  channels: VolumeChannel[];
  step: number;
  options: { id: string; label: string; description: string | null; value: boolean }[] | null;
}

export interface VolumeChannel {
  id: string;
  name: string;
  value: number;
  muted: boolean;
  muteIcon: number;
  bg: boolean;
  bgIcon: number;
  bgTooltip: string;
  separated: boolean;
}

export type Role = 'tank' | 'healer' | 'melee' | 'ranged' | 'caster' | 'crafter' | 'gatherer' | 'none';

/** The gearset switcher, see GearsetSwitcherPopup.WebUi.cs. */
export interface GearsetContent {
  header: GearsetHeader | null;
  role: Role | null;
  gradientBackground: boolean;
  gradientButtons: boolean;
  gradientType: 'TB' | 'BT' | 'LR' | 'RL';
  roleScrolling: boolean;
  buttonWidth: number;
  buttonHeight: number;
  columns: { groups: GearsetGroup[] }[];
}

export interface GearsetHeader {
  icon: PopupIcon | null;
  name: string;
  info: string;
  itemLevel: string;
  buttons: { path: string; icon: PopupIcon; tooltip: string; disabled: boolean }[];
}

export interface GearsetGroup {
  role: Role;
  title: string | null;
  maxVisible: number;
  items: GearsetButton[];
}

export interface GearsetButton {
  path: string;
  role: Role;
  icon: PopupIcon | null;
  name: string;
  level: string;
  itemLevel: string;
  active: boolean;
  capped: boolean;
  meister: boolean;
  xp: number | null;
}

export interface MenuContent {
  fontSize: number;
  spacing: number;
  desaturate: boolean;
  items: MenuEntry[];
}

export interface MenuEntry {
  kind: 'button' | 'separator' | 'header' | 'group';
  path: string;
  label?: string;
  altText?: string;
  icon?: PopupIcon;
  textColor?: string;
  altTextColor?: string;
  iconColor?: string;
  selected?: boolean;
  disabled?: boolean;
  items?: MenuEntry[];
}

export interface ScriptHelpEntry {
  name: string;
  description: string;
  /** Current value; placeholders only. */
  value?: string;
}

export interface ScriptHelp {
  title: string;
  tabPlaceholders: string;
  tabFunctions: string;
  tabExamples: string;
  placeholders: ScriptHelpEntry[];
  functions: ScriptHelpEntry[];
  examples: { title: string; description: string }[];
}
export const setFormValue = (form: string, field: string, value: unknown) =>
  invoke<boolean>(Commands.formSet, { form, field, value });
export const invokeFormAction = (form: string, field: string, action: string, text?: string) =>
  invoke<boolean>(Commands.formAction, { form, field, action, text });
export const refreshForm = (form: string) => invoke(Commands.formRefresh, { form });
export const resetFormValue = (form: string, field: string) => invoke<boolean>(Commands.formReset, { form, field });

export const widgetCommand = (command: (typeof Commands)[keyof typeof Commands]) => invoke(command);

/** Images and data served by Umbra's resource handlers (Umbra/src/WebUi/Internal). */
export const Resources = {
  icon: (id: number) => resourceUrl(`icon/${id}`),
  glyph: (codepoint: number) => resourceUrl(`glyph/${codepoint}`),
  bitmapIcon: (id: number) => resourceUrl(`bitmap/${id}`),
  /** "ui/uld/Character:13:2" → one part of a ULD texture. */
  uld: (spec: string) => {
    const [path, parts, part] = spec.split(':');
    return resourceUrl(`uld/${path.replace(/\//g, '~')}/${parts}/${part}`);
  },
  faFont: () => resourceUrl('fa/font.otf'),
  umbraFont: (id: number, version: number) => resourceUrl(`ufont/${id}?v=${version}`),
  data: (name: string) => resourceUrl(`data/${name}.json`),
};

// ---------------------------------------------------------------- toolbar widgets page

export interface ToolbarWidgetItem {
  id: string;
  name: string;
  type: string;
  enabled: boolean;
  canToggle: boolean;
  /** Deprecation message, if the widget type is deprecated. */
  deprecated?: string;
}

export interface ToolbarColumn {
  location: string;
  name: string;
  widgets: ToolbarWidgetItem[];
}

export interface ToolbarBar {
  id: string;
  name: string;
  enabled: boolean;
  aux: boolean;
  canDelete: boolean;
  columns: ToolbarColumn[];
}

export interface ToolbarText {
  hint: string;
  addWidget: string;
  paste: string;
  clearColumn: string;
  clearColumnConfirm: string;
  edit: string;
  copy: string;
  delete: string;
  deleteWidgetConfirm: string;
  cancel: string;
  createBar: string;
  deleteBar: string;
  deleteBarConfirm: string;
  manageProfiles: string;
  browserTitle: string;
  /** "Add {0}" */
  browserAdd: string;
  browserAddNone: string;
  profilesTitle: string;
}

export interface ToolbarState {
  bars: ToolbarBar[];
  canPaste: boolean;
  /** Form with one page per aux bar (page id = bar id). */
  auxForm: string;
  /** The toolbar profiles form, shown in a dialog. */
  profilesForm: string;
  activeProfile: string;
  text: ToolbarText;
}

export const moveWidget = (widget: string, location: string, index: number) =>
  invoke<boolean>(Commands.toolbarMove, { widget, location, index });
export const widgetAction = (widget: string, action: 'edit' | 'copy' | 'delete' | 'toggle') =>
  invoke<boolean>(Commands.toolbarWidget, { widget, action });
export const columnAction = (location: string, action: 'add' | 'paste' | 'clear', widget?: string) =>
  invoke<boolean>(Commands.toolbarColumn, { location, action, widget });
export const barAction = (action: 'create' | 'delete' | 'profiles', bar?: string) =>
  invoke<unknown>(Commands.toolbarBar, { action, bar });

// ---------------------------------------------------------------- live toolbar (P4), see Umbra/src/WebUi/Bars

/** The user's toolbar CSS (WebUi.Toolbar.Css); the settings window also gets the bars and widgets. */
export interface ToolbarCssState {
  css: string;
  bars?: CssTarget[] | null;
  widgets?: CssTarget[] | null;
  /** Settings window: the WebUI toolbar is on. */
  live?: boolean | null;
}

export interface CssTarget {
  id: string;
  /** Widget type id ("Clock"); absent for bars. */
  type?: string | null;
  name: string;
}

/** Stores the user's toolbar CSS; false when it is too long (64 KB). */
export const setToolbarCss = (css: string) => invoke<boolean>(Commands.toolbarCssSet, { css });

/** Asks for the CSS state again: the widget list may have changed since the settings window opened. */
export const refreshToolbarCss = () => invoke<null>(Commands.toolbarCssRefresh, {});

export interface LiveToolbar {
  scale: number;
  main?: LiveBar | null;
  fonts?: LiveFont[] | null;
  aux?: LiveAuxBar[] | null;
}

/** An aux bar; x/y are screen pixels from the aligned edge (or the center). */
export interface LiveAuxBar {
  id: string;
  classes: string;
  height: number;
  spacing: number;
  width: number;
  xAlign: 'Left' | 'Center' | 'Right';
  yAlign: 'Top' | 'Center' | 'Bottom';
  x: number;
  y: number;
  hidden: boolean;
  widgets: LiveWidget[];
}

/** One of Umbra's font slots (Una font id 0 default, 1 monospace, 3 emphasis). */
export interface LiveFont {
  id: number;
  family: string;
  file: boolean;
  sizeOffset: number;
  version: number;
}

export interface LiveBar {
  classes: string;
  height: number;
  spacing: number;
  marginLeft: number;
  marginRight: number;
  yOffset: number;
  opacity: number;
  hidden: boolean;
  left: LiveWidget[];
  center: LiveWidget[];
  right: LiveWidget[];
}

export interface LiveWidget {
  id: string;
  type: string;
  root: LiveNode;
}

/** One Una node; see LiveToolbarModel.cs for the short names. */
export interface LiveNode {
  c?: string;
  t?: LiveRun[];
  fs?: number;
  f?: number;
  tx?: [number, number];
  w?: number;
  h?: number;
  mw?: number;
  col?: string;
  out?: string;
  bg?: string;
  op?: number;
  gap?: number;
  pad?: [number, number, number, number];
  ic?: number;
  bmp?: number;
  uld?: string;
  ico?: string;
  iy?: number;
  pv?: number;
  rtl?: boolean;
  tip?: string;
  i?: boolean;
  d?: boolean;
  n?: LiveNode[];
  ix: number;
}

export interface LiveRun {
  s?: string;
  /** null = text, 'g' = game glyph, 'fa' = Font Awesome, 'b' = GFD icon. */
  k?: 'g' | 'fa' | 'b';
  b?: number;
  col?: string;
  out?: string;
}

export type LiveInput = 'OnClick' | 'OnRightClick' | 'OnMiddleClick' | 'OnMouseDown' | 'OnMouseUp' | 'OnMouseEnter' | 'OnMouseLeave' | 'OnDelayedMouseEnter';

export const sendToolbarInput = (id: string, path: number[], kind: LiveInput) => invoke<boolean>(Commands.toolbarInput, { id, path, kind });
/** Bars ("main" = main bar, else the aux bar id) and widgets, in page pixels; bars where they rest when shown. */
export const reportToolbarRects = (bars: Record<string, number[]>, widgets: Record<string, number[]>) =>
  invoke<boolean>(Commands.toolbarRects, { bars, widgets });
