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
        ulong hash = 14695981039346656037UL;

        foreach (string name in Color.GetAssignedNames()) {
            if (!IsThemeColor(name)) continue;
            hash = (hash ^ (ulong)name.Length) * 1099511628211UL;
            hash = (hash ^ Color.GetNamedColor(name)) * 1099511628211UL;
        }

        return hash;
    }

    public static Dictionary<string, string> Snapshot()
    {
        Dictionary<string, string> tokens = [];

        foreach (string name in Color.GetAssignedNames()) {
            if (!IsThemeColor(name)) continue;
            tokens[CssName(name)] = ToCss(Color.GetNamedColor(name));
        }

        return tokens;
    }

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
