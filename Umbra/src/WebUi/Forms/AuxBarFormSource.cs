using System.Reflection;
using System.Text.Json;
using Umbra.AuxBar;

namespace Umbra.WebUi.Forms;

/// <summary>
/// Settings of every aux bar, one page per bar (page id = bar id). The toolbar page shows the page of the
/// selected bar next to its widget column. Mirrors the "aux-config" template of the classic module.
/// </summary>
internal sealed class AuxBarFormSource : IFormSource
{
    private enum Kind { Toggle, Integer, Text, Select }

    private static readonly string[] AlignX = ["Left", "Center", "Right"];
    private static readonly string[] AlignY = ["Top", "Center", "Bottom"];
    private static readonly string[] Keys   = ["None", "Shift", "Ctrl", "Alt"];

    // (property, translation key, kind, section key, choices, min)
    private static readonly (string Prop, string Key, Kind Kind, string? Section, string[]? Choices, int? Min)[] Fields = [
        ("IsEnabled",              "Aux.Enabled",                Kind.Toggle,  null,                     null,   null),
        ("Name",                   "Aux.Name",                   Kind.Text,    null,                     null,   null),
        ("XPos",                   "Aux.XPosition",              Kind.Integer, "Aux.Positioning",        null,   null),
        ("YPos",                   "Aux.YPosition",              Kind.Integer, "Aux.Positioning",        null,   null),
        ("XAlign",                 "Aux.XAlign",                 Kind.Select,  "Aux.Positioning",        AlignX, null),
        ("YAlign",                 "Aux.YAlign",                 Kind.Select,  "Aux.Positioning",        AlignY, null),
        ("IsVertical",             "Aux.Vertical",               Kind.Toggle,  "Aux.Appearance",         null,   null),
        ("Decorate",               "Aux.Decorate",               Kind.Toggle,  "Aux.Appearance",         null,   null),
        ("EnableShadow",           "Aux.EnableShadow",           Kind.Toggle,  "Aux.Appearance",         null,   null),
        ("RoundedCorners",         "Aux.RoundedCorners",         Kind.Toggle,  "Aux.Appearance",         null,   null),
        ("ItemSpacing",            "Aux.ItemSpacing",            Kind.Integer, "Aux.Appearance",         null,   null),
        ("Width",                  "Aux.Width",                  Kind.Integer, "Aux.Appearance",         null,   0),
        ("WidgetContentAlignment", "Aux.WidgetContentAlignment", Kind.Select,  "Aux.Appearance",         AlignX, null),
        ("EnableAutoHide",         "Aux.EnableAutoHide",         Kind.Toggle,  "Aux.AutoHide",           null,   null),
        ("HideInCutscenes",        "Aux.HideInCutscenes",        Kind.Toggle,  "Aux.Visibility",         null,   null),
        ("HideInPvP",              "Aux.HideInPvP",              Kind.Toggle,  "Aux.Visibility",         null,   null),
        ("HideInDuty",             "Aux.HideInDuty",             Kind.Toggle,  "Aux.Visibility",         null,   null),
        ("HideInCombat",           "Aux.HideInCombat",           Kind.Toggle,  "Aux.Visibility",         null,   null),
        ("HideIfUnsheathed",       "Aux.HideIfUnsheathed",       Kind.Toggle,  "Aux.Visibility",         null,   null),
        ("IsConditionallyVisible", "Aux.ConditionalVisibility",  Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
        ("HoldKey",                "Aux.HoldKey",                Kind.Select,  "Aux.ConditionalVisibility", Keys, null),
        ("ShowInCutscene",         "Aux.ShowInCutscene",         Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
        ("ShowInGPose",            "Aux.ShowInGPose",            Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
        ("ShowInInstance",         "Aux.ShowInInstance",         Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
        ("ShowInCombat",           "Aux.ShowInCombat",           Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
        ("ShowUnsheathed",         "Aux.ShowUnsheathed",         Kind.Toggle,  "Aux.ConditionalVisibility", null, null),
    ];

    private static readonly AuxBarConfig Defaults = new();

    private readonly AuxBarManager _auxBars = Framework.Service<AuxBarManager>();

    public string Id => "auxbars";

    public event Action? Changed;

    public AuxBarFormSource()
    {
        _auxBars.AuxBarCreated += OnBarEvent;
        _auxBars.AuxBarDeleted += OnBarEvent;
    }

    public void Dispose()
    {
        _auxBars.AuxBarCreated -= OnBarEvent;
        _auxBars.AuxBarDeleted -= OnBarEvent;
    }

    private void OnBarEvent(AuxBarConfig? _) => Changed?.Invoke();

    public FormState Build()
    {
        List<FormPage> pages = _auxBars.All.Select(bar => new FormPage(bar.Id, bar.Name, Fields.Select(f => {
            object? value    = Property(f.Prop).GetValue(bar);
            object? fallback = Property(f.Prop).GetValue(Defaults);
            string  key      = $"Settings.WidgetsModule.{f.Key}";

            return new FormField(
                $"{bar.Id}/{f.Prop}",
                f.Kind switch {
                    Kind.Toggle  => FormFieldKind.Toggle,
                    Kind.Integer => FormFieldKind.Integer,
                    Kind.Text    => FormFieldKind.Text,
                    _            => FormFieldKind.Select,
                },
                I18N.Translate($"{key}.Name"),
                I18N.Has($"{key}.Description") ? I18N.Translate($"{key}.Description") : null,
                value,
                Equals(value, fallback) || f.Prop is "Name" or "IsEnabled",
                Min: f.Min,
                Options: f.Choices?.Select(c => new FormOption(c, c)).ToList(),
                Section: f.Section is null ? null : I18N.Translate($"Settings.WidgetsModule.{f.Section}"),
                MaxLength: f.Kind == Kind.Text ? 64 : null
            );
        }).ToList())).ToList();

        return new(Id, [new FormGroup("bars", null, pages)]);
    }

    public bool Set(string fieldId, JsonElement value)
    {
        if (!TryResolve(fieldId, out AuxBarConfig? bar, out var field)) return false;

        object? converted = field.Kind switch {
            Kind.Toggle when value.ValueKind is JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
            Kind.Integer when value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int i) => Math.Max(i, field.Min ?? int.MinValue),
            Kind.Text when value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()) => value.GetString()!.Trim(),
            Kind.Select when value.ValueKind == JsonValueKind.String && field.Choices!.Contains(value.GetString()) => value.GetString(),
            _ => null,
        };

        if (converted is null) return false;

        Property(field.Prop).SetValue(bar, converted);
        _auxBars.Persist();
        Changed?.Invoke();
        return true;
    }

    public bool Reset(string fieldId)
    {
        if (!TryResolve(fieldId, out AuxBarConfig? bar, out var field) || field.Prop is "Name" or "IsEnabled") return false;

        Property(field.Prop).SetValue(bar, Property(field.Prop).GetValue(Defaults));
        _auxBars.Persist();
        Changed?.Invoke();
        return true;
    }

    private bool TryResolve(string fieldId, out AuxBarConfig? bar, out (string Prop, string Key, Kind Kind, string? Section, string[]? Choices, int? Min) field)
    {
        bar   = null;
        field = default;

        int slash = fieldId.IndexOf('/');
        if (slash < 0) return false;

        string barId = fieldId[..slash];
        string prop  = fieldId[(slash + 1)..];

        bar   = _auxBars.All.FirstOrDefault(b => b.Id == barId);
        field = Fields.FirstOrDefault(f => f.Prop == prop);
        return bar is not null && field.Prop is not null;
    }

    private static PropertyInfo Property(string name) => typeof(AuxBarConfig).GetProperty(name)!;
}
