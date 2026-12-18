using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.WebView;
using Umbra.Widgets.System;
using Umbra.Windows.GameIconPicker;

namespace Umbra.WebUi.Pickers;

/// <summary>
/// Lists the icon pickers choose from, served as JSON at <c>data/&lt;name&gt;.json</c> so pages fetch them only
/// when a picker opens, and the browser caches them:
/// <c>fa-icons</c>, <c>glyphs</c>, <c>bitmap-icons</c> (<see cref="IconList"/>) and <c>game-icons</c> (<see cref="GameIconCategories"/>).
/// </summary>
internal static class PickerData
{
    /// <param name="Value">The enum value: FontAwesome or game glyph codepoint, or bitmap icon id.</param>
    /// <param name="Terms">Extra search words (FontAwesome only).</param>
    internal sealed record PickerIcon(uint Value, string Name, string? Terms = null);

    internal sealed record IconList(IReadOnlyList<PickerIcon> Icons);

    /// <param name="Ranges">Inclusive [first, last] icon id ranges, as in the classic picker.</param>
    internal sealed record GameIconCategory(string Id, string Label, IReadOnlyList<uint[]> Ranges);

    internal sealed record GameIconCategories(IReadOnlyList<GameIconCategory> Categories);

    /// <param name="Terms">Tags, space separated, for the search box.</param>
    /// <param name="Deprecated">The deprecation notice, when the widget is deprecated.</param>
    internal sealed record WidgetEntry(string Id, string Name, string Description, string Terms, string? Deprecated);

    internal sealed record WidgetCatalog(IReadOnlyList<WidgetEntry> Widgets);

    private static readonly ConcurrentDictionary<string, byte[]?> Cache = new(StringComparer.Ordinal);

    public static ValueTask<WebResourceResponse?> HandleAsync(WebResourceRequest request, CancellationToken ct)
    {
        string  name = request.Path.Trim('/');
        // Widgets come and go with Umbra plugins, so that list is built on every request (it is small).
        byte[]? json = name == "widgets.json" ? BuildWidgets() : Cache.GetOrAdd(name, Build);
        return ValueTask.FromResult(json is null ? null : new WebResourceResponse(json, "application/json", 200, "no-cache"));
    }

    /// <summary>Builds the widget list once off the framework thread, so the first "Add widget" is not slow.</summary>
    public static void WarmUp() => BuildWidgets();

    private static byte[] BuildWidgets() => JsonSerializer.SerializeToUtf8Bytes(new WidgetCatalog(
        Framework.Service<WidgetManager>().GetWidgetInfoList()
            .OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(w => new WidgetEntry(w.Id, w.Name, w.Description, string.Join(' ', w.Tags),
                w.IsDeprecated ? w.DeprecatedMessage : null))
            .ToList()
    ), WebUiJson.Default.WidgetCatalog);

    private static byte[]? Build(string name) => name switch {
        "fa-icons.json" => JsonSerializer.SerializeToUtf8Bytes(new IconList(
            Enum.GetValues<FontAwesomeIcon>()
                .Where(i => i != FontAwesomeIcon.None)
                .Distinct()
                .Select(i => new PickerIcon((uint)i, i.ToString(), string.Join(' ', i.GetSearchTerms())))
                .ToList()
        ), WebUiJson.Default.IconList),

        "glyphs.json" => JsonSerializer.SerializeToUtf8Bytes(new IconList(
            Enum.GetValues<SeIconChar>()
                .Distinct()
                .Select(i => new PickerIcon((uint)i, i.ToString()))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList()
        ), WebUiJson.Default.IconList),

        "bitmap-icons.json" => JsonSerializer.SerializeToUtf8Bytes(new IconList(
            Enum.GetValues<BitmapFontIcon>()
                .Where(i => i != BitmapFontIcon.None)
                .Distinct()
                .Select(i => new PickerIcon((uint)i, i.ToString()))
                .ToList()
        ), WebUiJson.Default.IconList),

        // Labels depend on the language, so this one is not cached in the browser ("no-cache" revalidates).
        "game-icons.json" => JsonSerializer.SerializeToUtf8Bytes(new GameIconCategories(
            GameIconPickerWindow.Categories
                .Select(c => new GameIconCategory(c.Key, I18N.Translate("Window.IconPicker.Category." + c.Key),
                    c.Value.Where(r => r.Item2 >= r.Item1 && r.Item2 > 0).Select(r => new[] { r.Item1, r.Item2 }).ToList()))
                .ToList()
        ), WebUiJson.Default.GameIconCategories),

        _ => null,
    };

    /// <summary>Forgets cached lists, e.g. after the language changed.</summary>
    public static void Invalidate() => Cache.Clear();
}
