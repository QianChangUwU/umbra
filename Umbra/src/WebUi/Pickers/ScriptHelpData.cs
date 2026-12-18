using System.Text.Json;
using Umbra.Game.Script;
using Umbra.Game.Script.Filters;

namespace Umbra.WebUi.Pickers;

/// <summary>
/// Data for the script help dialog (the in-page replacement of <c>ScriptHelpWindow</c>): placeholders with their
/// current values, filter functions and the example texts. Built on the framework thread, because placeholder
/// values are written there.
/// </summary>
internal static class ScriptHelpData
{
    internal sealed record Entry(string Name, string Description, string? Value = null);

    internal sealed record Example(string Title, string Description);

    internal sealed record ScriptHelpSnapshot(
        string           Title,
        string           TabPlaceholders,
        string           TabFunctions,
        string           TabExamples,
        IReadOnlyList<Entry>   Placeholders,
        IReadOnlyList<Entry>   Functions,
        IReadOnlyList<Example> Examples
    );

    private static readonly string[] ExampleKeys = ["Placeholders", "Functions", "Conditionals", "Concatenation"];

    public static JsonElement Build()
    {
        List<Entry> placeholders = PlaceholderRegistry.All
            .Select(p => new Entry($"[{p.Item1}]", p.Item3, p.Item2))
            .OrderBy(e => e.Name, StringComparer.Ordinal)
            .ToList();

        List<Entry> functions = FilterFunctionRegistry.All
            .Select(f => new Entry(f.Key, f.Value))
            .OrderBy(e => e.Name, StringComparer.Ordinal)
            .ToList();

        List<Example> examples = ExampleKeys
            .Select(k => new Example(
                I18N.Translate($"Window.ScriptHelp.Tab.Examples.{k}.Title"),
                I18N.Translate($"Window.ScriptHelp.Tab.Examples.{k}.Description")))
            .ToList();

        ScriptHelpSnapshot snapshot = new(
            I18N.Translate("Window.ScriptHelp.Title"),
            I18N.Translate("Window.ScriptHelp.Tab.Placeholders"),
            I18N.Translate("Window.ScriptHelp.Tab.Functions"),
            I18N.Translate("Window.ScriptHelp.Tab.Examples"),
            placeholders,
            functions,
            examples
        );

        return JsonSerializer.SerializeToElement(snapshot, WebUiJson.Default.ScriptHelpSnapshot);
    }
}
