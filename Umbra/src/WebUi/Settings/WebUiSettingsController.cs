using System.Threading.Tasks;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Umbra.AuxBar;
using Umbra.WebUi.Bars;
using Umbra.WebUi.Forms;
using Umbra.WebUi.Toolbar;
using Umbra.Widgets.System;
using Umbra.Windows;
using Umbra.Windows.Settings;
using Umbra.Windows.Settings.Modules;

namespace Umbra.WebUi.Settings;

/// <summary>
/// Drives the WebUI settings window. Tabs that are not migrated yet (and settings modules registered
/// by other plugins) are offered through the classic settings window.
/// </summary>
internal sealed class WebUiSettingsController(IWebUiHost host) : IDisposable
{
    /// <summary>Classic settings modules that have a WebUI replacement, and the form that replaces each.</summary>
    private static readonly Dictionary<Type, Func<IFormSource>> MigratedModules = new() {
        [typeof(SettingsWindowCvarModule)]           = () => new CvarFormSource(),
        [typeof(SettingsWindowMarkerSettingsModule)] = () => new MarkerFormSource(),
        [typeof(SettingsWindowAppearanceModule)]     = () => new AppearanceFormSource(),
        [typeof(SettingsWindowPluginsModule)]        = () => new PluginsFormSource(),
        [typeof(SettingsWindowConfigProfilesModule)] = () => new ConfigProfilesFormSource(),
    };

    private readonly Dictionary<Type, FormBinding> _forms = [];

    private ToolbarBinding? _toolbar;

    private IUmbraWebWindow?            _window;
    private List<SettingsWindowModule>? _modules;
    private int              _focusSeq;

    /// <param name="tab">Optional tab to show: a module id, a 1-based index, or part of the tab name.</param>
    public void Open(string? tab = null)
    {
        long t = System.Diagnostics.Stopwatch.GetTimestamp();
        List<string> parts = [];
        void Lap(string what)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            parts.Add($"{what} {(now - t) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.00}");
            t = now;
        }

        _window ??= CreateWindow();
        Lap("window");
        PublishTabs(tab);
        Lap("tabs");
        foreach (var (type, form) in _forms) {
            form.FlushIfChanged();
            Lap(type.Name.Replace("SettingsWindow", "").Replace("FormSource", "").Replace("Module", ""));
        }
        _toolbar?.Flush();
        Lap("toolbar");
        PushToolbarCss();
        Lap("css");
        _window.Show();
        Lap("show");
        LastOpenBreakdown = string.Join(", ", parts);
    }

    /// <summary>Development: what the last <see cref="Open"/> spent, step by step (ms), for the open message.</summary>
    internal static string LastOpenBreakdown { get; private set; } = "";

    /// <summary>WebUI-only tab after "Appearance": the toolbar's custom CSS (P4c).</summary>
    private const string ToolbarCssTabId = "toolbar-css";

    /// <summary>The CSS and the bars and widgets the editor offers selectors for.</summary>
    private string _lastOverview = "";

    private void PushThemeKit()
    {
        _window?.SetState(
            WebUiContracts.ChannelThemeKit,
            new Dictionary<string, string> {
                ["folder"]    = Theming.WebUiThemeKit.Folder,
                ["themeFile"] = Theming.WebUiThemeKit.ThemeFile,
                ["overview"]  = _lastOverview,
            },
            WebUiJson.Default.DictionaryStringString
        );
    }

    private void PushToolbarCss()
    {
        if (_window is null) return;
        PushThemeKit();
        _window.SetState(WebUiContracts.ChannelToolbarCss, BuildToolbarCss(), WebUiJson.Default.ToolbarCssState);
    }

    private static ToolbarCssState BuildToolbarCss()
    {
        List<CssTarget> bars = [new("main", null, I18N.Translate("Settings.WidgetsModule.MainToolbar"))];
        foreach (AuxBarConfig aux in Framework.Service<AuxBarManager>().All) bars.Add(new(aux.Id, null, aux.Name));

        List<CssTarget> widgets = Framework.Service<WidgetManager>().GetWidgetInstances()
            .Select(w => new CssTarget(w.Id, w.Info.Id, w.GetInstanceName()))
            .ToList();

        return new ToolbarCssState(WebUiService.ToolbarCss ?? "", bars, widgets, WebUiService.ToolbarEnabled);
    }

    /// <summary>
    /// Everything the settings page shows, as the channels it reads (tabs, every form, the toolbar layout), built
    /// by the same bindings against a window that only records. For the WebUI overview export.
    /// </summary>
    internal static Dictionary<string, JsonElement> CaptureForOverview()
    {
        var window = new Theming.RecordingWindow("settings");
        Dictionary<Type, FormBinding> forms = [];

        try {
            foreach ((Type module, Func<IFormSource> create) in MigratedModules) forms[module] = new FormBinding(window, create());
            var aux      = forms[typeof(AuxBarFormSource)]          = new FormBinding(window, new AuxBarFormSource());
            var profiles = forms[typeof(ToolbarProfilesFormSource)] = new FormBinding(window, new ToolbarProfilesFormSource());

            using (var toolbar = new ToolbarBinding(window, aux.FormId, profiles.FormId)) toolbar.Flush();
            foreach (FormBinding form in forms.Values) form.Flush();

            window.SetState(WebUiContracts.ChannelToolbarCss, BuildToolbarCss(), WebUiJson.Default.ToolbarCssState);
            window.SetState(WebUiContracts.ChannelSettingsTabs, BuildTabs(SettingsWindow.DiscoverModules(), forms, null, 0), WebUiJson.Default.SettingsTabsState);
        } finally {
            foreach (FormBinding form in forms.Values) form.Dispose();
        }

        return window.States;
    }

    private void OnCvarChanged(string name)
    {
        if (name is "WebUi.Toolbar.Css" or "WebUi.Toolbar" && _window is { IsOpen: true }) PushToolbarCss();
    }

    private object? SetToolbarCss(JsonElement p)
    {
        string css = p.TryGetProperty("css", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : "";
        if (css.Length > WebUiService.ToolbarCssMaxLength) return false;
        ConfigManager.Set("WebUi.Toolbar.Css", css);
        return true;
    }

    public void Close() => _window?.Hide();

    /// <summary>Sends a development event to the page (see /umbra-webui do). False when the window is not open.</summary>
    public bool EmitDev(string name, object payload)
    {
        if (_window is not { IsOpen: true }) return false;
        _window.Emit(name, payload);
        return true;
    }

    private IUmbraWebWindow CreateWindow()
    {
        var window = host.CreateWindow(new WebUiWindowSpec(
            "settings",
            I18N.Translate("Settings.Window.Title"),
            "settings",
            new(1100, 700),
            new(1000, 600),
            new(1300, 1000)
        ));

        foreach ((Type module, Func<IFormSource> create) in MigratedModules) {
            _forms[module] = new FormBinding(window, create());
        }

        // The toolbar page is a view of its own (columns, drag and drop); its aux bar settings are a form.
        var auxForm = new FormBinding(window, new AuxBarFormSource());
        _forms[typeof(AuxBarFormSource)] = auxForm;
        var profilesForm = new FormBinding(window, new ToolbarProfilesFormSource());
        _forms[typeof(ToolbarProfilesFormSource)] = profilesForm;
        // The theme card of the "Interface style" tab (ToolbarCssView renders it by its fixed id).
        _forms[typeof(WebThemeFormSource)] = new FormBinding(window, new WebThemeFormSource());
        _toolbar = new ToolbarBinding(window, auxForm.FormId, profilesForm.FormId);

        window.OnCommand(WebUiContracts.CommandSettingsOpenClassic, OpenClassic);
        window.OnCommand(WebUiContracts.CommandThemeOpenFolder, _ => {
            Directory.CreateDirectory(Theming.WebUiThemeKit.Folder);
            Dalamud.Utility.Util.OpenLink(Theming.WebUiThemeKit.Folder);
            return true;
        });
        window.OnCommand(WebUiContracts.CommandThemeExport, _payload => {
            // The export renders icons off the framework thread; the page gets the result as an event.
            _ = Task.Run(async () => {
                try {
                    string path = await Theming.WebUiThemeKit.ExportOverviewAsync(Framework.Service<WebUiService>());
                    _lastOverview = path;
                    await Framework.DalamudFramework.RunOnFrameworkThread(PushThemeKit);
                    _window?.Emit(WebUiContracts.CommandThemeExport, new Dictionary<string, object> { ["ok"] = true, ["path"] = path });
                } catch (Exception e) {
                    Logger.Warning($"[WebUI] Overview export failed: {e}");
                    _window?.Emit(WebUiContracts.CommandThemeExport, new Dictionary<string, object> { ["ok"] = false, ["error"] = e.Message });
                }
            });
            return true;
        });
        window.OnCommand(WebUiContracts.CommandToolbarCssSet, SetToolbarCss);
        window.OnCommand(WebUiContracts.CommandToolbarCssRefresh, _ => {
            PushToolbarCss();
            return null;
        });
        ConfigManager.CvarChanged += OnCvarChanged;
        window.OnCommand(WebUiContracts.CommandFormSet,   p => FindForm(p)?.Set(p.GetProperty("field").GetString()!, p.GetProperty("value")) ?? false);
        window.OnCommand(WebUiContracts.CommandFormReset, p => FindForm(p)?.Reset(p.GetProperty("field").GetString()!) ?? false);
        window.OnCommand(WebUiContracts.CommandFormAction, p => FindForm(p)?.Invoke(
            p.GetProperty("field").GetString()!,
            p.GetProperty("action").GetString()!,
            p.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null
        ) ?? false);
        window.OnCommand(WebUiContracts.CommandFormRefresh, p => {
            FindForm(p)?.Flush();
            return null;
        });

        return window;
    }

    private void PublishTabs(string? tab)
    {
        // Discovery scans the assemblies and constructs every classic module (which builds its Una nodes): once is
        // enough, the modules only give the tab ids and names here (O-38).
        var modules = _modules ??= SettingsWindow.DiscoverModules();

        _window!.SetState(WebUiContracts.ChannelSettingsTabs, BuildTabs(modules, _forms, tab, ++_focusSeq), WebUiJson.Default.SettingsTabsState);
    }

    private static SettingsTabsState BuildTabs(IEnumerable<SettingsWindowModule> modules, Dictionary<Type, FormBinding> forms, string? tab, int focusSeq)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        var _forms  = forms;

        List<SettingsTab> tabs = [];
        foreach (var m in modules) {
            tabs.Add(new(
                m.Id,
                m.Name,
                _forms.TryGetValue(m.GetType(), out var form) ? form.FormId : null,
                m is SettingsWindowToolbarWidgetsModule ? "toolbar" : null
            ));
            if (m is SettingsWindowAppearanceModule) tabs.Add(new(ToolbarCssTabId, I18N.Translate("Settings.ToolbarCss.Name"), null, ToolbarCssTabId));
        }

        string? focus = string.IsNullOrWhiteSpace(tab) ? null : (
            tabs.FirstOrDefault(t => t.Id == tab)
            ?? (int.TryParse(tab, out int i) && i >= 1 && i <= tabs.Count ? tabs[i - 1] : null)
            ?? tabs.FirstOrDefault(t => t.Name.Contains(tab.Trim(), StringComparison.OrdinalIgnoreCase))
        )?.Id;

        return new SettingsTabsState(
            version is null ? "Umbra" : $"Umbra v{version.ToString(3)}",
            tabs,
            focus is null ? null : new SettingsTabFocus(focus, focusSeq)
        );
    }

    private FormBinding? FindForm(JsonElement payload)
    {
        string? id = payload.TryGetProperty("form", out var f) ? f.GetString() : null;
        return _forms.Values.FirstOrDefault(form => form.FormId == id);
    }

    private object? OpenClassic(JsonElement payload)
    {
        string? tabId = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("tabId", out var t) ? t.GetString() : null;
        Framework.Service<WindowManager>().Present("UmbraSettings", new SettingsWindow { InitialTabId = tabId });
        return null;
    }

    public void Dispose()
    {
        ConfigManager.CvarChanged -= OnCvarChanged;
        _toolbar?.Dispose();
        _toolbar = null;
        foreach (var form in _forms.Values) form.Dispose();
        _forms.Clear();
        _window?.Dispose();
        _window = null;
    }
}
