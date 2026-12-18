using System.Text;

namespace Umbra.WebUi.Internal;

/// <summary>
/// Umbra's named theme colors as CSS custom properties, so the pages follow the active color theme.
/// "Window.TitlebarCloseButtonHover" becomes <c>--umbra-c-window-titlebar-close-button-hover</c>; the page's
/// own variables (<c>--umbra-bg</c>, <c>--umbra-accent</c>, ...) default to these, see UI/src/styles/umbra.css.
/// </summary>
internal static class ThemeTokens
{
    // Only theme colors. Other named colors (from Una.Drawing or plugins) are not part of the theme.
    private static readonly string[] Prefixes = ["Window.", "Widget.", "Input.", "Misc.", "Role.", "Toolbar."];

    private static readonly Dictionary<string, string> CssNames = [];

    /// <summary>
    /// A cheap fingerprint of the current theme colors, to tell whether a page needs a new snapshot.
    /// </summary>
    public static ulong Fingerprint()
    {
        ulong hash = WebUiService.FollowColorTheme ? 14695981039346656037UL : 1;

        foreach (string name in Color.GetAssignedNames()) {
            if (!IsThemeColor(name)) continue;
            hash = (hash ^ (ulong)name.Length) * 1099511628211UL;
            hash = (hash ^ Color.GetNamedColor(name)) * 1099511628211UL;
        }

        foreach (char c in UmbraColors.GetCurrentProfileName()) hash = (hash ^ c) * 1099511628211UL;

        return hash;
    }

    public static Dictionary<string, string> Snapshot()
    {
        if (!WebUiService.FollowColorTheme) return new() { ["@theme"] = "webui" };

        return SnapshotOf(Color.GetAssignedNames(), Color.GetNamedColor, UmbraColors.GetCurrentProfileName());
    }

    /// <summary>The tokens of a color profile that is not active (the overview page offers every profile).</summary>
    public static Dictionary<string, string> SnapshotOf(string profileName)
    {
        IReadOnlyDictionary<string, uint> colors = UmbraColors.GetProfileColors(profileName) ?? new Dictionary<string, uint>();
        return SnapshotOf(
            Color.GetAssignedNames().Where(colors.ContainsKey).Concat(colors.Keys).Distinct(),
            name => colors.TryGetValue(name, out uint c) ? c : Color.GetNamedColor(name),
            profileName
        );
    }

    private static Dictionary<string, string> SnapshotOf(IEnumerable<string> names, Func<string, uint> colorOf, string profileName)
    {
        Dictionary<string, string> tokens = [];

        foreach (string name in names) {
            if (!IsThemeColor(name)) continue;
            tokens[CssName(name)] = ToCss(colorOf(name));
        }

        // Computed: a readable color on the accent. Light accents (YoRHa Dark's off-white) get the darker of the
        // window text and background; dark or saturated accents keep white.
        uint accent = colorOf("Window.AccentColor");
        tokens["--umbra-c-on-accent"] = Luminance(accent) > 0.5
            ? ToCss(Darker(colorOf("Window.Text"), colorOf("Window.Background")) | 0xFF000000)
            : "rgb(255, 255, 255)";

        // Not a color: the active color theme as a slug ("YoRHa Dark (built-in)" -> "yorha-dark"), set on <html> as
        // data-umbra-theme so WebUI styles can add theme-specific touches. See lib/theme.ts.
        tokens["@theme"] = ThemeSlug(profileName);

        return tokens;
    }

    internal static string ThemeSlug(string name)
    {
        StringBuilder sb = new();
        foreach (char c in name.Replace("(built-in)", "", StringComparison.Ordinal).Trim().ToLowerInvariant()) {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return sb.ToString().TrimEnd('-');
    }

    private static double Luminance(uint color)
    {
        static double Channel(uint v)
        {
            double c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color & 0xFF) + 0.7152 * Channel((color >> 8) & 0xFF) + 0.0722 * Channel((color >> 16) & 0xFF);
    }

    private static uint Darker(uint a, uint b) => Luminance(a) <= Luminance(b) ? a : b;

    private static bool IsThemeColor(string name)
    {
        foreach (string prefix in Prefixes) {
            if (name.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    internal static string CssName(string name)
    {
        if (CssNames.TryGetValue(name, out string? css)) return css;

        StringBuilder sb = new("--umbra-c-");

        for (int i = 0; i < name.Length; i++) {
            char c = name[i];

            if (c == '.') {
                sb.Append('-');
            } else if (char.IsUpper(c)) {
                if (i > 0 && name[i - 1] != '.') sb.Append('-');
                sb.Append(char.ToLowerInvariant(c));
            } else {
                sb.Append(c);
            }
        }

        return CssNames[name] = sb.ToString();
    }

    /// <summary>Umbra colors are ImGui order, 0xAABBGGRR.</summary>
    internal static string ToCss(uint color)
    {
        uint r = color & 0xFF, g = (color >> 8) & 0xFF, b = (color >> 16) & 0xFF, a = (color >> 24) & 0xFF;
        if (a == 0xFF) return $"rgb({r}, {g}, {b})";

        // Una draws through premultiplied textures that are blended as straight alpha, so a translucent color
        // shows as c·a² over the background: darker than the same rgba in CSS. Premultiplying once here gives
        // the classic look (O-41).
        return $"rgba({r * a / 255}, {g * a / 255}, {b * a / 255}, {a / 255f:0.###})";
    }
}
