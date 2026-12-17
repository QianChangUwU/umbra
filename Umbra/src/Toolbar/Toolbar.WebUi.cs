using Umbra.WebUi.Bars;
using Umbra.Widgets;

namespace Umbra;

/// <summary>
/// The WebUI toolbar (P4): the main bar and the aux bars as data for <see cref="WebUiToolbarHost"/>. The classic
/// toolbar and aux bar nodes are not laid out or drawn in this mode; their sections still hold the widget nodes,
/// in order.
/// </summary>
internal partial class Toolbar
{
    /// <summary>Auto-hide applies now (setting, cutscene, duty, PvP).</summary>
    internal bool WebUiShouldAutoHide => ShouldAutoHide();

    /// <summary>The main bar is shown (Toolbar.Enabled).</summary>
    internal bool WebUiMainEnabled => Enabled;

    /// <summary>The main bar as data, or null when the main toolbar is disabled.</summary>
    /// <param name="widgets">Widget nodes to their widgets.</param>
    /// <param name="cursorNear">The cursor is near a bar (inactive colors).</param>
    /// <param name="hidden">Auto-hide has the bars out of sight.</param>
    internal LiveBar? BuildWebUiBar(IReadOnlyDictionary<Node, ToolbarWidget> widgets, bool cursorNear, bool hidden)
    {
        if (!Enabled) return null;

        List<string> classes = [IsTopAligned ? "top" : "bottom"];
        if (IsStretched) classes.Add("stretched");
        if (!IsStretched && RoundedCorners) classes.Add("rounded");
        if (EnableShadow && (!EnableInactiveColors || cursorNear)) classes.Add("shadow");
        if (EnableInactiveColors && !cursorNear) classes.Add("blur");

        return new(
            string.Join(' ', classes),
            Height,
            ItemSpacing,
            ToolbarLeftMargin,
            ToolbarRightMargin,
            YOffset,
            player.IsEditingHud ? 0.66f : 1f,
            hidden,
            Column(LeftPanel, widgets),
            Column(CenterPanel, widgets),
            Column(RightPanel, widgets)
        );
    }

    /// <summary>The aux bars that are shown now, as data.</summary>
    /// <param name="hidden">Auto-hide has the bars out of sight (bars with auto-hide on follow it).</param>
    internal List<LiveAuxBar> BuildWebUiAuxBars(IReadOnlyDictionary<Node, ToolbarWidget> widgets, bool hidden)
    {
        List<LiveAuxBar> list = [];

        foreach (var (node, config) in auxBars.VisibleAuxBarPanels) {
            // Popups and the widgets read these classes from the bar node (WidgetPopup, ToolbarWidget).
            node.ToggleClass("left-aligned", config.XAlign == "Left");
            node.ToggleClass("right-aligned", config.XAlign == "Right");
            node.ToggleClass("center-aligned", config.XAlign == "Center");
            node.ToggleClass("top-aligned", config.YAlign == "Top");
            node.ToggleClass("middle-aligned", config.YAlign == "Center");
            node.ToggleClass("bottom-aligned", config.YAlign == "Bottom");

            if (node.QuerySelector(".section") is not { } section) continue;

            List<string> classes = ["floating"];
            if (config.Decorate) classes.Add("toolbar");
            if (config.RoundedCorners) classes.Add("rounded");
            if (config.EnableShadow) classes.Add("shadow");
            if (config.IsVertical) classes.Add("vertical");
            classes.Add(config.WidgetContentAlignment switch {
                "Left"  => "align-content-left",
                "Right" => "align-content-right",
                _       => "align-content-center",
            });

            bool auxHidden = hidden && config.EnableAutoHide && !config.IsConditionallyVisible;

            list.Add(new(
                config.Id,
                string.Join(' ', classes),
                Height,
                config.ItemSpacing,
                config.IsVertical ? 0 : config.Width,
                config.XAlign,
                config.YAlign,
                config.XPos,
                config.YPos,
                auxHidden,
                Column(section, widgets)
            ));
        }

        return list;
    }

    /// <summary>The aux bars that follow auto-hide: their ids and whether they are top-aligned.</summary>
    internal IEnumerable<(string Id, bool Top)> WebUiAutoHideAuxBars()
    {
        foreach (var (_, config) in auxBars.VisibleAuxBarPanels) {
            if (config.EnableAutoHide && !config.IsConditionallyVisible) yield return (config.Id, config.YAlign == "Top");
        }
    }

    private static List<LiveWidget> Column(Node panel, IReadOnlyDictionary<Node, ToolbarWidget> widgets)
    {
        List<LiveWidget> list = [];

        foreach (Node node in panel.ChildNodes.OrderBy(n => n.SortIndex)) {
            if (node.Style.IsVisible == false || !widgets.TryGetValue(node, out ToolbarWidget? widget)) continue;
            if (LiveNodes.From(node, 0) is { } root) list.Add(new(widget.Id, widget.Info.Id, root));
        }

        return list;
    }
}
