using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Dalamud.Interface.Utility;
using Dalamud.Interface.WebView;

namespace Umbra.WebUi.Internal;

internal sealed class WebUiWindow : IUmbraWebWindow
{
    public string Key    { get; }
    public bool   IsOpen => _web.IsOpen;
    public bool   IsVisible => _web.IsVisible;

    public event Action? Closed;
    public event Action? Disposed;

    private readonly IWebWindow _web;
    private bool                _disposed;

    // Theme colors last pushed to the page (fingerprint) and when they were last checked.
    private ulong _themeSent;
    private long  _themeCheckedAt;

    public WebUiWindow(string key, IWebWindow web)
    {
        Key  = key;
        _web = web;

        _web.Closed += OnClosed;
        // Development driver results (/umbra-webui do ...), see UI/src/lib/devDriver.ts.
        OnCommand("dev.report", p => {
            string message = $"[Umbra WebUI {key}] {p.GetProperty("message").GetString()}";
            if (p.GetProperty("ok").GetBoolean()) Framework.Service<IChatGui>().Print(message);
            else Framework.Service<IChatGui>().PrintError(message);
            return null;
        });
        OnCommand(WebUiContracts.CommandWindowClose, _ => {
            Hide();
            return null;
        });
        OnCommand(WebUiContracts.CommandScriptHelp, _ => Pickers.ScriptHelpData.Build());

        // The user's theme file, now and whenever it is saved.
        PushUserTheme();
        PushWebTheme();

        // Fonts are a global setting: keep every window (toolbar, menus, settings) in sync with it.
        PushFonts();
        ConfigManager.CvarChanged += OnCvarChanged;
        Theming.WebUiThemeKit.CssChanged   += PushUserTheme;
        Theming.WebUiThemeKit.ThemeChanged += PushWebTheme;
        OnCommand(WebUiContracts.CommandClipboardSet, p => {
            ImGui.SetClipboardText(p.GetProperty("text").GetString() ?? string.Empty);
            return true;
        });

        Framework.DalamudFramework.Update += OnUpdate;
    }

    // Follows the active Umbra color theme: checked 4 times a second while visible, pushed only on change.
    private void OnUpdate(IFramework _)
    {
        if (!_web.IsVisible) return;

        long now = Environment.TickCount64;
        if (now - _themeCheckedAt < 250) return;
        _themeCheckedAt = now;

        ulong fingerprint = ThemeTokens.Fingerprint();
        if (fingerprint == _themeSent) return;

        _themeSent = fingerprint;
        SetState(WebUiContracts.ChannelTheme, ThemeTokens.Snapshot(), WebUiJson.Default.DictionaryStringString);
    }

    public void Show()
    {
        _web.IsOpen   = true;
        _web.IsHidden = false;
        _web.BringToFront();
    }

    public void Hide() => _web.IsOpen = false;

    public void Standby()
    {
        _web.IsOpen   = true;
        _web.IsHidden = true;
    }

    public bool IsFocused => _web.IsFocused;

    public Vector2? Position
    {
        get => _web.Position;
        set => _web.Position = value;
    }

    public Vector2? Size
    {
        get => _web.Size / ImGuiHelpers.GlobalScale;
        set => _web.Size = value * ImGuiHelpers.GlobalScale;
    }

    public void SetState<T>(string channel, T value, JsonTypeInfo<T> type) =>
        _web.Bridge.SetState(channel, JsonSerializer.SerializeToElement(value, type));

    public void OnCommand(string name, Func<JsonElement, object?> handler)
    {
        // Bridge commands arrive on the thread pool; Umbra's config and windows live on the framework thread.
        _web.Bridge.RegisterCommand(name, payload => Framework.DalamudFramework.RunOnFrameworkThread(() => handler(payload)));
    }

    public void Emit(string eventName, object? payload = null) => _web.Bridge.Emit(eventName, payload);

    private void OnClosed() => Closed?.Invoke();

    private void PushUserTheme() =>
        SetState(WebUiContracts.ChannelUserTheme, new Dictionary<string, string> { ["css"] = Theming.WebUiThemeKit.Css }, WebUiJson.Default.DictionaryStringString);

    private void PushFonts() =>
        SetState(WebUiContracts.ChannelFonts, Bars.WebUiToolbarHost.Fonts(), WebUiJson.Default.ListLiveFont);

    private void OnCvarChanged(string name)
    {
        if (name.StartsWith("Font.", StringComparison.Ordinal)) PushFonts();
    }

    private void PushWebTheme() =>
        SetState(WebUiContracts.ChannelWebTheme, new Dictionary<string, string> {
            ["id"]  = Theming.WebUiThemeKit.ThemeId,
            ["css"] = Theming.WebUiThemeKit.ThemeCss,
        }, WebUiJson.Default.DictionaryStringString);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed    =  true;
        ConfigManager.CvarChanged         -= OnCvarChanged;
        Theming.WebUiThemeKit.CssChanged   -= PushUserTheme;
        Theming.WebUiThemeKit.ThemeChanged -= PushWebTheme;
        _web.Closed -= OnClosed;
        Framework.DalamudFramework.Update -= OnUpdate;
        _web.Dispose();
        Disposed?.Invoke();
    }
}
