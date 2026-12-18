using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface.WebView;
using System.Text.Json;
using Umbra.Widgets;
using Umbra.Widgets.System;

namespace Umbra.WebUi.Bars;

/// <summary>
/// The WebUI toolbar (P4): one transparent window over the main viewport's work area, showing the main bar
/// (later the aux bars). Widgets keep running as before (WidgetManager updates them every 33 ms); this host only
/// snapshots their node trees (<see cref="LiveNodes"/>) and pushes them when they change. Page inputs raise the
/// widgets' own node events, and the page reports where each widget ended up so popups can anchor to it.
/// </summary>
internal sealed class WebUiToolbarHost : IDisposable
{
    private const int RebuildMs = 100;

    private readonly IUmbraWebWindow _window;

    private string? _lastJson;
    private long    _lastBuildAt;
    private Vector2 _pos;
    private Vector2 _size;

    private Dictionary<string, ToolbarWidget> _byId = [];

    // Screen rectangles the page reported, for popup anchoring (WidgetPopup reads them through TryGetAnchor) and
    // auto-hide. Bars are reported where they rest when shown, also while auto-hide has them out of sight.
    private static readonly Dictionary<string, Rect> WidgetRects = [];
    private static readonly Dictionary<string, Rect> BarRects    = [];

    private const string MainBarId = "main";

    private bool                     _hidden;
    private List<(string Id, bool Top)> _autoHideAux = [];

    public WebUiToolbarHost(IWebUiHost host)
    {
        var vp = ImGui.GetMainViewport();
        _pos  = vp.WorkPos;
        _size = vp.WorkSize;

        _window = host.CreateWindow(new("toolbar", "Umbra Toolbar", "toolbar", _size, new(1, 1), new(16384, 16384), Overlay: true));
        _window.Position = _pos;
        _window.Size     = _size;
        _window.Show();

        _window.OnCommand(WebUiContracts.CommandToolbarInput, OnInput);
        _window.OnCommand(WebUiContracts.CommandToolbarRects, OnRects);

        PushCss();
        ConfigManager.CvarChanged += OnCvarChanged;
    }

    private void OnCvarChanged(string name)
    {
        if (name == "WebUi.Toolbar.Css") PushCss();
    }

    /// <summary>The user's CSS, on its own channel: sent once and on change, never with the 100 ms snapshots.</summary>
    private void PushCss() =>
        _window.SetState(WebUiContracts.ChannelToolbarCss, new ToolbarCssState(WebUiService.ToolbarCss ?? ""), WebUiJson.Default.ToolbarCssState);

    private bool _visible = true;

    /// <summary>Hides the window while the toolbar is hidden (cutscenes, GPose, user-hidden UI).</summary>
    public void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        // Standby keeps the page alive through long cutscenes (a closed page is reclaimed after 30 s).
        if (visible) _window.Show(); else _window.Standby();
    }

    /// <summary>Development: writes the last snapshot pushed to the page to <paramref name="file"/>.</summary>
    /// <summary>The last toolbar snapshot sent to the page (JSON), for the overview export.</summary>
    internal string? LastJson => _lastJson;

    public bool DumpSnapshot(string file)
    {
        if (_lastJson is null) return false;
        File.WriteAllText(file, _lastJson);
        return true;
    }

    private Vector2 _devCursor;
    private long    _devCursorUntil;

    /// <summary>Development: auto-hide treats the cursor as being at <paramref name="pos"/> for a while.</summary>
    public void DevCursor(Vector2 pos, int ms)
    {
        _devCursor      = pos;
        _devCursorUntil = Environment.TickCount64 + ms;
    }

    /// <summary>Development: auto-hide state and the bar rectangles the page reported.</summary>
    public string DebugState()
    {
        Vector2 m = ImGui.GetMousePos();
        string bars = string.Join(", ", BarRects.Select(b => $"{(b.Key.Length > 10 ? b.Key[..10] : b.Key)}=({b.Value.X1:0},{b.Value.Y1:0},{b.Value.Width:0}x{b.Value.Height:0})"));
        return $"[Umbra] Toolbar hidden={_hidden} mouse=({m.X:0},{m.Y:0}) bars: {bars}";
    }

    /// <summary>Development: sends a dev-driver event to the page.</summary>
    public bool EmitDev(string eventName, object payload)
    {
        _window.Emit(eventName, payload);
        return true;
    }

    public void Dispose()
    {
        ConfigManager.CvarChanged -= OnCvarChanged;
        _window.Dispose();
        WidgetRects.Clear();
        BarRects.Clear();
    }

    /// <summary>Called every frame from the toolbar's draw while the WebUI toolbar is on.</summary>
    public void Update(global::Umbra.Toolbar toolbar)
    {
        var vp = ImGui.GetMainViewport();
        if (vp.WorkPos != _pos) _window.Position = _pos = vp.WorkPos;
        if (vp.WorkSize != _size) _window.Size = _size = vp.WorkSize;

        // Auto-hide follows the cursor every frame; the page animates the change (classic: Toolbar.Autohide.cs).
        bool autoHide = toolbar.WebUiShouldAutoHide;
        bool near     = IsCursorNearBars(toolbar, autoHide && _hidden);
        bool hidden   = autoHide && !near;
        if (hidden != _hidden) {
            _hidden      = hidden;
            _lastBuildAt = 0;
        }

        long now = Environment.TickCount64;
        if (now - _lastBuildAt < RebuildMs) return;
        _lastBuildAt = now;

        long t0 = ToolbarProbe.Active ? Stopwatch.GetTimestamp() : 0;

        var widgets = Framework.Service<WidgetManager>().GetWidgetInstances();
        Dictionary<Node, ToolbarWidget> byNode = new(widgets.Count);
        Dictionary<string, ToolbarWidget> byId = new(widgets.Count);
        foreach (var w in widgets) {
            byNode[w.Node] = w;
            byId[w.Id]     = w;
        }
        _byId = byId;

        _autoHideAux = toolbar.WebUiAutoHideAuxBars().ToList();

        LiveToolbar content = new(
            Node.ScaleFactor,
            toolbar.BuildWebUiBar(byNode, near, _hidden),
            Fonts(),
            toolbar.BuildWebUiAuxBars(byNode, _hidden)
        );

        long t1 = t0 == 0 ? 0 : Stopwatch.GetTimestamp();
        string json = JsonSerializer.Serialize(content, WebUiJson.Default.LiveToolbar);
        if (t0 != 0) ToolbarProbe.Rebuild(t1 - t0, Stopwatch.GetTimestamp() - t1);
        if (json == _lastJson) return;

        string? what = t0 != 0 && _lastJson is not null ? WhatChanged(_lastJson, json) : null;
        long    t2   = t0 == 0 ? 0 : Stopwatch.GetTimestamp();
        _lastJson = json;
        _window.SetState(WebUiContracts.ChannelLiveToolbar, content, WebUiJson.Default.LiveToolbar);
        if (t0 != 0) ToolbarProbe.Push(Stopwatch.GetTimestamp() - t2, json.Length, what);
    }

    /// <summary>Development (probe): the widget type around the first difference between two snapshots.</summary>
    private static string WhatChanged(string a, string b)
    {
        int i = 0, n = Math.Min(a.Length, b.Length);
        while (i < n && a[i] == b[i]) i++;
        int at = b.LastIndexOf("\"type\":\"", i, StringComparison.Ordinal);
        if (at < 0) return "(bar)";
        int start = at + 8, end = b.IndexOf('"', start);
        return end > start ? b[start..end] : "(bar)";
    }

    private static readonly FontId[] FontSlots = [FontId.Default, FontId.Monospace, FontId.Emphasis];

    /// <summary>The user's font choices for the slots the toolbar uses (Una font ids 0, 1, 3).</summary>
    internal static List<LiveFont> Fonts()
    {
        var             fonts = Framework.Service<UmbraFonts>();
        List<LiveFont> list  = new(FontSlots.Length);

        foreach (FontId id in FontSlots) {
            if (fonts.Describe(id) is not { } f) continue;
            list.Add(new((uint)id, f.IsFile ? Path.GetFileNameWithoutExtension(f.Name) : f.Name, f.IsFile, f.SizeOffset, f.Name.GetHashCode() & 0xFFFF));
        }

        return list;
    }

    /// <summary>Serves the font file chosen for a slot: <c>ufont/&lt;id&gt;</c>.</summary>
    internal static ValueTask<WebResourceResponse?> HandleFontAsync(WebResourceRequest request, CancellationToken ct)
    {
        string path = request.Path.Trim('/');
        int    q    = path.IndexOf('?');
        if (q >= 0) path = path[..q];

        if (!uint.TryParse(path, out uint id) || !Enum.IsDefined(typeof(FontId), id)) return ValueTask.FromResult<WebResourceResponse?>(null);
        if (Framework.Service<UmbraFonts>().Describe((FontId)id) is not { IsFile: true } font) return ValueTask.FromResult<WebResourceResponse?>(null);

        byte[]? bytes = FontFiles.GetOrAdd(font.Name, file => File.Exists(file) ? File.ReadAllBytes(file) : null);
        if (bytes is null) return ValueTask.FromResult<WebResourceResponse?>(null);

        string mime = Path.GetExtension(font.Name).ToLowerInvariant() switch {
            ".otf" => "font/otf",
            ".ttc" => "font/collection",
            _      => "font/ttf",
        };

        return ValueTask.FromResult<WebResourceResponse?>(new(bytes, mime, 200, "public, max-age=86400"));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]?> FontFiles = new();

    /// <summary>
    /// The cursor is near the main bar or an aux bar that follows auto-hide (classic: Toolbar.IsCursorNearToolbar).
    /// While hidden, the cursor has to nearly touch the bar's edge; while shown, anywhere over the bar keeps it.
    /// </summary>
    private bool IsCursorNearBars(global::Umbra.Toolbar toolbar, bool hidden)
    {
        if (!toolbar.AllowAutoHide) return true;

        Vector2 m     = Environment.TickCount64 < _devCursorUntil ? _devCursor : ImGui.GetMousePos();
        bool    known = false;

        if (toolbar.WebUiMainEnabled && BarRects.TryGetValue(MainBarId, out Rect main)) {
            known = true;
            if (NearBounds(main, global::Umbra.Toolbar.IsTopAligned, hidden).Contains(m)) return true;
        }

        foreach (var (id, top) in _autoHideAux) {
            if (!BarRects.TryGetValue(id, out Rect aux)) continue;
            known = true;
            if (NearBounds(aux, top, hidden).Contains(m)) return true;
        }

        // Nothing reported yet: keep the bars shown.
        return !known;
    }

    private static Rect NearBounds(Rect bar, bool top, bool hidden)
    {
        float h      = bar.Height;
        Rect  bounds = new(bar.X1 - h / 2f, bar.Y1, bar.X2 + h / 2f, bar.Y2);
        int   offset = (int)Math.Min(h - 8, h * .9f);

        if (hidden) {
            if (top) bounds.Y2 -= offset;
            else bounds.Y1 += offset;
        }

        return bounds;
    }

    /// <summary>{ id, path: int[], kind } — kind is a Una node event name such as "OnClick".</summary>
    private object? OnInput(JsonElement p)
    {
        string id   = p.GetProperty("id").GetString() ?? "";
        string kind = p.GetProperty("kind").GetString() ?? "";
        if (!_byId.TryGetValue(id, out ToolbarWidget? widget)) return false;

        List<int> path = [];
        foreach (var i in p.GetProperty("path").EnumerateArray()) path.Add(i.GetInt32());

        Node? node = LiveNodes.Resolve(widget.Node, path);
        if (node is null || (node.IsDisabled && kind != "OnMouseLeave")) return false;

        bool raised = kind switch {
            "OnClick" or "OnRightClick" or "OnMiddleClick" or "OnMouseDown" or "OnMouseUp"
                or "OnMouseEnter" or "OnMouseLeave" or "OnDelayedMouseEnter" => LiveNodes.Raise(node, kind),
            _ => false,
        };

        _lastBuildAt = 0; // Show the result at once.
        return raised;
    }

    /// <summary>{ bars: { id: [x, y, w, h] }, widgets: { id: [x, y, w, h] } } in page pixels ("main" = main bar).</summary>
    private object? OnRects(JsonElement p)
    {
        float scale = 1; // Page pixels are screen pixels; the page applies Una's scale itself.
        Vector2 o = _pos;

        BarRects.Clear();
        if (p.TryGetProperty("bars", out var bs) && bs.ValueKind == JsonValueKind.Object) {
            foreach (var b in bs.EnumerateObject()) BarRects[b.Name] = ToRect(b.Value, o, scale);
        }

        WidgetRects.Clear();
        if (p.TryGetProperty("widgets", out var ws) && ws.ValueKind == JsonValueKind.Object) {
            foreach (var w in ws.EnumerateObject()) WidgetRects[w.Name] = ToRect(w.Value, o, scale);
        }

        return true;
    }

    private static Rect ToRect(JsonElement a, Vector2 origin, float scale)
    {
        float x = a[0].GetSingle() * scale + origin.X;
        float y = a[1].GetSingle() * scale + origin.Y;
        float w = a[2].GetSingle() * scale;
        float h = a[3].GetSingle() * scale;
        return new(x, y, x + w, y + h);
    }

    /// <summary>The widget's and its bar's screen rectangles, when the WebUI toolbar shows the widget.</summary>
    internal static bool TryGetAnchor(ToolbarWidget widget, out Rect widgetRect, out Rect barRect)
    {
        string barId = widget.Location.StartsWith("aux") ? widget.Location : MainBarId;

        if (BarRects.TryGetValue(barId, out Rect bar) && WidgetRects.TryGetValue(widget.Id, out widgetRect)) {
            barRect = bar;
            return true;
        }

        widgetRect = barRect = default!;
        return false;
    }
}
