using System.Text.Json;
using Umbra.Markers;
using Umbra.Markers.System;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The "World Markers" settings page: one page per marker type, sorted by name. Mirrors
/// <c>SettingsWindowMarkerSettingsModule</c>: the common options first, the type's own options after them,
/// and nothing but the on/off switch while a marker type is disabled.
/// </summary>
internal sealed class MarkerFormSource : IFormSource
{
    private static readonly string[] CommonIds = ["Enabled", "ShowOnCompass", "FadeDistance", "FadeAttenuation", "MaxVisibleDistance"];

    private readonly WorldMarkerFactoryRegistry _registry = Framework.Service<WorldMarkerFactoryRegistry>();
    private readonly List<WorldMarkerFactory>   _factories;

    public string Id => "markers";

    public event Action? Changed;

    public MarkerFormSource()
    {
        _factories = _registry.GetFactoryIds().Select(_registry.GetFactory).ToList();
        _factories.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        foreach (var factory in _factories) factory.OnConfigValueChanged += OnChanged;
    }

    public void Dispose()
    {
        foreach (var factory in _factories) factory.OnConfigValueChanged -= OnChanged;
    }

    private void OnChanged() => Changed?.Invoke();

    public FormState Build()
    {
        List<FormPage> pages = _factories.Select(BuildPage).ToList();
        return new(Id, [new FormGroup("markers", null, pages)]);
    }

    private static FormPage BuildPage(WorldMarkerFactory factory)
    {
        Dictionary<string, IMarkerConfigVariable> vars = factory.GetConfigVariableList().ToDictionary(v => v.Id);
        List<FormField> fields = [];

        bool enabled = !vars.TryGetValue("Enabled", out var e) || e is not BooleanMarkerConfigVariable b || b.Value;

        foreach (string id in CommonIds) {
            if (!vars.TryGetValue(id, out var v)) continue;
            if (!enabled && id != "Enabled") continue;
            if (ToField(factory, v) is { } field) fields.Add(field);
        }

        if (enabled) {
            foreach (var v in factory.GetConfigVariableList()) {
                if (CommonIds.Contains(v.Id)) continue;
                if (ToField(factory, v) is { } field) fields.Add(field);
            }
        }

        return new(factory.Id, factory.Name, fields, factory.Description);
    }

    private static FormField? ToField(WorldMarkerFactory factory, IMarkerConfigVariable variable)
    {
        string id = $"{factory.Id}/{variable.Id}";

        return variable switch {
            BooleanMarkerConfigVariable b => new(id, FormFieldKind.Toggle, b.Name, b.Description, b.Value, b.Value == b.DefaultValue),
            IntegerMarkerConfigVariable i => new(
                id, FormFieldKind.Integer, i.Name, i.Description, i.Value, i.Value == i.DefaultValue,
                Min: i.MinValue == int.MinValue ? null : i.MinValue,
                Max: i.MaxValue == int.MaxValue ? null : i.MaxValue
            ),
            SelectMarkerConfigVariable s => new(
                id, FormFieldKind.Select, s.Name, s.Description, s.Value, s.Value == s.DefaultValue,
                Options: s.Options.Select(o => new FormOption(o.Key, o.Value)).ToList()
            ),
            _ => null,
        };
    }

    public bool Set(string fieldId, JsonElement value)
    {
        if (!TryFind(fieldId, out var factory, out var variable)) return false;

        switch (variable) {
            case BooleanMarkerConfigVariable when value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                factory.SetConfigValue(variable.Id, value.GetBoolean());
                return true;
            case IntegerMarkerConfigVariable i when value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double d):
                factory.SetConfigValue(variable.Id, (int)Math.Clamp(Math.Round(d), i.MinValue, i.MaxValue));
                return true;
            case SelectMarkerConfigVariable s when value.ValueKind == JsonValueKind.String && s.Options.ContainsKey(value.GetString()!):
                factory.SetConfigValue(variable.Id, value.GetString()!);
                return true;
            default:
                return false;
        }
    }

    public bool Reset(string fieldId)
    {
        if (!TryFind(fieldId, out var factory, out var variable)) return false;

        switch (variable) {
            case BooleanMarkerConfigVariable b: factory.SetConfigValue(b.Id, b.DefaultValue); return true;
            case IntegerMarkerConfigVariable i: factory.SetConfigValue(i.Id, i.DefaultValue); return true;
            case SelectMarkerConfigVariable s:  factory.SetConfigValue(s.Id, s.DefaultValue); return true;
            default:                            return false;
        }
    }

    private bool TryFind(string fieldId, out WorldMarkerFactory factory, out IMarkerConfigVariable variable)
    {
        factory  = null!;
        variable = null!;

        int slash = fieldId.IndexOf('/');
        if (slash < 0) return false;

        string factoryId = fieldId[..slash];
        string varId     = fieldId[(slash + 1)..];

        var f = _factories.FirstOrDefault(x => x.Id == factoryId);
        var v = f?.GetConfigVariableList().FirstOrDefault(x => x.Id == varId);
        if (f is null || v is null) return false;

        factory  = f;
        variable = v;
        return true;
    }
}
