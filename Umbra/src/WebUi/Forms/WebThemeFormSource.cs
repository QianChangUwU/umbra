using System.Text.Json;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The theme card at the top of the "Interface style" tab (ToolbarCssView): which WebUI theme is stacked on the
/// color theme (none, built-in or a CSS file from WebUI/themes) and whether WebUI follows the Umbra color theme.
/// The files and the overview page are buttons of the view itself (theme.openFolder, theme.export).
/// </summary>
internal sealed class WebThemeFormSource : IFormSource
{
    public const string FormId = "webtheme";

    private const string ThemeCvar  = "WebUi.Theme";
    private const string FollowCvar = "WebUi.FollowColorTheme";

    public string Id => FormId;

    public event Action? Changed;

    public WebThemeFormSource()
    {
        ConfigManager.CvarChanged              += OnCvarChanged;
        Theming.WebUiThemeKit.ThemeListChanged += OnThemeList;
    }

    public void Dispose()
    {
        ConfigManager.CvarChanged              -= OnCvarChanged;
        Theming.WebUiThemeKit.ThemeListChanged -= OnThemeList;
    }

    private void OnCvarChanged(string id)
    {
        if (id is ThemeCvar or FollowCvar) Changed?.Invoke();
    }

    private void OnThemeList() => Changed?.Invoke();

    public FormState Build()
    {
        string current = WebUiService.Theme ?? "";

        List<FormOption> options = [new("", I18N.Translate("WebUi.Theme.None"))];
        foreach (string id in Theming.WebUiThemeKit.BuiltInThemes) {
            options.Add(new($"builtin:{id}", I18N.Translate($"WebUi.Theme.{id}")));
        }
        foreach (string name in Theming.WebUiThemeKit.UserThemeNames()) {
            options.Add(new($"user:{name}", name));
        }
        // A picked file that is gone stays listed, so the select still shows what is set.
        if (current != "" && options.All(o => o.Value != current)) {
            options.Add(new(current, I18N.Translate("WebUi.Theme.Missing", current.Split(':').Last())));
        }

        bool follow = WebUiService.FollowColorTheme;

        return new(Id, [
            new("webtheme", null, [
                new("webtheme", I18N.Translate("WebUi.Theme.Page"), [
                    new($"cvar:{ThemeCvar}", FormFieldKind.Select, I18N.Translate("WebUi.Theme.Name"),
                        I18N.Translate("WebUi.Theme.Description"), current, current == "", Options: options),
                    new($"cvar:{FollowCvar}", FormFieldKind.Toggle, I18N.Translate($"CVAR.{FollowCvar}.Name"),
                        I18N.Translate($"CVAR.{FollowCvar}.Description"), follow, follow),
                ]),
            ]),
        ]);
    }

    public bool Set(string fieldId, JsonElement value)
    {
        switch (fieldId) {
            case $"cvar:{ThemeCvar}" when value.ValueKind == JsonValueKind.String:
                ConfigManager.Set(ThemeCvar, value.GetString()!);
                return true;
            case $"cvar:{FollowCvar}" when value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                ConfigManager.Set(FollowCvar, value.GetBoolean());
                return true;
            default:
                return false;
        }
    }

    public bool Reset(string fieldId)
    {
        switch (fieldId) {
            case $"cvar:{ThemeCvar}":
                ConfigManager.Set(ThemeCvar, "");
                return true;
            case $"cvar:{FollowCvar}":
                ConfigManager.Set(FollowCvar, true);
                return true;
            default:
                return false;
        }
    }
}
