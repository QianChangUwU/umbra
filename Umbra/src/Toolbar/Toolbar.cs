using Umbra.AuxBar;

namespace Umbra;

[Service]
internal sealed partial class Toolbar(AuxBarManager auxBars, IPlayer player, UmbraVisibility visibility) : IDisposable
{
    [OnDraw(executionOrder: int.MaxValue)]
    private void DrawToolbar()
    {
        long t0 = Umbra.WebUi.Bars.ToolbarProbe.Start();
        DrawToolbarCore();
        Umbra.WebUi.Bars.ToolbarProbe.EndDraw(t0);
    }

    private void DrawToolbarCore()
    {
        if (!visibility.IsToolbarVisible()) {
            _webUi?.SetVisible(false);
            return;
        }

        // P4: the WebUI toolbar window draws the main bar and the aux bars; Una only keeps the widget nodes (no
        // layout, no draw).
        if (Framework.Service<Umbra.WebUi.WebUiService>().ToolbarHost is { } web) {
            _webUi = web;
            web.SetVisible(true);
            web.Update(this);
            return;
        }

        _webUi = null;

        Node.TooltipBackgroundColor = Color.GetNamedColor("Misc.TooltipBackground");
        Node.TooltipTextColor       = Color.GetNamedColor("Misc.TooltipText");

        UpdateToolbarWidth();
        UpdateToolbarNodeClassList();
        UpdateToolbarAutoHideOffset();

        bool usingWindow = BeginWindowDrawList(out var drawList);

        if (Enabled) {
            RenderToolbarNode(drawList);
        }

        RenderAuxBarNodes(drawList);

        if (usingWindow) ImGui.End();
    }

    private Umbra.WebUi.Bars.WebUiToolbarHost? _webUi;

    public void Dispose()
    {
        _toolbarNode.Dispose();
    }
}
