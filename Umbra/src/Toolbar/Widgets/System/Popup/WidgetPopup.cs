using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;

using Umbra.WebUi;
using Umbra.WebUi.Popups;
using Umbra.Widgets.System;

namespace Umbra.Widgets;

public abstract class WidgetPopup : IDisposable
{
    [ConfigVariable("Toolbar.PopupAlignmentMethod", "General", "Toolbar", options: ["Center", "Aligned"])]
    public static string PopupAlignmentMethod { get; set; } = "Aligned";

    public event Action? OnPopupOpen;
    public event Action? OnPopupClose;

    internal Vector2 Position { get; set; }
    internal Vector2 Size     { get; set; }

    private readonly UdtNode _popupNode = new("umbra.widgets._popup.xml");

    /// <summary>
    /// The content node of this popup.
    /// </summary>
    protected abstract Node Node { get; }

    /// <summary>
    /// Forces the popup to be placed within the main viewport.
    /// </summary>
    protected bool ForcePopupInMainViewport { get; set; }

    public void Dispose()
    {
        OnDisposed();

        Node.Dispose();
        ContextMenu?.Dispose();
        _popupNode.Dispose();

        foreach (var handler in OnPopupOpen?.GetInvocationList() ?? []) OnPopupOpen   -= (Action)handler;
        foreach (var handler in OnPopupClose?.GetInvocationList() ?? []) OnPopupClose -= (Action)handler;
    }

    /// <summary>
    /// Closes the popup.
    /// </summary>
    public void Close()
    {
        _shouldClose = true;
    }

    protected virtual bool CanOpen()
    {
        return true;
    }

    protected virtual void OnUpdate() { }

    protected virtual void OnOpen() { }

    protected virtual void OnClose() { }

    protected virtual void OnDisposed() { }

    /// <summary>
    /// The content as WebUI data, for popups that have a WebUI version. Fills <paramref name="clicks"/> with
    /// what each clickable entry's path runs. Null (the default) means the popup always draws with ImGui.
    /// </summary>
    internal virtual PopupBody? BuildWebUiBody(Dictionary<string, Action> clicks) => null;

    /// <summary>The context menu (right click) of the entry at <paramref name="path"/>, or null for none.</summary>
    internal virtual IReadOnlyList<MenuEntry>? BuildWebUiContext(string path, Dictionary<string, Action> clicks) => null;

    /// <summary>A control of the WebUI version changed (slider, checkbox, text field). False if unknown.</summary>
    internal virtual bool OnWebUiValue(string path, global::System.Text.Json.JsonElement value) => false;

    /// <summary>True if <see cref="BuildWebUiBody"/> is implemented.</summary>
    internal virtual bool HasWebUi => false;

    /// <summary>
    /// True while this popup is shown by the WebUI popup window. Popups whose ImGui version builds nodes when
    /// opened skip that work then (set before <see cref="OnOpen"/>, cleared after <see cref="OnClose"/>).
    /// </summary>
    protected bool IsWebUi => _web is not null;

    /// <summary>The WebUI popup window showing this popup while it is open; null when drawn with ImGui.</summary>
    private WebUiPopupHost? _web;

    protected virtual void UpdateConfigVariables(ToolbarWidget widget) { }

    public virtual IEnumerable<IWidgetConfigVariable> GetConfigVariables() => [];

    protected ContextMenu? ContextMenu { get; set; }

    private float _opacityDest;
    private float _opacity;
    private float _yOffsetDest;
    private float _yOffset;
    private bool  _shouldClose;
    private bool  _isOpen;
    private bool  _isCrashed;

    private readonly ContextMenuManager _contextMenuManager = Framework.Service<ContextMenuManager>();

    /// <summary>
    /// True if the popup is currently open.
    /// </summary>
    public bool IsOpen => _isOpen;

    public bool Render(ToolbarWidget activator)
    {
        if (_isCrashed) return false;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);

        bool keepOpen = false;

        try {
            keepOpen = RenderInternal(activator);
        } catch (Exception e) {
            _isCrashed = true;
            Logger.Error(e.Message);
            Logger.Error(e.StackTrace);
        }

        ImGui.PopStyleVar(4);

        return keepOpen;
    }

    public void Reset()
    {
        if (_isOpen) {
            _isOpen      = false;
            _shouldClose = false;
            OnPopupClose?.Invoke();
            OnClose();
        }

        _web?.End(this);
        _web = null;

        _opacity     = 0;
        _opacityDest = 0;
        _yOffset     = Toolbar.IsTopAligned ? -32 : 32;
        _yOffsetDest = 0;
    }

    private bool RenderInternal(ToolbarWidget activator)
    {
        UpdateConfigVariables(activator);

        if (!CanOpen()) {
            return false;
        }

        var wrapper = _popupNode.QuerySelector(".wrapper")!;
        if (wrapper.ChildNodes.Count == 0) {
            wrapper.AppendChild(Node);
        }

        if (!_isOpen) {
            _isOpen      = true;
            _shouldClose = false;
            _web         = HasWebUi ? Framework.Service<WebUiService>().PopupHost : null;
            _web?.Begin(this);
            OnPopupOpen?.Invoke();
            OnOpen();
            if (_web is null) _popupNode.ComputeBoundingSize();
        }

        bool isAuxWidget = activator.Node.ParentNode?.Id?.StartsWith("aux") ?? false;
        bool isDownward  = IsPopupOpenDownward(activator);
        bool isFloating  = !Toolbar.IsStretched || WidgetManager.EnforceFloatingPopups || isAuxWidget;

        _popupNode.ToggleTag("top", !isFloating && isDownward);
        _popupNode.ToggleTag("bottom", !isFloating && !isDownward);
        _popupNode.ToggleTag("floating", isFloating);

        OnUpdate();

        if (_web is not null) return RenderWebUi(_web, activator, isFloating, isDownward);

        Size = new(_popupNode.OuterWidth, _popupNode.OuterHeight);

        Position = PopupAlignmentMethod == "Aligned"
            ? GetPopupPositionAligned(activator, Size)
            : GetPopupPositionCentered(activator, Size);

        float deltaTime = ImGui.GetIO().DeltaTime * 10;

        _opacityDest = 1;
        _yOffsetDest = 0;

        _opacity = _opacity += (_opacityDest - _opacity) * deltaTime;
        _yOffset = _yOffset += (_yOffsetDest - _yOffset) * deltaTime;

        switch (IsPopupOpenDownward(activator)) {
            case true when _yOffset > -1:
            case false when _yOffset < 1:
                _yOffset = 0;
                break;
        }

        if (_opacity > 0.9) _opacity = 1;

        _popupNode.Style.Opacity = _opacity;

        var w = _popupNode.QuerySelector(".wrapper")!;

        w.Style.ShadowSize   = WidgetManager.EnableWidgetPopupShadow ? null : new(0);
        w.Style.BorderRadius = WidgetManager.UseRoundedCornersInPopups ? 7 : 0;

        if (ForcePopupInMainViewport) {
            // NOTE: This line breaks multi-monitor support, but omitting it
            //       seems to crash the game when the gearset switcher popup
            //       is opened. Issue has been narrowed down to the fact that
            //       the popup contains ImGui scrolling child frames.
            ImGui.SetNextWindowViewport(ImGui.GetMainViewport().ID);
        }

        if (IsMultiMonitor) {
            unsafe {
                var device = Device.Instance();

                if (Size.X > device->Width || Size.Y > device->Height) Size = new(1, 1);
            }
        }

        bool hasFocus = true;

        try {
            ImGui.SetNextWindowPos(new(Position.X, Position.Y));
            ImGui.SetNextWindowSize(new(Size.X, Size.Y));
            ImGui.Begin($"###Popup_{activator.Id.GetHashCode():X}", PopupWindowFlags);

            hasFocus = ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows);

            _popupNode.Render(ImGui.GetWindowDrawList(), new(0, _yOffset));

            if (ContextMenu is { ShouldRender: true }) {
                _contextMenuManager.Draw();
            }

            ImGui.End();
        } catch (Exception e) {
            Logger.Error(e.Message);
            Logger.Error(e.StackTrace);
        }

        bool keepOpen = !_shouldClose && hasFocus;

        if (!keepOpen) {
            _isOpen      = false;
            _shouldClose = false;
            OnClose();
            OnPopupClose?.Invoke();
        }

        return keepOpen;
    }

    /// <summary>
    /// The WebUI path: the content goes to the popup window (rebuilt at most every 100 ms), which is placed with
    /// the same alignment as the classic popup once the page has measured the box.
    /// </summary>
    private bool RenderWebUi(WebUiPopupHost web, ToolbarWidget activator, bool isFloating, bool isDownward)
    {
        string edge = isFloating ? "floating" : isDownward ? "top" : "bottom";
        web.Update(this, edge, WidgetManager.UseRoundedCornersInPopups, WidgetManager.EnableWidgetPopupShadow);

        if (web.BoxSize is { } box) {
            Size = box;
            Position = PopupAlignmentMethod == "Aligned"
                ? GetPopupPositionAligned(activator, Size)
                : GetPopupPositionCentered(activator, Size);
            web.Place(Position, Size);
        } else {
            Size = Vector2.Zero;
        }

        bool keepOpen = !_shouldClose && web.KeepOpen(this);

        if (!keepOpen) {
            _isOpen      = false;
            _shouldClose = false;
            web.End(this);
            OnClose();
            OnPopupClose?.Invoke();
            _web = null;
        }

        return keepOpen;
    }

    private static bool IsMultiMonitor => ImGui.GetIO().ConfigFlags.HasFlag(ImGuiConfigFlags.ViewportsEnable);

    /// <summary>
    /// The activator's and its bar's screen rectangles: from the page when the WebUI toolbar shows the widget
    /// (its Una nodes are not laid out then), else from the nodes.
    /// </summary>
    private static (Rect Widget, Rect Bar) GetAnchorRects(ToolbarWidget activator) =>
        Umbra.WebUi.Bars.WebUiToolbarHost.TryGetAnchor(activator, out Rect widget, out Rect bar)
            ? (widget, bar)
            : (activator.Node.Bounds.MarginRect, activator.Node.ParentNode!.ParentNode!.Bounds.MarginRect);

    private static Vector2 GetPopupPositionAligned(ToolbarWidget activator, Vector2 size)
    {
        (Rect activatorRect, Rect toolbarBoundingBox) = GetAnchorRects(activator);

        bool  isDownward = IsPopupOpenDownward(activator);
        float popupX     = GetXOffsetsOf(activator, size);

        float popupY = isDownward
            ? toolbarBoundingBox.Y2 - 1
            : (toolbarBoundingBox.Y1 + 1) - size.Y;

        var viewportPos  = ImGui.GetMainViewport().WorkPos;
        var viewportSize = ImGui.GetMainViewport().WorkSize;

        if (popupX < viewportPos.X) {
            popupX = viewportPos.X + 8;
        } else if (popupX + size.X > viewportPos.X + viewportSize.X) {
            popupX = viewportPos.X + (viewportSize.X - size.X - 8);
        }

        if (activator.Node.ParentNode!.ParentNode!.ClassList.Contains("vertical")) {
            popupY = isDownward
                ? activatorRect.Y2
                : activatorRect.Y1 - size.Y;
        }

        return new(popupX, popupY);
    }

    private static float GetXOffsetsOf(ToolbarWidget activator, Vector2 size)
    {
        string toolbarColumnId      = activator.Node.ParentNode!.Id!;
        Rect   activatorBoundingBox = GetAnchorRects(activator).Widget;

        if (toolbarColumnId.StartsWith("aux")) {
            if (activator.Node.ParentNode.ParentNode!.ClassList.Contains("left-aligned")) {
                toolbarColumnId = "Left";
            } else if (activator.Node.ParentNode.ParentNode!.ClassList.Contains("right-aligned")) {
                toolbarColumnId = "Right";
            } else {
                toolbarColumnId = "Center";
            }
        }

        float originX = toolbarColumnId switch {
            "Left"   => activatorBoundingBox.X1,
            "Center" => activatorBoundingBox.X1 + (activatorBoundingBox.Width / 2),
            "Right"  => activatorBoundingBox.X2,
            _        => 0
        };

        float popupX = toolbarColumnId switch {
            "Left"   => originX - 32,
            "Center" => originX - (size.X / 2),
            "Right"  => originX - size.X + 32,
            _        => 0
        };

        return popupX;
    }

    private static Vector2 GetPopupPositionCentered(ToolbarWidget activator, Vector2 size)
    {
        (Rect aBounds, Rect tBounds) = GetAnchorRects(activator);
        float actX    = aBounds.X1 + (aBounds.Width / 2);

        bool  isVertical  = activator.Node.ParentNode!.ParentNode!.ClassList.Contains("vertical");
        bool  isDownward  = IsPopupOpenDownward(activator);
        float windowX     = actX - (size.X / 2);
        float windowY     = isVertical ? (isDownward ? aBounds.Y2 : aBounds.Y1) : (isDownward ? tBounds.Y2 - 1 : tBounds.Y1 + 1);
        float screenWidth = ImGui.GetMainViewport().WorkSize.X;
        float screenPosX  = ImGui.GetMainViewport().WorkPos.X;

        if (!isDownward) {
            windowY -= size.Y;
        }

        if (windowX < screenPosX + 8) {
            windowX = screenPosX + 8;
        } else if (screenPosX + windowX + size.X > screenWidth - 8) {
            windowX = screenPosX + screenWidth - size.X - 8;
        }

        return new(windowX, windowY);
    }

    /// <summary>
    /// Returns true if the popup associated with the given widget should be opened downward.
    /// </summary>
    private static bool IsPopupOpenDownward(ToolbarWidget activator)
    {
        if (activator.Node.ParentNode?.Id?.StartsWith("aux") ?? false) {
            var h = ImGui.GetMainViewport().WorkPos.Y + (ImGui.GetMainViewport().WorkSize.Y / 2);
            var y = GetAnchorRects(activator).Widget.Y2;

            return y < h;
        }

        return Toolbar.IsTopAligned;
    }

    private static ImGuiWindowFlags PopupWindowFlags =>
        ImGuiWindowFlags.NoTitleBar
        | ImGuiWindowFlags.NoResize
        | ImGuiWindowFlags.NoMove
        | ImGuiWindowFlags.NoScrollbar
        | ImGuiWindowFlags.NoSavedSettings
        | ImGuiWindowFlags.NoDecoration
        | ImGuiWindowFlags.NoBackground
        | ImGuiWindowFlags.NoDocking
        | ImGuiWindowFlags.NoNav
        | ImGuiWindowFlags.NoNavInputs
        | ImGuiWindowFlags.NoNavFocus;
}
