using Umbra.WebUi.Popups;
using System.Threading;
using System.Threading.Tasks;
using Umbra.WebUi.Internal;
using Umbra.WebUi.Settings;
using Umbra.WebUi.Widgets;
using Umbra.Widgets;

namespace Umbra.WebUi;

/// <summary>
/// Entry point of the WebUI. Detects whether the running Dalamud offers Soil's WebView and, if so,
/// creates the host lazily. Without WebView every caller falls back to the classic windows.
/// </summary>
[Service]
internal sealed class WebUiService : IDisposable
{
    private const string WebViewProviderType = "Dalamud.Plugin.Services.IWebViewProvider";

    public bool IsSupported { get; }

    /// <summary>Why WebView is unavailable, for the error message. Null when supported.</summary>
    private readonly string? _unsupportedReason;

    private readonly ICommandManager _commands;
    private readonly IChatGui        _chat;

    private IWebUiHost?            _host;
    private bool                   _hostFailed;
    private WebUiSettingsController? _settings;
    private WebUiWidgetEditor?       _widgetEditor;

    /// <summary>
    /// On by default: the settings window and the widget instance editor open in the WebUI. Off, or without
    /// WebView, everything uses the classic windows.
    /// </summary>
    [ConfigVariable("WebUi.Enabled", "General", "Experimental")]
    public static bool Enabled { get; set; } = true;

    /// <summary>On by default: toolbar popups that have a WebUI version (menus, gearset switcher, volume, weather, companion) open in the WebUI popup window.</summary>
    [ConfigVariable("WebUi.Popups", "General", "Experimental")]
    public static bool PopupsEnabled { get; set; } = true;

    private WebUiPopupHost? _popupHost;

    /// <summary>On by default (P4): the main toolbar and the aux bars are drawn by the WebUI toolbar window instead of Una.</summary>
    [ConfigVariable("WebUi.Toolbar", "General", "Experimental")]
    public static bool ToolbarEnabled { get; set; } = true;

    /// <summary>
    /// On by default: WebUI pages take their colors from the active Umbra color theme (the same colors as the
    /// classic windows). Off, the pages use their own default palette and the user's WebUI theme file
    /// (pluginConfigs/Umbra/WebUI/theme.css) alone, separate from the classic theme.
    /// </summary>
    [ConfigVariable("WebUi.FollowColorTheme", "General", "Experimental")]
    public static bool FollowColorTheme { get; set; } = true;

    /// <summary>
    /// The user's CSS for the WebUI toolbar (P4c), applied after the built-in styles. Per profile, edited in the
    /// settings window's "Interface style" tab. No category: the generic settings form does not show it.
    /// </summary>
    /// <summary>
    /// The WebUI theme laid over the color theme: "" for none, "builtin:&lt;id&gt;" (Umbra/UI/public/themes) or
    /// "user:&lt;file name&gt;" (pluginConfigs/Umbra/WebUI/themes/*.css). See <see cref="Theming.WebUiThemeKit"/>.
    /// </summary>
    [ConfigVariable("WebUi.Theme")]
    public static string Theme { get; set; } = "";

    [ConfigVariable("WebUi.Toolbar.Css")]
    public static string ToolbarCss { get; set; } = "";

    /// <summary>Upper bound for <see cref="ToolbarCss"/>; longer text is refused.</summary>
    internal const int ToolbarCssMaxLength = 64 * 1024;

    private Bars.WebUiToolbarHost? _toolbarHost;

    /// <summary>
    /// The live toolbar window while the WebUI toolbar is on; created on first use, disposed when turned off.
    /// Must be read on the framework thread.
    /// </summary>
    internal Bars.WebUiToolbarHost? ToolbarHost
    {
        get
        {
            if (!ToolbarEnabled || Host is null) {
                if (_toolbarHost is not null) {
                    _toolbarHost.Dispose();
                    _toolbarHost = null;
                }

                return null;
            }

            return _toolbarHost ??= new Bars.WebUiToolbarHost(Host);
        }
    }

    /// <summary>
    /// The popup window, created on first use; null when WebUI popups are off or WebView is unavailable.
    /// Must be read on the framework thread.
    /// </summary>
    internal WebUiPopupHost? PopupHost
    {
        get
        {
            if (!PopupsEnabled || Host is null) return null;
            return _popupHost ??= new WebUiPopupHost(Host);
        }
    }

    public WebUiService(ICommandManager commands, IChatGui chat)
    {
        _commands    = commands;
        _chat        = chat;
        IsSupported  = DetectWebView(out _unsupportedReason);

        if (IsSupported) WarmUpInBackground();

        // Developer entry point while the WebUI settings are being migrated (P1).
        _commands.AddHandler("/umbra-webui", new(OnCommand) { HelpMessage = "打开新版（WebUI）Umbra 设置窗口（开发中）。用法：/umbra-webui [页签名或序号 | close]。", ShowInHelp = true });
    }

    private readonly CancellationTokenSource _disposing = new();

    public void Dispose()
    {
        _disposing.Cancel();
        _commands.RemoveHandler("/umbra-webui");
        _settings?.Dispose();
        _widgetEditor?.Dispose();
        _popupHost?.Dispose();
        _popupHost = null;
        _toolbarHost?.Dispose();
        _toolbarHost = null;
        _host?.Dispose();
        _settings     = null;
        _widgetEditor = null;
        _host     = null;
    }

    /// <summary>The host, or null when WebView is unavailable or failed to start.</summary>
    public IWebUiHost? Host
    {
        get
        {
            if (_host is not null || _hostFailed || !IsSupported) return _host;
            _host       = WebUiBootstrap.TryCreateHost();
            _hostFailed = _host is null;
            return _host;
        }
    }

    /// <summary>Opens the WebUI settings window if the WebUI is enabled and available; false means use the classic one.</summary>
    public bool TryOpenSettings(string? tab = null) => Enabled && OpenSettings(tab);

    public bool OpenSettings(string? tab = null)
    {
        if (Host is null) return false;
        _settings ??= new WebUiSettingsController(Host);
        _settings.Open(tab);
        return true;
    }

    /// <summary>Opens the WebUI editor for <paramref name="widget"/> if the WebUI is enabled and available.</summary>
    /// <param name="force">Open it even if the opt-in is off (used from the WebUI settings window itself).</param>
    public bool TryOpenWidgetEditor(ToolbarWidget widget, bool force = false)
    {
        if (!(Enabled || force) || Host is null) return false;
        _widgetEditor ??= new WebUiWidgetEditor(Host);
        _widgetEditor.Open(widget);
        return true;
    }

    /// <summary>Closes the WebUI editor if it shows <paramref name="widget"/> (e.g. the widget was removed).</summary>
    public void CloseWidgetEditor(ToolbarWidget widget) => _widgetEditor?.CloseIfShowing(widget);

    /// <summary>
    /// The first open of a WebUI window costs ~60 ms of one-time work (JIT, serializer metadata, reflection),
    /// which would otherwise land as a stall on the frame that opens it. Running the same open path once on a
    /// background thread after load, against windows that discard everything, moves that cost off the game's
    /// frames. No real window or CEF is created.
    /// </summary>
    private void WarmUpInBackground()
    {
        CancellationToken ct = _disposing.Token;

        Task.Run(async () => {
            try {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
                using var settings = new WebUiSettingsController(new WarmUpHost());
                settings.Open("1");

                // Widget editor: one form per widget type (each new type JITs its own config variable code).
                var widgets = await Framework.DalamudFramework.RunOnFrameworkThread(
                    () => Framework.Service<Umbra.Widgets.System.WidgetManager>().GetWidgetInstances().ToList());
                WebUiWidgetEditor.WarmUp(widgets);

                Pickers.PickerData.WarmUp();
                Popups.WebUiPopupHost.WarmUp(widgets);

                // Create the popup window ahead of the first popup, so opening one only swaps content.
                await Framework.DalamudFramework.RunOnFrameworkThread(() => _ = PopupHost);
            } catch (OperationCanceledException) {
                // Umbra unloaded before the warm-up ran.
            } catch (Exception e) {
                Logger.Warning($"[WebUi] Warm-up failed: {e.Message}");
            }
        });
    }

    /// <summary>
    /// Developer command: <c>/umbra-webui widget [n | name]</c> opens the WebUI editor for the n-th widget on the
    /// toolbar (1-based) or the first whose name contains the text; without an argument lists them.
    /// </summary>
    private void OpenWidgetEditorCommand(string arg)
    {
        var widgets = Framework.Service<Umbra.Widgets.System.WidgetManager>().GetWidgetInstances().ToList();
        if (arg == "") {
            for (int i = 0; i < widgets.Count; i++) _chat.Print($"[Umbra] {i + 1}: {widgets[i].GetInstanceName()} ({widgets[i].Info.Id})");
            return;
        }

        ToolbarWidget? widget = int.TryParse(arg, out int n) && n >= 1 && n <= widgets.Count
            ? widgets[n - 1]
            : widgets.FirstOrDefault(w => w.GetInstanceName().Contains(arg, StringComparison.OrdinalIgnoreCase) || w.Info.Id.Contains(arg, StringComparison.OrdinalIgnoreCase));

        if (widget is null) {
            _chat.PrintError($"[Umbra] No widget matches \"{arg}\".");
            return;
        }

        if (Host is null) {
            _chat.PrintError("[Umbra] WebUI unavailable.");
            return;
        }

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        _widgetEditor ??= new WebUiWidgetEditor(Host);
        _widgetEditor.Open(widget);
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        _chat.Print($"[Umbra] WebUI widget editor ({widget.GetInstanceName()}) opened in {ms:0.00} ms (framework thread)");

    }

    private static bool DetectWebView(out string? reason)
    {
        var asm = typeof(Dalamud.Plugin.IDalamudPluginInterface).Assembly;
        try {
            asm.GetType(WebViewProviderType, throwOnError: true);
            reason = null;
            return true;
        } catch (Exception e) {
            reason = $"{e.GetType().Name}: {e.Message}";
            Logger.Warning($"[WebUi] WebView not available: {reason}");
            return false;
        }
    }

    private static bool Emit(WebUiWidgetEditor editor, object payload)
    {
        editor.EmitDev("dev.do", payload);
        return true;
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim() == "close") {
            _settings?.Close();
            return;
        }

        string[] dev = args.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Development driver: click/type inside the page without the mouse (see UI/src/lib/devDriver.ts).
        // /umbra-webui do click <text> | do type <text> | do enter <text> | do dump; "wdo" targets the widget editor.
        if (dev.Length > 0 && dev[0] is "do" or "wdo" or "pdo" or "tdo") {
            string verb = dev.Length > 1 ? dev[1] : "dump";
            string text = dev.Length > 2 ? string.Join(' ', dev[2..]) : "";
            var payload = new Dictionary<string, object> {
                ["verb"]  = verb == "enter" ? "type" : verb,
                ["text"]  = text,
                ["enter"] = verb == "enter",
            };
            // "<text> #n" picks the n-th match (0-based), for rows with the same name.
            int hash = text.LastIndexOf(" #", StringComparison.Ordinal);
            if (hash >= 0 && int.TryParse(text[(hash + 2)..], out int nth)) {
                payload["text"] = text[..hash];
                payload["nth"]  = nth;
            }
            bool sent = dev[0] switch {
                "do"  => _settings?.EmitDev("dev.do", payload) ?? false,
                "pdo" => _popupHost?.EmitDev("dev.do", payload) ?? false,
                "tdo" => _toolbarHost?.EmitDev("dev.do", payload) ?? false,
                _     => _widgetEditor is not null && Emit(_widgetEditor, payload),
            };
            if (!sent) _chat.PrintError("[Umbra] That WebUI window is not open.");
            return;
        }

        // Development: /umbra-webui theme <color theme name> applies a color theme (to compare themes in tests).
        if (dev.Length > 1 && dev[0] == "theme") {
            string name = string.Join(' ', dev[1..]);
            _chat.Print(UmbraColors.Apply(name) ? $"[Umbra] Color theme: {name}" : $"[Umbra] No color theme \"{name}\".");
            return;
        }

        // Development: /umbra-webui cvar <name> <value> sets an Umbra setting (true/false, a number, or text), for
        // switching settings during in-game tests and back.
        if (dev.Length > 2 && dev[0] == "cvar") {
            string raw   = string.Join(' ', dev[2..]);
            object value = raw switch {
                "true"  => true,
                "false" => false,
                _ when int.TryParse(raw, out int n) => n,
                _ => raw,
            };
            ConfigManager.Set(dev[1], value);
            _chat.Print($"[Umbra] {dev[1]} = {value}");
            return;
        }

        // Development: /umbra-webui toolbar on | off | probe [seconds] switches the WebUI toolbar or times it.
        if (dev.Length > 0 && dev[0] == "toolbar") {
            string sub = dev.Length > 1 ? dev[1] : "";
            if (sub is "on" or "off") {
                ConfigManager.Set("WebUi.Toolbar", sub == "on");
                _chat.Print($"[Umbra] WebUI toolbar {sub}.");
            } else if (sub == "autohide" && dev.Length > 2 && dev[2] is "on" or "off") {
                ConfigManager.Set("Toolbar.IsAutoHideEnabled", dev[2] == "on");
                _chat.Print($"[Umbra] Toolbar auto-hide {dev[2]}.");
            } else if (sub == "cursor" && dev.Length > 3 && float.TryParse(dev[2], out float cx) && float.TryParse(dev[3], out float cy)) {
                int holdMs = dev.Length > 4 && int.TryParse(dev[4], out int t) ? t : 3000;
                _toolbarHost?.DevCursor(new(cx, cy), holdMs);
                _chat.Print($"[Umbra] Toolbar auto-hide cursor at ({cx:0},{cy:0}) for {holdMs} ms.");
            } else if (sub == "state") {
                _chat.Print(_toolbarHost?.DebugState() ?? "[Umbra] The WebUI toolbar is not on.");
            } else if (sub == "dump") {
                string file = System.IO.Path.Combine(Framework.DalamudPlugin.ConfigDirectory.FullName, "toolbar-live.json");
                if (_toolbarHost?.DumpSnapshot(file) == true) _chat.Print($"[Umbra] Toolbar snapshot: {file}");
                else _chat.PrintError("[Umbra] The WebUI toolbar is not on.");
            } else if (sub == "probe") {
                double seconds = dev.Length > 2 && double.TryParse(dev[2], out double s) ? s : 10;
                string mode    = ToolbarEnabled && Host is not null ? "WebUI" : "classic";
                Bars.ToolbarProbe.Run(seconds, r => _chat.Print($"[Umbra] Toolbar ({mode}, {seconds:0} s): {r}"));
            } else {
                _chat.PrintError("[Umbra] /umbra-webui toolbar on | off | autohide on|off | state | dump | probe [seconds]");
            }
            return;
        }

        // Development: /umbra-webui popup <n | name> opens that widget's popup; "popup close" closes it.
        if (dev.Length > 0 && dev[0] == "popup") {
            var manager = Framework.Service<Umbra.Widgets.System.WidgetManager>();
            if (dev.Length > 1 && dev[1] == "close") {
                manager.DevClosePopup();
                return;
            }
            string arg = string.Join(' ', dev[1..]);
            var widgets = manager.GetWidgetInstances().ToList();
            ToolbarWidget? target = int.TryParse(arg, out int k) && k >= 1 && k <= widgets.Count
                ? widgets[k - 1]
                : widgets.FirstOrDefault(w => w.GetInstanceName().Contains(arg, StringComparison.OrdinalIgnoreCase) || w.Info.Id.Contains(arg, StringComparison.OrdinalIgnoreCase));
            string name = target?.GetInstanceName() ?? arg;
            bool web = PopupsEnabled && Host is not null;
            if (target is null || !manager.DevOpenPopup(target, t => _chat.Print($"[Umbra] Popup {name} ({(web ? "WebUI" : "ImGui")}) first frames, ms: {t}"))) {
                _chat.PrintError($"[Umbra] No popup for \"{arg}\".");
            }
            return;
        }

        // Development hooks for measuring the widget editor: open an icon picker, scroll the visible list.
        if (dev.Length > 0 && dev[0] is "picker" or "scroll" or "wheel") {
            if (_widgetEditor is null) {
                _chat.PrintError("[Umbra] Open a widget editor first (/umbra-webui widget n).");
            } else if (dev[0] == "picker") {
                _widgetEditor.EmitDev("dev.picker", new Dictionary<string, object> { ["kind"] = dev.Length > 1 ? dev[1] : "gameIcon" });
            } else if (dev[0] == "wheel") {
                _widgetEditor.EmitDev("dev.wheel", new Dictionary<string, object> {
                    ["seconds"] = dev.Length > 1 ? double.Parse(dev[1]) : 15,
                    ["rate"]    = dev.Length > 2 ? double.Parse(dev[2]) : 10,
                });
            } else {
                _widgetEditor.EmitDev("dev.scroll", new Dictionary<string, object> {
                    ["seconds"] = dev.Length > 1 ? double.Parse(dev[1]) : 15,
                    ["speed"]   = dev.Length > 2 ? double.Parse(dev[2]) : 1200,
                });
            }
            return;
        }

        if (args.Trim().StartsWith("widget", StringComparison.OrdinalIgnoreCase)) {
            OpenWidgetEditorCommand(args.Trim()[6..].Trim());
            return;
        }

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool ok = OpenSettings(args);
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;

        // Developer command: report how long opening took on the framework thread.
        if (ok) _chat.Print($"[Umbra] WebUI settings opened in {ms:0.00} ms (framework thread): {Settings.WebUiSettingsController.LastOpenBreakdown}");

        if (!ok) {
            _chat.PrintError(IsSupported
                ? "[Umbra] WebUI 启动失败，详见 Dalamud 日志。"
                : $"[Umbra] 当前 Dalamud 不支持 WebView，无法打开新版界面。（{_unsupportedReason}）");
        }
    }
}
