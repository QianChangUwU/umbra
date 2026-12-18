namespace Umbra.WebUi;

/// <summary>
/// Channel and command names shared with the frontend (<c>Umbra/UI/src/bridge.ts</c>). Keep both in sync.
/// </summary>
internal static class WebUiContracts
{
    public const string ChannelSettingsTabs = "settings.tabs";

    /// <summary>Umbra's theme colors as CSS custom properties (name → value), see <c>Internal/ThemeTokens.cs</c>.</summary>
    public const string ChannelTheme = "umbra.theme";

    /// <summary>The user's WebUI theme file (pluginConfigs/Umbra/WebUI/theme.css) as { css }, to every window.</summary>
    public const string ChannelUserTheme = "umbra.userTheme";
    public const string ChannelWebTheme  = "umbra.webTheme";

    /// <summary>
    /// Umbra's configured fonts as CSS for every WebUI window (<see cref="Bars.LiveFont"/> list), so menus,
    /// settings and the toolbar all render with the same font as the classic windows.
    /// </summary>
    public const string ChannelFonts = "umbra.fonts";

    /// <summary>Settings window: the theme folder, { folder, themeFile, overview } (overview: last export or "").</summary>
    public const string ChannelThemeKit = "theme.kit";

    /// <summary>Settings window: opens the theme folder in Explorer.</summary>
    public const string CommandThemeOpenFolder = "theme.openFolder";

    /// <summary>Settings window: writes overview.html; returns { ok, path | error }.</summary>
    public const string CommandThemeExport = "theme.export";

    public const string CommandSettingsOpenClassic = "settings.openClassic";
    public const string CommandWindowClose         = "window.close";

    /// <summary>Script help data (placeholders with current values, functions, examples). Any window.</summary>
    public const string CommandScriptHelp = "scriptHelp.get";

    /// <summary>Puts text on the system clipboard through ImGui. Any window.</summary>
    public const string CommandClipboardSet = "clipboard.set";

    /// <summary>The open toolbar popup's content (a menu snapshot); the popup window shows it.</summary>
    public const string ChannelPopup = "popup.content";

    /// <summary>The page reports the measured size of the popup box: { seq, width, height }.</summary>
    public const string CommandPopupSize = "popup.size";

    /// <summary>A menu item was clicked: { seq, path }.</summary>
    public const string CommandPopupClick = "popup.click";

    /// <summary>Right click on a popup entry: { seq, path } → its context menu (a MenuContent) or null.</summary>
    public const string CommandPopupContext = "popup.context";

    /// <summary>A control in the popup changed (slider, checkbox, text): { seq, path, value }.</summary>
    public const string CommandPopupValue = "popup.value";

    /// <summary>Full <c>FormState</c> of form <paramref name="formId"/>.</summary>
    public static string FormChannel(string formId) => $"form.{formId}";

    /// <summary>Payload <c>{ form, field, value }</c>.</summary>
    public const string CommandFormSet = "form.set";

    /// <summary>Payload <c>{ form, field }</c>.</summary>
    public const string CommandFormReset = "form.reset";

    /// <summary>Payload <c>{ form }</c>: publish the form again (the page has not received it).</summary>
    public const string CommandFormRefresh = "form.refresh";

    /// <summary>Payload <c>{ form, field, action, text? }</c>: a button of an action field.</summary>
    public const string CommandFormAction = "form.action";

    /// <summary>State: <c>ToolbarState</c>, the "Toolbar widgets" settings page.</summary>
    public const string ChannelToolbar = "toolbar.widgets";

    /// <summary>The live toolbar (P4, views/LiveToolbarView.tsx): <see cref="Bars.LiveToolbar"/>.</summary>
    public const string ChannelLiveToolbar = "toolbar.live";

    /// <summary>The user's toolbar CSS: <see cref="Bars.ToolbarCssState"/>, to the toolbar and the settings window.</summary>
    public const string ChannelToolbarCss = "toolbar.css";

    /// <summary>Settings window: { css } stores the user's toolbar CSS (WebUi.Toolbar.Css).</summary>
    public const string CommandToolbarCssSet = "toolbar.css.set";

    /// <summary>Popup page: { seq } the empty content of a closed popup is painted (the window can hide).</summary>
    public const string CommandPopupBlank = "popup.blank";

    /// <summary>Settings window: sends <see cref="ChannelToolbarCss"/> again (widgets may have changed since it opened).</summary>
    public const string CommandToolbarCssRefresh = "toolbar.css.refresh";

    /// <summary>Live toolbar input: { id, path, kind } raises a Una node event on the widget's node.</summary>
    public const string CommandToolbarInput = "toolbar.live.input";

    /// <summary>Live toolbar layout: { bar, widgets } rectangles in page pixels, for popup anchoring.</summary>
    public const string CommandToolbarRects = "toolbar.live.rects";

    /// <summary>Payload <c>{ widget, location, index }</c>.</summary>
    public const string CommandToolbarMove = "toolbar.move";

    /// <summary>Payload <c>{ widget, action }</c>: edit, copy, delete, toggle.</summary>
    public const string CommandToolbarWidget = "toolbar.widget";

    /// <summary>Payload <c>{ location, action }</c>: add, paste, clear.</summary>
    public const string CommandToolbarColumn = "toolbar.column";

    /// <summary>Payload <c>{ action, bar? }</c>: create, delete, profiles.</summary>
    public const string CommandToolbarBar = "toolbar.bar";

    /// <summary><c>WidgetEditorState</c> of the widget instance editor.</summary>
    public const string ChannelWidgetEditor = "widget.editor";

    public const string CommandWidgetCopy        = "widget.copy";
    public const string CommandWidgetPaste       = "widget.paste";
    public const string CommandWidgetRefresh     = "widget.refresh";
    public const string CommandWidgetOpenClassic = "widget.openClassic";
}
