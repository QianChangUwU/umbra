using System.Reflection;
using System.Text.Json;
using Umbra.WebUi.Forms;
using Umbra.WebUi.Toolbar;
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

    private IUmbraWebWindow? _window;
    private int              _focusSeq;

    /// <param name="tab">Optional tab to show: a module id, a 1-based index, or part of the tab name.</param>
    public void Open(string? tab = null)
    {
        _window ??= CreateWindow();
        PublishTabs(tab);
        foreach (var form in _forms.Values) form.Flush();
        _toolbar?.Flush();
        _window.Show();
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
        _toolbar = new ToolbarBinding(window, auxForm.FormId, profilesForm.FormId);

        window.OnCommand(WebUiContracts.CommandSettingsOpenClassic, OpenClassic);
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
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        var modules = SettingsWindow.DiscoverModules();

        string? focus = string.IsNullOrWhiteSpace(tab) ? null : (
            modules.FirstOrDefault(m => m.Id == tab)
            ?? (int.TryParse(tab, out int i) && i >= 1 && i <= modules.Count ? modules[i - 1] : null)
            ?? modules.FirstOrDefault(m => m.Name.Contains(tab.Trim(), StringComparison.OrdinalIgnoreCase))
        )?.Id;

        _window!.SetState(
            WebUiContracts.ChannelSettingsTabs,
            new SettingsTabsState(
                version is null ? "Umbra" : $"Umbra v{version.ToString(3)}",
                modules.Select(m => new SettingsTab(
                    m.Id,
                    m.Name,
                    _forms.TryGetValue(m.GetType(), out var form) ? form.FormId : null,
                    m is SettingsWindowToolbarWidgetsModule ? "toolbar" : null
                )).ToList(),
                focus is null ? null : new SettingsTabFocus(focus, ++_focusSeq)
            ),
            WebUiJson.Default.SettingsTabsState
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
        _toolbar?.Dispose();
        _toolbar = null;
        foreach (var form in _forms.Values) form.Dispose();
        _forms.Clear();
        _window?.Dispose();
        _window = null;
    }
}
