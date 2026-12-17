using System.Reflection;
using System.Text.Json;
using Umbra.WebUi.Internal;
using Una.Drawing;
using Umbra.Widgets;

namespace Umbra.WebUi.Popups;

/// <summary>
/// Shows toolbar popups that have a WebUI version (so far <see cref="MenuPopup"/>) in one pre-created,
/// borderless popup window. The popup classes stay the source of truth: while a popup is open its content is
/// snapshotted every 100 ms and pushed only when it changed; clicks from the page run the item's own click
/// handlers. Position follows <see cref="WidgetPopup"/>'s alignment, using the box size the page measured.
/// </summary>
internal sealed class WebUiPopupHost : IDisposable
{
    private const int  Margin        = 32;
    private const long RebuildMs     = 100;
    private const long FocusGraceMs  = 500;

    private static readonly FieldInfo? OnClickField =
        typeof(Node).GetField("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly IUmbraWebWindow _window;

    private WidgetPopup? _owner;
    private int          _seq;
    private Vector2?     _box;
    private string?      _lastJson;
    private long         _lastBuildAt;
    private PopupPad     _pad = new(0, 0, 0, 0);
    private bool         _shown;
    private bool         _wasFocused;
    private long         _shownAt;
    private Vector2      _placedAt;
    private Vector2      _placedSize;
    private int          _hideSeq;

    private Dictionary<string, Action> _clicks        = [];
    private Dictionary<string, Action> _contextClicks = [];

    public WebUiPopupHost(IWebUiHost host)
    {
        _window = host.CreateWindow(new("popup", "Umbra", "popup", new(320, 240), new(1, 1), new(4096, 4096), Popup: true));
        // Warm standby, not closed: a closed page is reclaimed after 30 s and only comes back when the window
        // opens, but the window only opens once the page has measured the popup (O-49).
        _window.Standby();
        // The first state push costs a few ms of one-time work; do it now (during warm-up), not on the first open.
        _window.SetState(WebUiContracts.ChannelPopup, new PopupContent(0, "floating", true, false, _pad, null), WebUiJson.Default.PopupContent);

        _window.OnCommand(WebUiContracts.CommandPopupSize, p => {
            if (p.GetProperty("seq").GetInt32() != _seq || _owner is null) return false;
            _box = new(MathF.Ceiling(p.GetProperty("width").GetSingle()), MathF.Ceiling(p.GetProperty("height").GetSingle()));
            return true;
        });

        _window.OnCommand(WebUiContracts.CommandPopupContext, OnContext);

        // The page painted the empty content of a closed popup: now hiding leaves a blank texture behind.
        _window.OnCommand(WebUiContracts.CommandPopupBlank, p => {
            FinishHide(p.GetProperty("seq").GetInt32());
            return null;
        });

        _window.OnCommand(WebUiContracts.CommandPopupValue, p => {
            if (p.GetProperty("seq").GetInt32() != _seq || _owner is null) return false;
            if (!_owner.OnWebUiValue(p.GetProperty("path").GetString() ?? "", p.GetProperty("value"))) return false;
            _lastBuildAt = 0; // Show the result at once.
            return true;
        });

        _window.OnCommand(WebUiContracts.CommandPopupClick, p => {
            if (p.GetProperty("seq").GetInt32() != _seq || _owner is null) return false;
            string path = p.GetProperty("path").GetString() ?? "";
            if (!_clicks.TryGetValue(path, out Action? click) && !_contextClicks.TryGetValue(path, out click)) return false;
            _contextClicks = [];
            click();
            _lastBuildAt = 0; // Show the result (selection, labels) at once.
            return true;
        });
    }

    /// <summary>
    /// The page asks for the context menu of an entry (right click): the popup returns its entries, whose clicks
    /// stay valid until the next click or context request.
    /// </summary>
    private object? OnContext(JsonElement p)
    {
        if (p.GetProperty("seq").GetInt32() != _seq || _owner is null) return null;

        Dictionary<string, Action> clicks = [];
        IReadOnlyList<MenuEntry>? items = _owner.BuildWebUiContext(p.GetProperty("path").GetString() ?? "", clicks);
        _contextClicks = clicks;

        return items is null ? null : JsonSerializer.SerializeToElement(new MenuContent(13, 0, false, items), WebUiJson.Default.MenuContent);
    }

    /// <summary>Box size measured by the page for the current popup; null until reported.</summary>
    public Vector2? BoxSize => _box;

    public void Begin(WidgetPopup owner)
    {
        _hideSeq     = 0; // A hide still waiting for the blank frame is moot: the window shows again.
        _owner       = owner;
        _seq++;
        _box         = null;
        _lastJson    = null;
        _lastBuildAt = 0;
        _shown       = false;
        _wasFocused  = false;
        if (!_window.IsOpen) _window.Standby(); // Closed with Esc: bring the page back before it is needed.
    }

    public void End(WidgetPopup owner)
    {
        if (_owner != owner) return;

        _owner         = null;
        _shown         = false;
        _clicks        = [];
        _contextClicks = [];
        _seq++;
        _window.SetState(WebUiContracts.ChannelPopup, new PopupContent(_seq, "floating", true, false, _pad, null), WebUiJson.Default.PopupContent);

        // Hiding now would freeze the closed popup in the window's texture, and the next popup would show it for a
        // few frames before its own content arrives (O-40). Hide once the page painted the empty content (it
        // reports popup.blank), or after a short fallback. The empty page is passthrough, so nothing is blocked.
        int seq = _seq;
        _hideSeq = seq;
        Framework.DalamudFramework.RunOnTick(() => FinishHide(seq), TimeSpan.FromMilliseconds(250));
    }

    private void FinishHide(int seq)
    {
        if (seq != _hideSeq || _owner is not null) return;
        _hideSeq = 0;
        _window.Standby();
    }

    /// <summary>Rebuilds the content (at most every 100 ms) and pushes it when it changed.</summary>
    public void Update(WidgetPopup owner, string edge, bool rounded, bool shadow)
    {
        if (_owner != owner) return;

        long now = Environment.TickCount64;
        if (now - _lastBuildAt < RebuildMs) return;
        _lastBuildAt = now;

        Dictionary<string, Action> clicks = [];
        PopupBody? body = owner.BuildWebUiBody(clicks);

        int m = shadow ? Margin : 0;
        _pad = edge switch {
            "top"    => new(m, 0, m, m),
            "bottom" => new(m, m, m, 0),
            _        => new(m, m, m, m),
        };

        PopupContent content = PopupContent.From(_seq, edge, rounded, shadow, _pad, body);
        string json = JsonSerializer.Serialize(content, WebUiJson.Default.PopupContent);
        if (json == _lastJson) return;

        _lastJson = json;
        _clicks   = clicks;
        _window.SetState(WebUiContracts.ChannelPopup, content, WebUiJson.Default.PopupContent);
    }

    /// <summary>Places the window so the box lands at <paramref name="boxPosition"/>; shows it the first time.</summary>
    public void Place(Vector2 boxPosition, Vector2 boxSize)
    {
        Vector2 position = boxPosition - new Vector2(_pad.Left, _pad.Top);
        Vector2 size     = boxSize + new Vector2(_pad.Left + _pad.Right, _pad.Top + _pad.Bottom);

        if (!_shown) {
            _window.Position = position;
            _window.Size     = size;
            _window.Show();
            _shown      = true;
            _shownAt    = Environment.TickCount64;
            _placedAt   = position;
            _placedSize = size;
            return;
        }

        if (position != _placedAt) _window.Position = _placedAt = position;
        if (size != _placedSize) _window.Size = _placedSize = size;
    }

    /// <summary>
    /// Like the classic popup: stays open while focused. Focus lands a frame or two after showing, so the
    /// window counts as focused for a short grace period until it first gets focus; Esc (window closed) closes.
    /// </summary>
    public bool KeepOpen(WidgetPopup owner)
    {
        if (_owner != owner) return false;
        if (!_shown) return true;
        if (!_window.IsOpen) return false;

        if (_window.IsFocused) {
            _wasFocused = true;
            return true;
        }

        return !_wasFocused && Environment.TickCount64 - _shownAt < FocusGraceMs;
    }

    /// <summary>
    /// Background warm-up: the first open otherwise spends ~35 ms on one-time work (JIT of the menu snapshot and
    /// of the JSON serializer for <see cref="PopupContent"/>). Builds and serializes every WebUI popup's menu once,
    /// off the framework thread. The popups' nodes are only read; a race with the game thread just skips that popup.
    /// </summary>
    public static void WarmUp(IEnumerable<ToolbarWidget> widgets)
    {
        foreach (Type type in new[] { typeof(WebUiPopupHost), typeof(WidgetPopup), typeof(MenuPopup) }) {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                try {
                    global::System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
                } catch {
                    // Some methods cannot be prepared ahead (e.g. ones with unresolved types); they JIT on first use.
                }
            }
        }

        // Every content type once, independent of what the popups hold (a real build below may fail off-thread).
        PopupContent sample = new(0, "floating", true, true, new(0, 0, 0, 0),
            new(13, 0, false, [new("button", "0", "x", Icon: new("gameIcon", 1))]),
            new(new(new("uld", 0, "a:1:1"), "x", "x", "1", [new("hdr:x", new("uld", 0, "a:1:1"), "x", false)]), "tank", true, true, "TB", true, 250, 40,
                [new([new("tank", "x", 1, [new("gs:1", "tank", null, "x", "x", "1", true, false, false, 0.5f)])])]),
            new([new("p", 1, true)], "x", "x", [new("Master", "Master", 50, false, 1, false, 1, "x", true)], 1, [new("o", "x", null, true)]),
            new(1, "x", "x", "#000000", [new(1, "x", "x")]),
            new("x", "x", "x", [new("s", 1, "x", true, true)], [new("f", 1, "x", false, true, 1)], [new("a", "x", false)])
        );
        JsonSerializer.Serialize(sample, WebUiJson.Default.PopupContent);
        JsonSerializer.SerializeToElement(sample, WebUiJson.Default.PopupContent);

        HashSet<WidgetPopup> seen = [];
        foreach (ToolbarWidget widget in widgets) {
            if (widget.Popup is not { HasWebUi: true } popup || !seen.Add(popup)) continue;

            foreach (MethodInfo method in popup.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                try {
                    global::System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
                } catch {
                    // Prepared on first use instead.
                }
            }

            try {
                PopupBody? body = popup.BuildWebUiBody([]);
                PopupContent content = PopupContent.From(0, "floating", true, true, new(0, 0, 0, 0), body);
                JsonSerializer.Serialize(content, WebUiJson.Default.PopupContent);
                JsonSerializer.SerializeToElement(content, WebUiJson.Default.PopupContent);
            } catch {
                // The game thread changed the menu while it was read; the sample above already covered the serializer.
            }
        }
    }

    /// <summary>Runs a Una node's click handlers the way Una does (last subscribed first).</summary>
    public static void Click(Node node)
    {
        if (OnClickField?.GetValue(node) is not Action<Node> handlers) return;

        Delegate[] list = handlers.GetInvocationList();
        for (int i = list.Length - 1; i >= 0; i--) ((Action<Node>)list[i])(node);
    }

    /// <summary>Development driver (/umbra-webui pdo ...).</summary>
    public bool EmitDev(string eventName, object payload)
    {
        _window.Emit(eventName, payload);
        return true;
    }

    public void Dispose()
    {
        _owner = null;
        _window.Dispose();
    }
}
