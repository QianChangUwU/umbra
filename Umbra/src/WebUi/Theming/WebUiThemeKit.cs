using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Umbra.WebUi.Internal;
using Umbra.WebUi.Popups;
using Umbra.Widgets;
using Umbra.Widgets.System;

namespace Umbra.WebUi.Theming;

/// <summary>
/// The user's WebUI theme folder (pluginConfigs/Umbra/WebUI):
/// <list type="bullet">
///   <item><c>theme.css</c>: the user's styles for every WebUI window (toolbar, popups, settings), applied after the
///   built-in styles and reloaded on save.</item>
///   <item><c>template/</c>: the built-in stylesheet and a commented template, rewritten on every start.</item>
///   <item><c>overview.html</c> + <c>overview-data.js</c>: every WebUI view on one page, viewable in a browser,
///   written by <see cref="ExportOverviewAsync"/>.</item>
/// </list>
/// </summary>
internal static class WebUiThemeKit
{
    /// <summary>Upper bound for theme.css; a larger file is ignored.</summary>
    private const int MaxCssBytes = 256 * 1024;

    public static string Folder    => Path.Combine(Framework.DalamudPlugin.ConfigDirectory.FullName, "WebUI");
    public static string ThemeFile => Path.Combine(Folder, "theme.css");
    public static string Overview  => Path.Combine(Folder, "overview.html");

    /// <summary>The current theme.css (empty when missing, too large or unreadable).</summary>
    public static string Css { get; private set; } = "";

    /// <summary>Raised on the framework thread after theme.css changed.</summary>
    public static event Action? CssChanged;

    private static FileSystemWatcher? _watcher;
    private static Timer?             _debounce;
    private static string             _uiRoot = "";

    public static void Start(string uiRoot)
    {
        _uiRoot = uiRoot;

        try {
            Directory.CreateDirectory(Folder);
            WriteTemplates();
            if (!File.Exists(ThemeFile)) File.WriteAllText(ThemeFile, StarterCss(), new UTF8Encoding(false));
        } catch (Exception e) {
            Logger.Warning($"[WebUI] Theme folder: {e.Message}");
        }

        Css = Read();

        try {
            _debounce = new Timer(_ => Framework.DalamudFramework.RunOnFrameworkThread(Reload), null, Timeout.Infinite, Timeout.Infinite);
            _watcher  = new FileSystemWatcher(Folder, "theme.css") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName };
            // Editors save in bursts (truncate, write, rename): wait for the last event.
            FileSystemEventHandler changed = (_, _) => _debounce?.Change(250, Timeout.Infinite);
            _watcher.Changed += changed;
            _watcher.Created += changed;
            _watcher.Deleted += changed;
            _watcher.Renamed += (_, _) => _debounce?.Change(250, Timeout.Infinite);
            _watcher.EnableRaisingEvents = true;
        } catch (Exception e) {
            Logger.Warning($"[WebUI] Theme file watcher: {e.Message}");
        }
    }

    public static void Stop()
    {
        _watcher?.Dispose();
        _watcher = null;
        _debounce?.Dispose();
        _debounce = null;
        CssChanged = null;
    }

    /// <summary>Re-reads theme.css and tells the windows if it changed.</summary>
    public static void Reload()
    {
        string css = Read();
        if (css == Css) return;
        Css = css;
        CssChanged?.Invoke();
    }

    private static string Read()
    {
        try {
            var file = new FileInfo(ThemeFile);
            if (!file.Exists) return "";
            if (file.Length > MaxCssBytes) {
                Logger.Warning($"[WebUI] theme.css is larger than {MaxCssBytes / 1024} KB and is ignored.");
                return "";
            }

            // The editor may still hold the file: share it.
            using var stream = new FileStream(ThemeFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        } catch (IOException) {
            return Css; // Locked mid-save; the next change event reads it again.
        }
    }

    /// <summary>template/: the built-in stylesheet (read-only reference) and the commented template.</summary>
    private static void WriteTemplates()
    {
        string dir = Path.Combine(Folder, "template");
        Directory.CreateDirectory(dir);

        string template = Path.Combine(_uiRoot, "theme-template.css");
        if (File.Exists(template)) File.Copy(template, Path.Combine(dir, "theme-template.css"), true);

        StringBuilder sb = new();
        sb.AppendLine("/* Umbra WebUI built-in styles (read-only reference: this file is rewritten on every start).");
        sb.AppendLine("   Override any rule or variable in ../theme.css. */");
        string assets = Path.Combine(_uiRoot, "assets");
        if (Directory.Exists(assets)) {
            foreach (string css in Directory.GetFiles(assets, "*.css").Order()) {
                sb.AppendLine().AppendLine($"/* ---- {Path.GetFileName(css)} ---- */");
                sb.AppendLine(File.ReadAllText(css));
            }
        }
        File.WriteAllText(Path.Combine(dir, "umbra-base.css"), sb.ToString(), new UTF8Encoding(false));
    }

    private static string StarterCss() =>
        """
        /*
         * Umbra WebUI theme: styles for every WebUI window (toolbar, popups, settings).
         * Applied after the built-in styles and reloaded when this file is saved.
         *
         *   template/theme-template.css  every variable and class name, with examples
         *   template/umbra-base.css      the built-in styles (reference)
         *   overview.html                every view on one page; open it in a browser, edit this file, refresh
         *                                (Settings → Toolbar style → "Export overview" writes it)
         *
         * The toolbar style tab in the settings window still adds its per-profile CSS after this file.
         */

        """;

    // ------------------------------------------------------------------------------------------------ overview

    /// <summary>
    /// Writes overview.html and overview-data.js: the toolbar, every WebUI popup, the settings window and every color
    /// theme, from the current data. Runs the builders on the framework thread; the icons render off it.
    /// </summary>
    public static async Task<string> ExportOverviewAsync(WebUiService service)
    {
        JsonObject data = await Framework.DalamudFramework.RunOnFrameworkThread(() => Capture(service));

        // Every image the views will ask for, as data URIs: file:// pages cannot load masks or fonts from files.
        JsonObject resources = [];
        if (service.Host is { } host) {
            foreach (string path in ResourcePaths(data.ToJsonString())) {
                byte[]? bytes = await host.GetResourceAsync(path);
                string mime = path.StartsWith("fa/", StringComparison.Ordinal) ? "font/otf" : "image/png";
                if (bytes is not null) resources[path] = $"data:{mime};base64," + Convert.ToBase64String(bytes);
            }
        }
        data["resources"] = resources;

        Directory.CreateDirectory(Folder);
        string js = "window.UMBRA_OVERVIEW = " + data.ToJsonString(new JsonSerializerOptions { WriteIndented = false }) + ";\n";
        await File.WriteAllTextAsync(Path.Combine(Folder, "overview-data.js"), js, new UTF8Encoding(false));

        string page = Path.Combine(_uiRoot, "overview.html");
        if (File.Exists(page)) File.Copy(page, Overview, true);

        return Overview;
    }

    private static JsonObject Capture(WebUiService service)
    {
        JsonObject palettes = [];
        foreach (string name in UmbraColors.GetColorProfileNames()) palettes[name] = ToNode(ThemeTokens.SnapshotOf(name));

        JsonObject popups = [];
        int        n      = 0;
        foreach (ToolbarWidget widget in Framework.Service<WidgetManager>().GetWidgetInstances()) {
            if (widget.Popup is not { HasWebUi: true } popup) continue;
            try {
                PopupBody? body = popup.BuildWebUiBody([]);
                if (body is null) continue;
                // As the host sends it: shadow on, padded by the shadow margin.
                PopupContent content = PopupContent.From(1, "top", true, true, new(32, 0, 32, 32), body);
                // "p01": a non-numeric key keeps the toolbar order (JS sorts integer-like keys first).
                popups[$"p{++n:00}"] = new JsonObject {
                    ["title"]   = widget.GetInstanceName(),
                    ["channel"] = JsonSerializer.SerializeToNode(content, WebUiJson.Default.PopupContent),
                };
            } catch (Exception e) {
                Logger.Warning($"[WebUI] Overview: popup of {widget.Id}: {e.Message}");
            }
        }

        JsonObject settings = [];
        try {
            foreach ((string channel, JsonElement state) in Settings.WebUiSettingsController.CaptureForOverview()) {
                settings[channel] = JsonNode.Parse(state.GetRawText());
            }
        } catch (Exception e) {
            Logger.Warning($"[WebUI] Overview: settings: {e.Message}");
        }

        JsonObject toolbar = [];
        if (service.ToolbarHost?.LastJson is { } live) toolbar[WebUiContracts.ChannelLiveToolbar] = JsonNode.Parse(live);
        toolbar[WebUiContracts.ChannelToolbarCss] = new JsonObject { ["css"] = WebUiService.ToolbarCss ?? "" };

        return new JsonObject {
            ["version"]  = 1,
            ["created"]  = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            ["current"]  = UmbraColors.GetCurrentProfileName(),
            ["follow"]   = WebUiService.FollowColorTheme,
            ["palettes"] = palettes,
            ["toolbar"]  = toolbar,
            ["popups"]   = popups,
            ["settings"] = settings,
        };
    }

    private static JsonObject ToNode(Dictionary<string, string> tokens)
    {
        JsonObject o = [];
        foreach ((string k, string v) in tokens) o[k] = v;
        return o;
    }

    // Icon fields of the snapshots (see bridge.ts / LiveToolbarView): numeric game icons, bitmap font icons, ULD parts,
    // glyph characters in toolbar text runs and popup icons { kind, value }.
    private static readonly Regex GameIcon   = new("\"(?:icon|ic|muteIcon|bgIcon)\":(\\d+)", RegexOptions.Compiled);
    private static readonly Regex BitmapIcon = new("\"(?:bmp|b)\":(\\d+)", RegexOptions.Compiled);
    private static readonly Regex Uld        = new("\"uld\":\"([^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex KindValue  = new("\"kind\":\"(gameIcon|glyph|bitmapIcon|bitmap)\",\"value\":(\\d+)", RegexOptions.Compiled);
    private static readonly Regex GlyphRun   = new("\"s\":\"(\\\\u[eEfF][0-9a-fA-F]{3}|[\\uE000-\\uF8FF])\"", RegexOptions.Compiled);

    private static IEnumerable<string> ResourcePaths(string json)
    {
        HashSet<string> paths = [];

        foreach (Match m in GameIcon.Matches(json)) if (m.Groups[1].Value != "0") paths.Add($"icon/{m.Groups[1].Value}");
        foreach (Match m in BitmapIcon.Matches(json)) if (m.Groups[1].Value != "0") paths.Add($"bitmap/{m.Groups[1].Value}");
        foreach (Match m in KindValue.Matches(json)) {
            string v = m.Groups[2].Value;
            paths.Add(m.Groups[1].Value switch { "gameIcon" => $"icon/{v}", "glyph" => $"glyph/{v}", _ => $"bitmap/{v}" });
        }
        foreach (Match m in Uld.Matches(json)) {
            string[] p = m.Groups[1].Value.Split(':');
            if (p.Length == 3) paths.Add($"uld/{p[0].Replace('/', '~')}/{p[1]}/{p[2]}");
        }
        foreach (Match m in GlyphRun.Matches(json)) {
            string s  = m.Groups[1].Value;
            int    cp = s.StartsWith("\\u") ? Convert.ToInt32(s[2..], 16) : s[0];
            paths.Add($"glyph/{cp}");
        }

        // Font Awesome icons (popup faIcon, toolbar text runs of kind "fa") are drawn with the font.
        if (json.Contains("\"faIcon\"", StringComparison.Ordinal) || json.Contains("\"k\":\"fa\"", StringComparison.Ordinal)) paths.Add("fa/font.otf");

        return paths;
    }
}
