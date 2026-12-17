using System.Reflection;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.UI;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace Umbra.WebUi.Bars;

/// <summary>
/// Turns a widget's Una node tree into <see cref="LiveNode"/>s, and finds a node again from the index path the
/// page sends back. Only explicit styles are read (what widget code sets at runtime); stylesheet values are the
/// page CSS's job. Nothing here lays out or draws.
/// </summary>
internal static class LiveNodes
{
    public static LiveNode? From(Node node, int index)
    {
        Style s = node.Style;
        if (s.IsVisible == false) return null;

        if (node is ProgressBarNode bar) return Progress(bar, index);

        List<LiveNode>? children = null;
        var             kids     = node.ChildNodes;

        if (kids.Count > 0) {
            children = new(kids.Count);
            // Una draws children in SortIndex order (stable).
            int[] order = new int[kids.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => kids[a].SortIndex != kids[b].SortIndex ? kids[a].SortIndex.CompareTo(kids[b].SortIndex) : a.CompareTo(b));

            foreach (int i in order) {
                if (From(kids[i], i) is { } child) children.Add(child);
            }

            if (children.Count == 0) children = null;
        }

        bool fa = node.ClassList.Contains("fa-icon") || s.Font == 2;

        return new(
            C:   node.ClassList.Count > 0 ? string.Join(' ', node.ClassList) : null,
            T:   node.NodeValue.IsEmpty ? null : Runs(node.NodeValue, fa),
            Fs:  s.FontSize,
            F:   s.Font,
            Tx:  s.TextOffset is { } t && t != Vector2.Zero ? [t.X, t.Y] : null,
            W:   s.Size is { Width: > 0 } w ? w.Width : null,
            H:   s.Size is { Height: > 0 } h ? h.Height : null,
            Mw:  s.MaxWidth,
            Col: Css(s.Color),
            Out: Css(s.OutlineColor),
            Bg:  Css(s.BackgroundColor),
            Op:  s.Opacity,
            Gap: s.Gap,
            Pad: s.Padding is { } p ? [p.Top, p.Right, p.Bottom, p.Left] : null,
            Ic:  s.IconId is > 0 ? s.IconId : null,
            Bmp: s.BitmapFontIcon is { } b ? (uint)b : null,
            Uld: s is { UldResource: { } res, UldPartsId: { } parts, UldPartId: { } part } ? $"{res}:{parts}:{part}" : null,
            Ico: Css(s.ImageColor),
            Iy:  s.ImageOffset is { Y: not 0 } io ? io.Y : null,
            Tip: node.Tooltip.IsEmpty ? null : node.Tooltip.ExtractText(),
            I:   node.IsInteractive ? true : null,
            D:   node.IsDisabled ? true : null,
            N:   children,
            Ix:  index
        );
    }

    private static LiveNode? Progress(ProgressBarNode bar, int index)
    {
        if (bar.Maximum <= bar.Minimum) return null;

        float value = Math.Clamp((bar.Value - bar.Minimum) / (float)(bar.Maximum - bar.Minimum), 0, 1);

        return new(
            C:   "progress-bar",
            Bg:  Css(bar.BarNode.Style.BackgroundColor),
            Pv:  value,
            Rtl: bar.Direction == ProgressBarNode.FillDirection.RightToLeft ? true : null,
            Ix:  index
        );
    }

    /// <summary>Finds the node at <paramref name="path"/> (child indices) under <paramref name="root"/>.</summary>
    public static Node? Resolve(Node root, IReadOnlyList<int> path)
    {
        Node node = root;

        foreach (int i in path) {
            if (i < 0 || i >= node.ChildNodes.Count) return null;
            node = node.ChildNodes[i];
        }

        return node;
    }

    // Una's interaction events are field-like events, raised only from inside Node; the page's inputs raise the
    // same delegates so widget code (and WidgetManager's popup handling) runs exactly as on a classic click.
    private static readonly Dictionary<string, FieldInfo?> EventFields = [];

    /// <summary>Raises <paramref name="eventName"/> (e.g. "OnClick") on <paramref name="node"/>.</summary>
    public static bool Raise(Node node, string eventName)
    {
        if (!EventFields.TryGetValue(eventName, out FieldInfo? field)) {
            field = typeof(Node).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.FieldType != typeof(Action<Node>)) field = null;
            EventFields[eventName] = field;
        }

        if (field?.GetValue(node) is not Action<Node> handler) return false;

        handler(node);
        return true;
    }

    // ---- text

    private static List<LiveRun> Runs(ReadOnlySeString text, bool fontAwesome)
    {
        List<LiveRun>   runs   = [];
        Stack<string?> colors = new();
        Stack<string?> edges  = new();
        string?         col    = null;
        string?         edge   = null;

        foreach (var payload in text) {
            switch (payload.Type) {
                case ReadOnlySePayloadType.Text:
                    AddText(runs, Encoding.UTF8.GetString(payload.Body.Span), fontAwesome, col, edge);
                    break;

                case ReadOnlySePayloadType.Macro:
                    switch (payload.MacroCode) {
                        case MacroCode.Icon or MacroCode.Icon2 when payload.TryGetExpression(out var e) && e.TryGetInt(out int icon):
                            runs.Add(new(K: "b", B: (uint)icon));
                            break;

                        case MacroCode.ColorType when payload.TryGetExpression(out var e) && e.TryGetUInt(out uint id):
                            Push(colors, ref col, UiColor(id));
                            break;

                        case MacroCode.EdgeColorType when payload.TryGetExpression(out var e) && e.TryGetUInt(out uint id):
                            Push(edges, ref edge, UiColor(id));
                            break;
                    }

                    break;
            }
        }

        return runs;
    }

    /// <summary>A UIColor id as CSS, the way Una reads it (0 = end of color: pop).</summary>
    private static unsafe string? UiColor(uint id)
    {
        uint clr = RaptureAtkModule.Instance()->AtkUIColorHolder.GetColor(false, id);
        return clr == 0 ? null : Css(new Color(clr));
    }

    private static void Push(Stack<string?> stack, ref string? current, string? color)
    {
        if (color is null) {
            current = stack.Count > 0 ? stack.Pop() : null;
        } else {
            stack.Push(current);
            current = color;
        }
    }

    /// <summary>Splits off Private Use Area characters: the browser has no game font, so those become images.</summary>
    private static void AddText(List<LiveRun> runs, string text, bool fontAwesome, string? col, string? edge)
    {
        StringBuilder? plain = null;

        foreach (char c in text) {
            if (c is >= '' and <= '') {
                if (plain is { Length: > 0 }) {
                    runs.Add(new(plain.ToString(), Col: col, Out: edge));
                    plain.Clear();
                }

                runs.Add(new(c.ToString(), fontAwesome ? "fa" : "g", Col: col, Out: edge));
            } else {
                (plain ??= new()).Append(c);
            }
        }

        if (plain is { Length: > 0 }) runs.Add(new(plain.ToString(), Col: col, Out: edge));
    }

    // ---- colors

    /// <summary>
    /// A Una color as CSS. Una's Color keeps ImGui order (0xAABBGGRR, see <see cref="Color.ToUInt"/>): its
    /// <c>R</c> property is really the blue channel. Its Skia surfaces are BGRA, which swaps them back on screen,
    /// so read the packed value, never R/G/B (O-33).
    /// </summary>
    internal static string? Css(Color? color) => color is { } c ? Internal.ThemeTokens.ToCss(c.ToUInt()) : null;
}
