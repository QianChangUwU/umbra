using System.Text.Json.Serialization;
using Umbra.WebUi.Forms;
using Umbra.WebUi.Pickers;
using Umbra.WebUi.Widgets;

namespace Umbra.WebUi;

/// <summary>
/// Source-generated JSON for everything Umbra pushes to the pages. Reflection-based serialization costs
/// tens of milliseconds on first use, which would land as a stall when a window first opens.
/// camelCase names, enums as camelCase strings, nulls omitted: what the frontend types expect.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true
)]
[JsonSerializable(typeof(FormState))]
[JsonSerializable(typeof(SettingsTabsState))]
[JsonSerializable(typeof(Umbra.WebUi.Toolbar.ToolbarState))]
[JsonSerializable(typeof(WidgetEditorState))]
[JsonSerializable(typeof(PickerData.IconList))]
[JsonSerializable(typeof(PickerData.WidgetCatalog))]
[JsonSerializable(typeof(PickerData.GameIconCategories))]
[JsonSerializable(typeof(ScriptHelpData.ScriptHelpSnapshot))]
[JsonSerializable(typeof(Popups.PopupContent))]
[JsonSerializable(typeof(Bars.LiveToolbar))]
[JsonSerializable(typeof(Bars.ToolbarCssState))]
[JsonSerializable(typeof(List<Bars.LiveFont>))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class WebUiJson : JsonSerializerContext;

internal sealed record SettingsTabsState(string Version, IReadOnlyList<SettingsTab> Tabs, SettingsTabFocus? Focus);

/// <param name="Form">The form shown in place of the classic module; null while it only exists in the classic window.</param>
internal sealed record SettingsTab(string Id, string Name, string? Form, string? View = null);

/// <summary>A request to show a tab; <see cref="Seq"/> changes with every request so the page applies it again.</summary>
internal sealed record SettingsTabFocus(string Tab, int Seq);
