/* Umbra | (c) 2024 by Una              ____ ___        ___.
 * Licensed under the terms of AGPL-3  |    |   \ _____ \_ |__ _______ _____
 *                                     |    |   //     \ | __ \\_  __ \\__  \
 * https://github.com/una-xiv/umbra    |    |  /|  Y Y  \| \_\ \|  | \/ / __ \_
 *                                     |______//__|_|  /____  /|__|   (____  /
 *     Umbra is free software: you can redistribute  \/     \/             \/
 *     it and/or modify it under the terms of the GNU Affero General Public
 *     License as published by the Free Software Foundation, either version 3
 *     of the License, or (at your option) any later version.
 *
 *     Umbra UI is distributed in the hope that it will be useful,
 *     but WITHOUT ANY WARRANTY; without even the implied warranty of
 *     MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *     GNU Affero General Public License for more details.
 */

using System.IO;
using SkiaSharp;

namespace Umbra;

enum FontId : uint
{
    Default = 0,
    Monospace = 1,
    FontAwesome = 2,
    Emphasis = 3,
    WorldMarkers = 4,
}

[Service]
internal sealed class UmbraFonts
{
    [ConfigVariable("Font.Default.Name")]
    private static string DefaultFont { get; set; } = "Dalamud Default";

    [ConfigVariable("Font.Default.Size")]
    private static float DefaultFontOffset { get; set; } = 0;

    [ConfigVariable("Font.Monospace.Name")]
    private static string MonospaceFont { get; set; } = "Dalamud Monospace";

    [ConfigVariable("Font.Monospace.Size")]
    private static float MonospaceFontOffset { get; set; } = 0;

    [ConfigVariable("Font.Emphasis.Name")]
    private static string EmphasisFont { get; set; } = "Dalamud Default";

    [ConfigVariable("Font.Emphasis.Size")]
    private static float EmphasisFontOffset { get; set; } = 0;

    [ConfigVariable("Font.WorldMarkers.Name")]
    private static string WorldMarkersFont { get; set; } = "Dalamud Default";

    [ConfigVariable("Font.WorldMarkers.Size")]
    private static float WorldMarkersFontOffset { get; set; } = 0;

    private Dictionary<string, FontConfig> FontFamilies { get; } = [];

    public UmbraFonts()
    {
        FontFamilies.Add("Dalamud Default", ResolveFontConfig(
            ["NotoSansCJK-Medium.ttc", "NotoSansCJKsc-Medium.otf", "NotoSansCJKjp-Medium.otf", "NotoSansCJKtc-Medium.otf"],
            ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "Segoe UI", "Arial"]
        ));

        FontFamilies.Add("Dalamud Monospace", ResolveFontConfig(
            ["Inconsolata-Regular.ttf"],
            ["Cascadia Mono", "Consolas", "Courier New"]
        ));

        FontFamilies.Add("Dalamud Icons", ResolveFontConfig(
            ["FontAwesome710FreeSolid.otf", "FontAwesomeFreeSolid.otf"],
            ["Font Awesome 6 Free Solid", "Font Awesome 5 Free Solid", "Segoe UI Symbol", "Arial"]
        ));

        foreach (string name in FontRegistry.GetFontFamilies()) {
            FontFamilies.Add(name, new(false, name));
        }

        ApplyFont((uint)FontId.Default,      DefaultFont,      DefaultFontOffset);
        ApplyFont((uint)FontId.Monospace,    MonospaceFont,    MonospaceFontOffset);
        ApplyFont((uint)FontId.Emphasis,     EmphasisFont,     EmphasisFontOffset);
        ApplyFont((uint)FontId.WorldMarkers, WorldMarkersFont, WorldMarkersFontOffset);

        ConfigManager.CvarChanged += OnCvarChanged;
    }

    public List<string> GetFontFamilies()
    {
        return FontFamilies.Keys.ToList();
    }

    /// <summary>
    /// The font currently chosen for <paramref name="id"/>: a font file path or a system family name, and the size
    /// offset. Used by the WebUI pages to render with the same fonts as Una.
    /// </summary>
    internal (bool IsFile, string Name, float SizeOffset)? Describe(FontId id)
    {
        (string name, float offset) = id switch {
            FontId.Default      => (DefaultFont, DefaultFontOffset),
            FontId.Monospace    => (MonospaceFont, MonospaceFontOffset),
            FontId.Emphasis     => (EmphasisFont, EmphasisFontOffset),
            FontId.WorldMarkers => (WorldMarkersFont, WorldMarkersFontOffset),
            _                   => (string.Empty, 0f),
        };

        return FontFamilies.TryGetValue(name, out FontConfig font) ? (font.IsFile, font.Name, offset) : null;
    }

    private readonly struct FontConfig(bool isFile, string name)
    {
        public bool   IsFile { get; } = isFile;
        public string Name   { get; } = name;
    }

    private static string GetDalamudFontAsset(string name)
    {
        return Path.Combine(
            Framework.DalamudPlugin.DalamudAssetDirectory.FullName,
            "UIRes",
            name
        );
    }

    private static FontConfig ResolveFontConfig(string[] dalamudAssets, string[] fallbackFamilies)
    {
        foreach (var asset in dalamudAssets) {
            var path = GetDalamudFontAsset(asset);

            if (File.Exists(path)) {
                return new(true, path);
            }
        }

        var systemFonts = FontRegistry.GetFontFamilies().ToArray();

        foreach (var family in fallbackFamilies) {
            var installedFamily = systemFonts.FirstOrDefault(
                name => string.Equals(name, family, StringComparison.OrdinalIgnoreCase)
            );

            if (installedFamily != null) {
                return new(false, installedFamily);
            }
        }

        return new(false, SKTypeface.Default.FamilyName);
    }

    private void OnCvarChanged(string name)
    {
        switch (name) {
            case "Font.Default.Name" or "Font.Default.Size":
                ApplyFont((uint)FontId.Default, DefaultFont, DefaultFontOffset);
                break;
            case "Font.Monospace.Name" or "Font.Monospace.Size":
                ApplyFont((uint)FontId.Monospace, MonospaceFont, MonospaceFontOffset);
                break;
            case "Font.Emphasis.Name" or "Font.Emphasis.Size":
                ApplyFont((uint)FontId.Emphasis, EmphasisFont, EmphasisFontOffset);
                break;
            case "Font.WorldMarkers.Name" or "Font.WorldMarkers.Size":
                ApplyFont((uint)FontId.WorldMarkers, WorldMarkersFont, WorldMarkersFontOffset);
                break;
        }
    }

    private void ApplyFont(uint fontId, string name, float sizeOffset)
    {
        if (!FontFamilies.TryGetValue(name, out var font)) return;

        if (font.IsFile) {
            FontRegistry.SetNativeFontFamily(fontId, new FileInfo(font.Name), sizeOffset);
        } else {
            FontRegistry.SetNativeFontFamily(fontId, font.Name, sizeOffset);
        }
    }
}
