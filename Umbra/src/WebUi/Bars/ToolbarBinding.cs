using System.Text.Json;
using Umbra.AuxBar;
using Umbra.Widgets;
using Umbra.Widgets.System;
using Umbra.Windows;
using Umbra.Windows.Library.ToolbarProfileManager;
using Umbra.Windows.Library.WidgetBrowser;

namespace Umbra.WebUi.Toolbar;

/// <summary>
/// Publishes the toolbar layout (channel <c>toolbar.widgets</c>) and handles the page's edits: moving widgets
/// between columns and bars, adding, copying, deleting and toggling them, and creating or deleting aux bars.
/// Pushes only while the window is open and only when the layout actually changed.
/// </summary>
internal sealed class ToolbarBinding : IDisposable
{
    private static readonly (string Location, string Key)[] MainColumns = [
        ("Left", "Settings.WidgetsModule.LeftSide"),
        ("Center", "Settings.WidgetsModule.Center"),
        ("Right", "Settings.WidgetsModule.RightSide"),
    ];

    private readonly IUmbraWebWindow _window;
    private readonly string          _auxForm;
    private readonly string          _profilesForm;
    private readonly WidgetManager   _widgets = Framework.Service<WidgetManager>();
    private readonly AuxBarManager   _auxBars = Framework.Service<AuxBarManager>();

    private bool   _dirty = true;
    private string _lastJson = "";
    private long   _nextPoll;

    public ToolbarBinding(IUmbraWebWindow window, string auxForm, string profilesForm)
    {
        _window       = window;
        _auxForm      = auxForm;
        _profilesForm = profilesForm;

        _widgets.OnWidgetCreated   += OnWidgetEvent;
        _widgets.OnWidgetRemoved   += OnWidgetEvent;
        _widgets.OnWidgetRelocated += OnWidgetRelocated;
        _auxBars.AuxBarCreated     += OnAuxBarEvent;
        _auxBars.AuxBarDeleted     += OnAuxBarEvent;
        Framework.DalamudFramework.Update += OnUpdate;

        window.OnCommand(WebUiContracts.CommandToolbarMove,   Move);
        window.OnCommand(WebUiContracts.CommandToolbarWidget, WidgetAction);
        window.OnCommand(WebUiContracts.CommandToolbarColumn, ColumnAction);
        window.OnCommand(WebUiContracts.CommandToolbarBar,    BarAction);
    }

    public void Dispose()
    {
        Framework.DalamudFramework.Update -= OnUpdate;
        _widgets.OnWidgetCreated   -= OnWidgetEvent;
        _widgets.OnWidgetRemoved   -= OnWidgetEvent;
        _widgets.OnWidgetRelocated -= OnWidgetRelocated;
        _auxBars.AuxBarCreated     -= OnAuxBarEvent;
        _auxBars.AuxBarDeleted     -= OnAuxBarEvent;
    }

    private void OnWidgetEvent(ToolbarWidget _) => _dirty = true;
    private void OnWidgetRelocated(ToolbarWidget _, string __) => _dirty = true;
    private void OnAuxBarEvent(AuxBarConfig? _) => _dirty = true;

    /// <summary>Publishes now, e.g. right before the window is shown.</summary>
    public void Flush()
    {
        _dirty = false;
        ToolbarState state = Build();
        string json = JsonSerializer.Serialize(state, WebUiJson.Default.ToolbarState);
        if (json == _lastJson) return;
        _lastJson = json;
        _window.SetState(WebUiContracts.ChannelToolbar, state, WebUiJson.Default.ToolbarState);
    }

    private void OnUpdate(IFramework _)
    {
        if (!_window.IsVisible) return;

        // Instance names, enabled states and the clipboard change without events; a cheap rebuild twice a
        // second catches them (nothing is sent when the result is the same).
        long now = Environment.TickCount64;
        if (!_dirty && now < _nextPoll) return;
        _nextPoll = now + 500;
        Flush();
    }

    // ------------------------------------------------------------------ build

    private ToolbarState Build()
    {
        List<ToolbarWidget> all = _widgets.GetWidgetInstances();

        List<ToolbarBar> bars = [
            new("main", I18N.Translate("Settings.WidgetsModule.MainToolbar"), true, false, false,
                MainColumns.Select(c => Column(all, c.Location, I18N.Translate(c.Key))).ToList()),
        ];

        foreach (AuxBarConfig aux in _auxBars.All) {
            bars.Add(new(aux.Id, aux.Name, aux.IsEnabled, true, aux.Id != "aux", [Column(all, aux.Id, aux.Name)]));
        }

        return new(bars, _widgets.CanCreateInstanceFromClipboard(), _auxForm, _profilesForm, _widgets.GetActiveProfileName(), Text());
    }

    private static ToolbarColumn Column(List<ToolbarWidget> all, string location, string name)
    {
        return new(location, name, all
            .Where(w => w.Location == location)
            .OrderBy(w => w.SortIndex)
            .Select(w => new ToolbarWidgetItem(
                w.Id,
                InstanceName(w),
                w.Info.Name,
                w.IsEnabled,
                w.HasConfigVariable("_Enabled"),
                w.Info.IsDeprecated ? w.Info.DeprecatedMessage ?? "" : null
            ))
            .ToList());
    }

    private static string InstanceName(ToolbarWidget widget)
    {
        try {
            return widget.GetInstanceName();
        } catch {
            return widget.Info.Name;
        }
    }

    private static ToolbarText Text() => new(
        I18N.Translate("Settings.WidgetsModule.DragWidgets"),
        I18N.Translate("Settings.WidgetsModule.AddWidget"),
        I18N.Translate("Settings.WidgetsModule.AddFromClipboard"),
        I18N.Translate("Delete"),
        I18N.Translate("ConfirmationDialog.DeleteAllWidgets.Message", "{0}"),
        I18N.Translate("Edit"),
        I18N.Translate("Copy"),
        I18N.Translate("Delete"),
        I18N.Translate("ConfirmationDialog.DeleteWidget.Message", "{0}"),
        I18N.Translate("Cancel"),
        I18N.Translate("Settings.WidgetsModule.CreateBar"),
        I18N.Translate("Settings.WidgetsModule.DeleteBar"),
        I18N.Translate("Settings.WidgetsModule.DeleteBarConfirmation.Message", "{0}"),
        I18N.Translate("Settings.WidgetsModule.ManageProfiles"),
        I18N.Translate("Settings.AddWidgetWindow.Title"),
        I18N.Translate("Settings.AddWidgetWindow.AddButton", "{0}"),
        I18N.Translate("Settings.AddWidgetWindow.AddButtonNone"),
        I18N.Translate("ToolbarProfilesWindow.Title")
    );

    // ------------------------------------------------------------------ commands

    /// <summary>Payload <c>{ widget, location, index }</c>: index among the target column without the moved widget.</summary>
    private object? Move(JsonElement p)
    {
        ToolbarWidget? widget = Find(p.GetProperty("widget").GetString());
        string location = p.GetProperty("location").GetString() ?? "";
        int    index    = p.GetProperty("index").GetInt32();

        if (widget is null || !IsLocation(location)) return false;

        List<ToolbarWidget> column = _widgets.GetWidgetInstances()
            .Where(w => w.Location == location && w != widget)
            .OrderBy(w => w.SortIndex)
            .ToList();

        column.Insert(Math.Clamp(index, 0, column.Count), widget);

        // Same as the classic drag and drop: set the location, renumber the target column; the widget manager
        // moves the node on its next tick and renumbers the column the widget left.
        widget.Location = location;
        for (var i = 0; i < column.Count; i++) {
            column[i].SortIndex = i;
            _widgets.SaveWidgetState(column[i].Id);
        }

        _widgets.SaveState();
        _dirty = true;
        return true;
    }

    /// <summary>Payload <c>{ widget, action }</c>: edit, copy, delete or toggle.</summary>
    private object? WidgetAction(JsonElement p)
    {
        ToolbarWidget? widget = Find(p.GetProperty("widget").GetString());
        if (widget is null) return false;

        switch (p.GetProperty("action").GetString()) {
            case "edit":
                if (!Framework.Service<WebUiService>().TryOpenWidgetEditor(widget, force: true)) widget.OpenSettingsWindow();
                return true;
            case "copy":
                _widgets.CreateCopyOfWidget(widget.Id);
                break;
            case "delete":
                _widgets.RemoveWidget(widget.Id);
                break;
            case "toggle" when widget.HasConfigVariable("_Enabled"):
                widget.SetConfigValue("_Enabled", !widget.GetConfigValue<bool>("_Enabled"));
                _widgets.SaveWidgetState(widget.Id);
                break;
            default:
                return false;
        }

        _dirty = true;
        return true;
    }

    /// <summary>
    /// Payload <c>{ location, action, widget? }</c>: add (the widget id chosen in the page's widget browser;
    /// without one the classic browser opens), paste or clear.
    /// </summary>
    private object? ColumnAction(JsonElement p)
    {
        string location = p.GetProperty("location").GetString() ?? "";
        if (!IsLocation(location)) return false;

        switch (p.GetProperty("action").GetString()) {
            case "add":
                if (p.TryGetProperty("widget", out JsonElement id) && id.GetString() is { } widgetId) {
                    if (_widgets.GetWidgetInfoList().All(wi => wi.Id != widgetId)) return false;
                    _widgets.CreateWidget(widgetId, location);
                    break;
                }

                Framework.Service<WindowManager>().Present("AddWidgetWindow", new WidgetBrowserWindow(), window => {
                    if (window.SelectedWidgetId is null) return;
                    if (_widgets.GetWidgetInfoList().All(wi => wi.Id != window.SelectedWidgetId)) return;
                    _widgets.CreateWidget(window.SelectedWidgetId, location);
                });
                return true;
            case "paste":
                if (!_widgets.CanCreateInstanceFromClipboard()) return false;
                _widgets.CreateInstanceFromClipboard(location);
                break;
            case "clear":
                foreach (var widget in _widgets.GetWidgetInstances().Where(w => w.Location == location).ToList()) {
                    _widgets.RemoveWidget(widget.Id);
                }
                break;
            default:
                return false;
        }

        _dirty = true;
        return true;
    }

    /// <summary>Payload <c>{ action, bar? }</c>: create, delete or profiles.</summary>
    private object? BarAction(JsonElement p)
    {
        string? bar = p.TryGetProperty("bar", out var b) ? b.GetString() : null;

        switch (p.GetProperty("action").GetString()) {
            case "create":
                return _auxBars.CreateBar().Id;
            case "delete" when bar is not null && bar != "aux" && _auxBars.All.Any(a => a.Id == bar):
                _auxBars.DeleteBar(bar, confirm: false); // The page asked for confirmation.
                _dirty = true;
                return true;
            case "profiles":
                Framework.Service<WindowManager>().Present<ToolbarProfileManagerWindow>("Toolbar", new());
                return true;
            default:
                return false;
        }
    }

    private ToolbarWidget? Find(string? id) => _widgets.GetWidgetInstances().FirstOrDefault(w => w.Id == id);

    private bool IsLocation(string location) =>
        MainColumns.Any(c => c.Location == location) || _auxBars.All.Any(a => a.Id == location);
}
