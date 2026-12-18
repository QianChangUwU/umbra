namespace Umbra.WebUi.Popups;

/// <summary>What the popup window shows. Pushed on <see cref="WebUiContracts.ChannelPopup"/>.</summary>
/// <param name="Seq">Changes with every opened popup; size reports and clicks carry it back.</param>
/// <param name="Edge">"top" / "bottom" when attached to a stretched toolbar, else "floating".</param>
/// <param name="Pad">Transparent margin around the box for the shadow; clicks there go to the game.</param>
/// <param name="Menu">A menu (MenuPopup); at most one of Menu and Gearsets is set. Both null: nothing shown.</param>
/// <param name="Gearsets">The gearset switcher.</param>
/// <param name="Volume">The volume mixer.</param>
internal sealed record PopupContent(
    int             Seq,
    string          Edge,
    bool            Rounded,
    bool            Shadow,
    PopupPad        Pad,
    MenuContent?    Menu,
    GearsetContent? Gearsets = null,
    VolumeContent?  Volume   = null,
    WeatherContent?   Weather   = null,
    CompanionContent? Companion = null
)
{
    public static PopupContent From(int seq, string edge, bool rounded, bool shadow, PopupPad pad, PopupBody? body) =>
        new(seq, edge, rounded, shadow, pad, body?.Menu, body?.Gearsets, body?.Volume, body?.Weather, body?.Companion);
}

/// <summary>What a popup with a WebUI version shows; see <see cref="Umbra.Widgets.WidgetPopup.BuildWebUiBody"/>.</summary>
internal sealed record PopupBody(MenuContent? Menu = null, GearsetContent? Gearsets = null, VolumeContent? Volume = null, WeatherContent? Weather = null, CompanionContent? Companion = null);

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

/// <summary>The volume mixer (VolumeWidgetPopup). Values are read from the game config on every snapshot.</summary>
/// <param name="Presets">Preset buttons, or empty when presets are hidden.</param>
/// <param name="PresetName">Name of the active preset, or null when none is active.</param>
/// <param name="Step">Slider step (1–25).</param>
/// <param name="Options">Music options, or null when hidden.</param>
internal sealed record VolumeContent(
    IReadOnlyList<VolumePresetButton> Presets,
    string?                           PresetName,
    string                            RenameLabel,
    IReadOnlyList<VolumeChannel>      Channels,
    int                               Step,
    IReadOnlyList<VolumeOption>?      Options
);

internal sealed record VolumePresetButton(string Id, uint Icon, bool Active);

/// <param name="MuteIcon">FontAwesome code point of the mute button (reflects muted / off / low / high).</param>
/// <param name="Separated">Draw a separator after this channel (after Master).</param>
internal sealed record VolumeChannel(string Id, string Name, int Value, bool Muted, uint MuteIcon, bool Bg, uint BgIcon, string BgTooltip, bool Separated);

internal sealed record VolumeOption(string Id, string Label, string? Description, bool Value);

/// <summary>The weather forecast (WeatherWidgetPopup).</summary>
/// <param name="Color">Dominant color of the current weather icon ("#rrggbb"), tints the background.</param>
internal sealed record WeatherContent(uint Icon, string Name, string Zone, string Color, IReadOnlyList<WeatherItem> Items);

internal sealed record WeatherItem(uint Icon, string Name, string Time);

/// <summary>The chocobo companion (CompanionPopup).</summary>
/// <param name="Info">Level and experience below level 20, else null.</param>
/// <param name="Foods">Food buttons, or null when hidden.</param>
internal sealed record CompanionContent(
    string                         Name,
    string?                        Info,
    string                         TimeLeft,
    IReadOnlyList<CompanionButton> Stances,
    IReadOnlyList<CompanionButton>? Foods,
    IReadOnlyList<CompanionAction> Actions
);

/// <param name="Active">The current stance.</param>
/// <param name="Usable">Can be used now (stance can be set / food is in the inventory).</param>
/// <param name="Count">Food in the inventory, else null.</param>
internal sealed record CompanionButton(string Path, uint Icon, string Tooltip, bool Active, bool Usable, int? Count = null);

internal sealed record CompanionAction(string Path, string Label, bool Disabled);
