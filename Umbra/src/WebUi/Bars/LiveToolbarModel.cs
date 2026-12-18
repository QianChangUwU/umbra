namespace Umbra.WebUi.Bars;

// The live toolbar as data for views/LiveToolbarView.tsx. Widgets are sent as their Una node trees, reduced to what
// the page needs: the classes (the page's CSS ports the Una stylesheets, and user CSS targets the same names),
// text, icons and the explicit styles widget code sets at runtime. Short names keep the payload small, since the
// whole toolbar is pushed whenever anything in it changes (O-7).

/// <summary>
/// The user's toolbar CSS (WebUi.Toolbar.Css). The toolbar page only reads <see cref="Css"/>; the settings
/// window's editor also lists the bars and widgets, to insert selectors for them.
/// </summary>
/// <param name="Live">Settings window only: the WebUI toolbar is on, so the CSS shows somewhere.</param>
internal sealed record ToolbarCssState(string Css, IReadOnlyList<CssTarget>? Bars = null, IReadOnlyList<CssTarget>? Widgets = null, bool? Live = null);

/// <param name="Id">Bar id ("main" or an aux bar id) or widget instance id.</param>
/// <param name="Type">Widget type id (e.g. "Clock"); null for bars.</param>
/// <param name="Name">What the user calls it (bar name, widget instance name).</param>
internal sealed record CssTarget(string Id, string? Type, string Name);

/// <summary>
/// The live toolbar snapshot. The user's CSS is not part of it: that goes on its own channel, only when it
/// changes (<see cref="ToolbarCssState"/>).
/// </summary>
/// <param name="Scale">Una's scale factor (the page zooms by it).</param>
/// <param name="Aux">The aux bars currently shown (classic: AuxBarManager.VisibleAuxBarPanels).</param>
internal sealed record LiveToolbar(float Scale, LiveBar? Main, IReadOnlyList<LiveFont>? Fonts = null, IReadOnlyList<LiveAuxBar>? Aux = null);

/// <summary>An aux bar (classic: AuxBarNode, udt/umbra/auxbar.xml).</summary>
/// <param name="Id">The bar's id (its section id, the widgets' Location).</param>
/// <param name="Classes">toolbar (decorated), floating, rounded, shadow, vertical, align-content-*.</param>
/// <param name="Height">Toolbar height in Una units (horizontal bars).</param>
/// <param name="Width">Fixed width in Una units, 0 = fit.</param>
/// <param name="XAlign">Left, Center or Right.</param>
/// <param name="YAlign">Top, Center or Bottom.</param>
/// <param name="X">Horizontal offset in screen pixels, from the aligned edge (or from the center).</param>
/// <param name="Y">Vertical offset in screen pixels, from the aligned edge (or from the center).</param>
/// <param name="Hidden">Auto-hide wants the bar out of sight.</param>
internal sealed record LiveAuxBar(
    string                    Id,
    string                    Classes,
    int                       Height,
    int                       Spacing,
    int                       Width,
    string                    XAlign,
    string                    YAlign,
    int                       X,
    int                       Y,
    bool                      Hidden,
    IReadOnlyList<LiveWidget> Widgets
);

/// <summary>
/// One of Umbra's font slots (Una font id: 0 default, 1 monospace, 3 emphasis). <paramref name="File"/>: the page loads
/// it from <c>ufont/&lt;id&gt;</c> (<paramref name="Version"/> busts the cache when the choice changes); otherwise
/// <paramref name="Family"/> is an installed font family.
/// </summary>
internal sealed record LiveFont(uint Id, string Family, bool File, float SizeOffset, int Version);

/// <param name="Classes">The bar's classes: top/bottom, stretched, rounded, shadow, blur.</param>
/// <param name="Height">Toolbar height in Una units.</param>
/// <param name="Hidden">Auto-hide wants the bar out of sight.</param>
internal sealed record LiveBar(
    string                     Classes,
    int                        Height,
    int                        Spacing,
    int                        MarginLeft,
    int                        MarginRight,
    int                        YOffset,
    float                      Opacity,
    bool                       Hidden,
    IReadOnlyList<LiveWidget>  Left,
    IReadOnlyList<LiveWidget>  Center,
    IReadOnlyList<LiveWidget>  Right
);

/// <param name="Id">Widget instance id; inputs and reported rectangles use it.</param>
/// <param name="Type">Widget type id (e.g. "Clock"), as the root's data-widget attribute.</param>
internal sealed record LiveWidget(string Id, string Type, LiveNode Root);

/// <summary>One Una node. Null properties are left out of the JSON.</summary>
/// <param name="C">Class list, space separated.</param>
/// <param name="T">Text, as runs.</param>
/// <param name="Fs">Explicit font size.</param>
/// <param name="F">Explicit font id (2 = Font Awesome).</param>
/// <param name="Tx">Explicit text offset (x, y).</param>
/// <param name="W">Explicit width.</param>
/// <param name="H">Explicit height.</param>
/// <param name="Mw">Explicit max text width.</param>
/// <param name="Col">Explicit text color.</param>
/// <param name="Out">Explicit text outline color.</param>
/// <param name="Bg">Explicit background color.</param>
/// <param name="Op">Explicit opacity.</param>
/// <param name="Gap">Explicit gap between children.</param>
/// <param name="Pad">Explicit padding: top, right, bottom, left.</param>
/// <param name="Ic">Game icon id.</param>
/// <param name="Bmp">Bitmap font (GFD) icon id.</param>
/// <param name="Uld">ULD part: "path:partsId:partId".</param>
/// <param name="Ico">Explicit image (icon) color.</param>
/// <param name="Iy">Explicit image offset (y).</param>
/// <param name="Pv">Progress bar fill, 0..1.</param>
/// <param name="Rtl">Progress bar fills right to left.</param>
/// <param name="Tip">Tooltip.</param>
/// <param name="I">Has click/hover listeners: the page forwards inputs on this node.</param>
/// <param name="D">Disabled.</param>
/// <param name="N">Visible children, in sort order. <see cref="Ix"/> is each child's index in ChildNodes.</param>
/// <param name="Ix">This node's index in its parent's ChildNodes (the input path).</param>
internal sealed record LiveNode(
    string?                  C   = null,
    IReadOnlyList<LiveRun>?  T   = null,
    int?                     Fs  = null,
    uint?                    F   = null,
    float[]?                 Tx  = null,
    float?                   W   = null,
    float?                   H   = null,
    float?                   Mw  = null,
    string?                  Col = null,
    string?                  Out = null,
    string?                  Bg  = null,
    float?                   Op  = null,
    float?                   Gap = null,
    float[]?                 Pad = null,
    uint?                    Ic  = null,
    uint?                    Bmp = null,
    string?                  Uld = null,
    string?                  Ico = null,
    float?                   Iy  = null,
    float?                   Pv  = null,
    bool?                    Rtl = null,
    string?                  Tip = null,
    bool?                    I   = null,
    bool?                    D   = null,
    IReadOnlyList<LiveNode>? N   = null,
    int                      Ix  = 0
);

/// <summary>A piece of text: plain text, a game glyph (Private Use Area), a Font Awesome glyph, or a GFD icon.</summary>
/// <param name="S">Text, or the glyph as a one-character string.</param>
/// <param name="K">Kind: null = text, "g" = game glyph, "fa" = Font Awesome, "b" = bitmap (GFD) icon.</param>
/// <param name="B">GFD icon id when <see cref="K"/> is "b".</param>
/// <param name="Col">Text color from the string's color macros.</param>
/// <param name="Out">Outline color from the string's edge color macros.</param>
internal sealed record LiveRun(string? S = null, string? K = null, uint? B = null, string? Col = null, string? Out = null);
