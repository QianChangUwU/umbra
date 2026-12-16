// Channel and command names shared with Umbra/src/WebUi/WebUiContracts.cs. Keep both in sync.

import { invoke, resourceUrl } from './lib/dalamud-webview/core';

export const Channels = {
  settingsTabs: 'settings.tabs',
  widgetEditor: 'widget.editor',
  toolbar: 'toolbar.widgets',
} as const;

export const formChannel = (formId: string) => `form.${formId}`;

export const Commands = {
  settingsOpenClassic: 'settings.openClassic',
  windowClose: 'window.close',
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
  faFont: () => resourceUrl('fa/font.otf'),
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
}

export interface ToolbarState {
  bars: ToolbarBar[];
  canPaste: boolean;
  /** Form with one page per aux bar (page id = bar id). */
  auxForm: string;
  text: ToolbarText;
}

export const moveWidget = (widget: string, location: string, index: number) =>
  invoke<boolean>(Commands.toolbarMove, { widget, location, index });
export const widgetAction = (widget: string, action: 'edit' | 'copy' | 'delete' | 'toggle') =>
  invoke<boolean>(Commands.toolbarWidget, { widget, action });
export const columnAction = (location: string, action: 'add' | 'paste' | 'clear') =>
  invoke<boolean>(Commands.toolbarColumn, { location, action });
export const barAction = (action: 'create' | 'delete' | 'profiles', bar?: string) =>
  invoke<unknown>(Commands.toolbarBar, { action, bar });
