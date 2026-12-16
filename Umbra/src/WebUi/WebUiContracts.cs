namespace Umbra.WebUi;

/// <summary>
/// Channel and command names shared with the frontend (<c>Umbra/UI/src/bridge.ts</c>). Keep both in sync.
/// </summary>
internal static class WebUiContracts
{
    public const string ChannelSettingsTabs = "settings.tabs";

    public const string CommandSettingsOpenClassic = "settings.openClassic";
    public const string CommandWindowClose         = "window.close";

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
