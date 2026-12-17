using System.Text.Json;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The "General" settings page: every config variable that has a translated name, grouped by category and
/// subcategory. Mirrors <c>SettingsWindowCvarModule</c>, including which variables it can show.
/// </summary>
internal sealed class CvarFormSource : IFormSource
{
    public string Id => "cvars";

    public event Action? Changed;

    public CvarFormSource()
    {
        ConfigManager.CvarChanged += OnCvarChanged;
    }

    public void Dispose()
    {
        ConfigManager.CvarChanged -= OnCvarChanged;
    }

    private void OnCvarChanged(string _) => Changed?.Invoke();

    public FormState Build()
    {
        List<FormGroup> groups = [];

        foreach ((string category, Dictionary<string, List<Cvar>> subCategories) in ConfigManager.GetVariablesTree()) {
            List<FormPage> pages = [];

            foreach ((string subCategory, List<Cvar> cvars) in subCategories) {
                List<FormField> fields = cvars.Select(ToField).OfType<FormField>().ToList();
                if (fields.Count == 0) continue;

                pages.Add(new(
                    $"{category}.{subCategory}",
                    I18N.Translate(subCategory == "General" ? $"CVAR.Group.{subCategory}" : $"CVAR.SubGroup.{subCategory}"),
                    fields
                ));
            }

            if (pages.Count > 0) {
                groups.Add(new(category, category == "General" ? null : I18N.Translate($"CVAR.Group.{category}"), pages));
            }
        }

        return new(Id, groups);
    }

    private static FormField? ToField(Cvar cvar)
    {
        // Shown with the WebUI theme on the "Interface style" tab (WebThemeFormSource); the classic window still lists it.
        if (cvar.Id == "WebUi.FollowColorTheme") return null;

        string  label = I18N.Translate($"CVAR.{cvar.Id}.Name");
        string? desc  = I18N.Has($"CVAR.{cvar.Id}.Description") ? I18N.Translate($"CVAR.{cvar.Id}.Description") : null;
        bool    isDef = cvar.Value is null || cvar.Value.Equals(cvar.Default);

        return cvar switch {
            { Default: bool } => new(cvar.Id, FormFieldKind.Toggle, label, desc, cvar.Value ?? cvar.Default, isDef, cvar.RequiresRestart),
            { Default: string, Options.Count: > 0 } => new(
                cvar.Id, FormFieldKind.Select, label, desc, cvar.Value ?? cvar.Default, isDef, cvar.RequiresRestart,
                Options: cvar.Options!.Select(o => new FormOption(o, o)).ToList()
            ),
            { Default: int, Min: not null, Max: not null } => new(
                cvar.Id, FormFieldKind.Integer, label, desc, cvar.Value ?? cvar.Default, isDef, cvar.RequiresRestart,
                cvar.Min, cvar.Max, cvar.Step
            ),
            { Default: float, Min: not null, Max: not null } => new(
                cvar.Id, FormFieldKind.Float, label, desc, cvar.Value ?? cvar.Default, isDef, cvar.RequiresRestart,
                cvar.Min, cvar.Max, cvar.Step
            ),
            _ => null,
        };
    }

    public bool Set(string fieldId, JsonElement value)
    {
        Cvar? cvar = ConfigManager.GetCvar(fieldId);
        if (cvar is null) return false;

        object? converted = cvar.Default switch {
            bool when value.ValueKind is JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
            string when value.ValueKind == JsonValueKind.String && cvar.Options?.Contains(value.GetString()!) == true => value.GetString(),
            int when value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double i)
                => (int)Math.Clamp(Math.Round(i), cvar.Min ?? int.MinValue, cvar.Max ?? int.MaxValue),
            float when value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double f)
                => (float)Math.Clamp(f, cvar.Min ?? float.MinValue, cvar.Max ?? float.MaxValue),
            _ => null,
        };

        if (converted is null) return false;

        ConfigManager.Set(cvar.Id, converted);
        return true;
    }

    public bool Reset(string fieldId)
    {
        Cvar? cvar = ConfigManager.GetCvar(fieldId);
        if (cvar is null) return false;

        ConfigManager.Set(cvar.Id, cvar.Default);
        return true;
    }
}
