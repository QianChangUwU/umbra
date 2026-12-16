using System.Text.Json.Serialization;

namespace Umbra.WebUi.Forms;

// Wire format of a settings form, rendered generically by Umbra/UI/src/forms. Keep in sync with forms/types.ts.

internal sealed record FormState(string Id, IReadOnlyList<FormGroup> Groups);

/// <summary>A heading in the form's sidebar. <see cref="Title"/> null means no heading is shown.</summary>
internal sealed record FormGroup(string Id, string? Title, IReadOnlyList<FormPage> Pages);

internal sealed record FormPage(string Id, string Title, IReadOnlyList<FormField> Fields, string? Description = null);

internal sealed record FormOption(string Value, string Label);

internal sealed record FormField(
    string Id,
    FormFieldKind Kind,
    string Label,
    string? Description,
    object? Value,
    bool IsDefault,
    bool RequiresRestart = false,
    float? Min = null,
    float? Max = null,
    float? Step = null,
    IReadOnlyList<FormOption>? Options = null,
    string? Section = null,
    int? MaxLength = null,
    bool Scripting = false,
    IReadOnlyList<FormAction>? Actions = null
);

/// <summary>A button on an <see cref="FormFieldKind.Action"/> field.</summary>
/// <param name="Style">"primary", "danger" or null.</param>
/// <param name="Confirm">If set, the page asks for confirmation with this text first.</param>
/// <param name="Prompt">If set, the page asks for a line of text (this is the placeholder) and sends it along.</param>
internal sealed record FormAction(string Id, string Label, string? Style = null, string? Confirm = null, string? Prompt = null);

/// <summary>
/// Sent as the names below; forms/types.ts matches on them. <see cref="FormField.Section"/> groups fields under a
/// heading within a page. Value types: toggle bool, select string, integer/float number, text string,
/// color uint in ImGui order (0xAABBGGRR), gameIcon/faIcon/glyph/bitmapIcon the numeric id or codepoint.
/// </summary>
internal enum FormFieldKind
{
    [JsonStringEnumMemberName("toggle")]     Toggle,
    [JsonStringEnumMemberName("select")]     Select,
    [JsonStringEnumMemberName("integer")]    Integer,
    [JsonStringEnumMemberName("float")]      Float,
    [JsonStringEnumMemberName("text")]       Text,
    [JsonStringEnumMemberName("color")]      Color,
    [JsonStringEnumMemberName("gameIcon")]   GameIcon,
    [JsonStringEnumMemberName("faIcon")]     FaIcon,
    [JsonStringEnumMemberName("glyph")]      Glyph,
    [JsonStringEnumMemberName("bitmapIcon")] BitmapIcon,
    /// <summary>Buttons only (<see cref="FormField.Actions"/>); has no value.</summary>
    [JsonStringEnumMemberName("action")]     Action,
}

/// <summary>
/// Supplies one form to the WebUI. Implementations convert page input into their own value types and
/// raise <see cref="Changed"/> whenever any value changes, including changes made outside the form.
/// </summary>
internal interface IFormSource : IDisposable
{
    string Id { get; }

    event Action? Changed;

    FormState Build();

    /// <summary>Applies a value sent by the page. Returns false if the field or value is not accepted.</summary>
    bool Set(string fieldId, System.Text.Json.JsonElement value);

    bool Reset(string fieldId);

    /// <summary>Runs a button of an action field. <paramref name="text"/> is the prompt's answer, if it has one.</summary>
    bool Invoke(string fieldId, string actionId, string? text) => false;
}
