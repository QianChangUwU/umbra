namespace Umbra.WebUi.Popups;

/// <summary>What the popup window shows. Pushed on <see cref="WebUiContracts.ChannelPopup"/>.</summary>
/// <param name="Seq">Changes with every opened popup; size reports and clicks carry it back.</param>
/// <param name="Edge">"top" / "bottom" when attached to a stretched toolbar, else "floating".</param>
/// <param name="Pad">Transparent margin around the box for the shadow; clicks there go to the game.</param>
/// <param name="Menu">A menu (MenuPopup); at most one of Menu and Gearsets is set. Both null: nothing shown.</param>
/// <param name="Gearsets">The gearset switcher.</param>
internal sealed record PopupContent(int Seq, string Edge, bool Rounded, bool Shadow, PopupPad Pad, MenuContent? Menu, GearsetContent? Gearsets = null);

/// <summary>What a popup with a WebUI version shows; see <see cref="Umbra.Widgets.WidgetPopup.BuildWebUiBody"/>.</summary>
internal sealed record PopupBody(MenuContent? Menu = null, GearsetContent? Gearsets = null);

internal sealed record PopupPad(int Left, int Top, int Right, int Bottom);

internal sealed record MenuContent(int FontSize, int Spacing, bool Desaturate, IReadOnlyList<MenuEntry> Items);

/// <param name="Kind">button, separator, header or group.</param>
/// <param name="Path">Index path ("3", "2.1"), how a click finds the item again.</param>
internal sealed record MenuEntry(
    string                   Kind,
    string                   Path,
    string?                  Label        = null,
    string?                  AltText      = null,
    MenuIcon?                Icon         = null,
    string?                  TextColor    = null,
    string?                  AltTextColor = null,
    string?                  IconColor    = null,
    bool?                    Selected     = null,
    bool?                    Disabled     = null,
    IReadOnlyList<MenuEntry>? Items       = null
);

/// <param name="Kind">gameIcon, faIcon, glyph or bitmapIcon (as the icon picker), or uld.</param>
/// <param name="Uld">For uld: "&lt;uld path&gt;:&lt;parts id&gt;:&lt;part index&gt;", e.g. "ui/uld/Character:13:2".</param>
internal sealed record MenuIcon(string Kind, uint Value, string? Uld = null);

// ---- Gearset switcher (classic: GearsetSwitcherPopup) ----

/// <param name="Role">Role of the equipped gearset for the background tint (tank, healer, melee, ranged, caster, crafter, gatherer), or null.</param>
internal sealed record GearsetContent(
    GearsetHeader?               Header,
    string?                      Role,
    bool                         GradientBackground,
    bool                         GradientButtons,
    string                       GradientType,
    bool                         RoleScrolling,
    int                          ButtonWidth,
    int                          ButtonHeight,
    IReadOnlyList<GearsetColumn> Columns
);

internal sealed record GearsetHeader(MenuIcon? Icon, string Name, string Info, string ItemLevel, IReadOnlyList<GearsetHeaderButton> Buttons);

internal sealed record GearsetHeaderButton(string Path, MenuIcon Icon, string Tooltip, bool Disabled);

internal sealed record GearsetColumn(IReadOnlyList<GearsetGroup> Groups);

/// <param name="MaxVisible">With role scrolling: rows shown before the list scrolls.</param>
internal sealed record GearsetGroup(string Role, string? Title, int MaxVisible, IReadOnlyList<GearsetButton> Items);

/// <param name="Xp">Experience towards the next level, 0–1; null at max level (no bar).</param>
internal sealed record GearsetButton(
    string    Path,
    string    Role,
    MenuIcon? Icon,
    string    Name,
    string    Level,
    string    ItemLevel,
    bool      Active,
    bool      Capped,
    bool      Meister,
    float?    Xp
);
