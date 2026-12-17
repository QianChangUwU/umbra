using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiNotification;
using Umbra.Windows.Settings.Components;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The "Appearance" settings page. Mirrors <c>SettingsWindowAppearanceModule</c>: toolbar and popup appearance,
/// fonts, and the color themes (apply, create, import, export, delete, and edit the theme in use).
/// </summary>
internal sealed class AppearanceFormSource : IFormSource
{
    private static readonly (string Cvar, string Key, bool Popup)[] Toggles = [
        ("Toolbar.EnableShadow",              "Settings.AppearanceModule.EnableShadow",                         false),
        ("Toolbar.RoundedCorners",            "Settings.AppearanceModule.RoundedCorners",                       false),
        ("Toolbar.EnableInactiveColors",      "Settings.AppearanceModule.EnableInactiveColors",                 false),
        ("Toolbar.EnableWidgetPopupShadow",   "Settings.AppearanceModule.PopupAppearance.EnableShadow",          true),
        ("Toolbar.EnforceFloatingPopups",     "Settings.AppearanceModule.PopupAppearance.EnforceFloatingPopups", true),
        ("Toolbar.UseRoundedCornersInPopups", "Settings.AppearanceModule.PopupAppearance.UseRoundedCorners",     true),
    ];

    private static readonly (string Cvar, string Key)[] Fonts = [
        ("Font.Default",      "Settings.AppearanceModule.Fonts.Default"),
        ("Font.Monospace",    "Settings.AppearanceModule.Fonts.Monospace"),
        ("Font.Emphasis",     "Settings.AppearanceModule.Fonts.Emphasis"),
        ("Font.WorldMarkers", "Settings.AppearanceModule.Fonts.WorldMarkers"),
    ];

    // Same order as the classic editor (two columns there, one list here).
    private static readonly string[] ColorCategories = ["Misc", "Role", "Window", "Input", "Widget", "Toolbar"];

    // The four "dominant colors" of the simple editor: each derives a whole set of named colors.
    private static readonly (string Id, string Key, string Source, Action<uint> Apply)[] DominantColors = [
        ("windows", "Settings.AppearanceModule.DominantColors.Windows",     "Window.Background",  SimpleColorThemeEditor.OnWindowColorChanged),
        ("widgets", "Settings.AppearanceModule.DominantColors.Widgets",     "Widget.Background",  SimpleColorThemeEditor.OnWidgetsColorChanged),
        ("inputs",  "Settings.AppearanceModule.DominantColors.Inputs",      "Input.Background",   SimpleColorThemeEditor.OnInputsColorChanged),
        ("accent",  "Settings.AppearanceModule.DominantColors.AccentColor", "Window.AccentColor", SimpleColorThemeEditor.OnAccentColorChanged),
    ];

    public string Id => "appearance";

    public event Action? Changed;

    public AppearanceFormSource()
    {
        ConfigManager.CvarChanged         += OnCvarChanged;
        UmbraColors.OnColorProfileAdded   += OnProfileEvent;
        UmbraColors.OnColorProfileRemoved += OnProfileEvent;
        UmbraColors.OnColorProfileChanged += OnProfileEvent;
        Theming.WebUiThemeKit.ThemeListChanged += OnThemeList;
    }

    private void OnThemeList() => Changed?.Invoke();

    public void Dispose()
    {
        ConfigManager.CvarChanged         -= OnCvarChanged;
        UmbraColors.OnColorProfileAdded   -= OnProfileEvent;
        UmbraColors.OnColorProfileRemoved -= OnProfileEvent;
        UmbraColors.OnColorProfileChanged -= OnProfileEvent;
        Theming.WebUiThemeKit.ThemeListChanged -= OnThemeList;
    }

    private void OnCvarChanged(string _) => Changed?.Invoke();
    private void OnProfileEvent(string _) => Changed?.Invoke();

    // ------------------------------------------------------------------ build

    public FormState Build()
    {
        string current = UmbraColors.GetCurrentProfileName();

        List<FormPage> themes = UmbraColors.GetColorProfileNames()
            .Select(name => BuildThemePage(name, name == current))
            .ToList();

        return new(Id, [
            new FormGroup("appearance", null, [BuildMainPage(), BuildWebThemePage(), BuildFontsPage()]),
            new FormGroup("themes", I18N.Translate("Settings.AppearanceModule.InstalledThemes"), themes),
            new FormGroup("manage", I18N.Translate("Settings.AppearanceModule.CreateOrImport"), [BuildManagePage()]),
        ]);
    }

    private static FormPage BuildMainPage()
    {
        List<FormField> fields = Toggles.Select(t => {
            Cvar cvar = ConfigManager.GetCvar(t.Cvar)!;
            bool value = (bool)(cvar.Value ?? cvar.Default)!;
            return new FormField(
                $"cvar:{t.Cvar}", FormFieldKind.Toggle,
                I18N.Translate($"{t.Key}.Name"),
                I18N.Has($"{t.Key}.Description") ? I18N.Translate($"{t.Key}.Description") : null,
                value, value.Equals(cvar.Default),
                Section: I18N.Translate(t.Popup ? "Settings.AppearanceModule.PopupAppearance" : "Settings.AppearanceModule.ToolbarAppearance")
            );
        }).ToList();

        return new("main", I18N.Translate("Settings.AppearanceModule.MainAppearance"), fields);
    }

    /// <summary>The WebUI theme: none, a built-in one or a CSS file from WebUI/themes (see WebUiThemeKit).</summary>
    private static FormPage BuildWebThemePage()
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

        return new("webtheme", I18N.Translate("WebUi.Theme.Page"), [
            new("cvar:WebUi.Theme", FormFieldKind.Select, I18N.Translate("WebUi.Theme.Name"),
                I18N.Translate("WebUi.Theme.Description"), current, current == "", Options: options),
            new("webtheme:folder", FormFieldKind.Action, I18N.Translate("WebUi.Theme.Folder.Name"),
                I18N.Translate("WebUi.Theme.Folder.Description"), null, true,
                Actions: [new("open", I18N.Translate("WebUi.Theme.Folder.Open"))]),
        ]);
    }

    private static FormPage BuildFontsPage()
    {
        List<FormOption> families = Framework.Service<UmbraFonts>().GetFontFamilies().Select(f => new FormOption(f, f)).ToList();
        List<FormField>  fields   = [];

        foreach ((string cvar, string key) in Fonts) {
            string section = I18N.Translate($"{key}.Name");
            Cvar   name    = ConfigManager.GetCvar($"{cvar}.Name")!;
            Cvar   size    = ConfigManager.GetCvar($"{cvar}.Size")!;
            string nameVal = (string?)name.Value ?? (string?)name.Default ?? "Dalamud Default";
            float  sizeVal = Convert.ToSingle(size.Value ?? size.Default);

            fields.Add(new(
                $"cvar:{cvar}.Name", FormFieldKind.Select, section, I18N.Translate($"{key}.Description"),
                nameVal, nameVal.Equals(name.Default), Options: families, Section: section
            ));
            fields.Add(new(
                $"cvar:{cvar}.Size", FormFieldKind.Float, I18N.Translate("Settings.AppearanceModule.Fonts.Size"), null,
                sizeVal, sizeVal.Equals(Convert.ToSingle(size.Default)), Min: -10, Max: 10, Step: 0.5f, Section: section
            ));
        }

        return new("fonts", I18N.Translate("Settings.AppearanceModule.FontConfiguration"), fields);
    }

    private static FormPage BuildThemePage(string name, bool isCurrent)
    {
        bool builtIn = UmbraColors.IsBuiltInProfile(name);

        List<FormAction> actions = [];
        if (!isCurrent) actions.Add(new("apply", I18N.Translate("WebUi.Appearance.Apply"), "primary"));
        if (!builtIn) {
            actions.Add(new("export", I18N.Translate("CopyToClipboard")));
            actions.Add(new("delete", I18N.Translate("Delete"), "danger",
                Confirm: I18N.Translate("Settings.AppearanceModule.DeleteColorProfileConfirmation.Message", name)));
        }

        List<FormField> fields = [
            new($"theme:{name}", FormFieldKind.Action, name, isCurrent ? I18N.Translate("WebUi.Appearance.InUse") : null,
                null, true, Actions: actions),
        ];

        string? description = null;

        if (builtIn) {
            description = $"{I18N.Translate("Settings.AppearanceModule.BuiltInMessage.CannotModify")} {I18N.Translate("Settings.AppearanceModule.BuildInMessage.CreateToEdit")}";
        } else if (!isCurrent) {
            description = I18N.Translate("WebUi.Appearance.ApplyToEdit");
        } else {
            string dominant = I18N.Translate("Settings.AppearanceModule.DominantColors.Name");

            foreach (var d in DominantColors) {
                fields.Add(new($"dominant:{d.Id}", FormFieldKind.Color, I18N.Translate(d.Key), null,
                    Color.GetNamedColor(d.Source), true, Section: dominant));
            }

            List<string> names = Color.GetAssignedNames().ToList();

            foreach (string category in ColorCategories) {
                string section = I18N.Translate($"ColorGroup.{category}.Name");

                foreach (string color in names.Where(n => n.StartsWith($"{category}."))) {
                    fields.Add(new(
                        $"color:{color}", FormFieldKind.Color,
                        I18N.Translate($"Color.{color}.Name"),
                        I18N.Has($"Color.{color}.Description") ? I18N.Translate($"Color.{color}.Description") : null,
                        Color.GetNamedColor(color), true, Section: section
                    ));
                }
            }
        }

        string title = isCurrent ? $"{name} ✓" : name;
        return new($"theme:{name}", title, fields, description);
    }

    private static FormPage BuildManagePage()
    {
        return new("manage", I18N.Translate("Settings.AppearanceModule.CreateOrImport"), [
            new("create", FormFieldKind.Action,
                I18N.Translate("Settings.AppearanceModule.CreateTheme"),
                $"{I18N.Translate("Settings.AppearanceModule.CreateColorProfile.Message")} {I18N.Translate("Settings.AppearanceModule.CreateColorProfile.Hint")}",
                null, true,
                Actions: [new("create", I18N.Translate("Confirm"), "primary", Prompt: I18N.Translate("Settings.AppearanceModule.CreateTheme"))]),
            new("import", FormFieldKind.Action,
                I18N.Translate("Settings.AppearanceModule.ImportTheme"), null,
                null, true,
                Actions: [new("import", I18N.Translate("Settings.AppearanceModule.ImportTheme"))]),
        ]);
    }

    // ------------------------------------------------------------------ edits

    public bool Set(string fieldId, JsonElement value)
    {
        if (fieldId.StartsWith("cvar:")) return SetCvar(fieldId[5..], value);

        if (!TryGetColor(value, out uint color) || !CanEditColors()) return false;

        if (fieldId.StartsWith("dominant:")) {
            var d = DominantColors.FirstOrDefault(x => x.Id == fieldId[9..]);
            if (d.Apply is null) return false;
            d.Apply(color);
            return true;
        }

        if (fieldId.StartsWith("color:")) {
            string name = fieldId[6..];
            if (!Color.GetAssignedNames().Contains(name)) return false;
            Color.AssignByName(name, color);
            UmbraColors.UpdateCurrentProfile();
            return true;
        }

        return false;
    }

    public bool Reset(string fieldId)
    {
        if (!fieldId.StartsWith("cvar:")) return false;

        Cvar? cvar = ConfigManager.GetCvar(fieldId[5..]);
        if (cvar is null) return false;

        ConfigManager.Set(cvar.Id, cvar.Default);
        return true;
    }

    public bool Invoke(string fieldId, string actionId, string? text)
    {
        switch (fieldId, actionId) {
            case ("create", "create"):
                if (string.IsNullOrWhiteSpace(text)) return false;
                UmbraColors.Save(text.Trim());
                return true;

            case ("import", "import"):
                Import();
                return true;

            case ("webtheme:folder", "open"):
                System.IO.Directory.CreateDirectory(Theming.WebUiThemeKit.ThemesDir);
                Dalamud.Utility.Util.OpenLink(Theming.WebUiThemeKit.ThemesDir);
                return true;
        }

        if (!fieldId.StartsWith("theme:")) return false;
        string name = fieldId[6..];
        if (!UmbraColors.GetColorProfileNames().Contains(name)) return false;

        switch (actionId) {
            case "apply":
                return UmbraColors.Apply(name);

            case "export" when !UmbraColors.IsBuiltInProfile(name):
                ImGui.SetClipboardText(UmbraColors.Export(name));
                Notify(true, I18N.Translate("Settings.AppearanceModule.ExportSuccess.Description", name),
                    I18N.Translate("Settings.AppearanceModule.ExportSuccess.Title"));
                return true;

            case "delete" when !UmbraColors.IsBuiltInProfile(name):
                UmbraColors.Delete(name);
                return true;

            default:
                return false;
        }
    }

    private static void Import()
    {
        switch (UmbraColors.Import(ImGui.GetClipboardText(), false, null)) {
            case UmbraColors.ImportResult.Success:
                Notify(true, I18N.Translate("Settings.AppearanceModule.ImportSuccess"));
                break;
            case UmbraColors.ImportResult.NoProfileInData:
                Notify(false, I18N.Translate("Settings.AppearanceModule.ImportError.NoProfileInData"));
                break;
            case UmbraColors.ImportResult.DuplicateName:
                Notify(false, I18N.Translate("Settings.AppearanceModule.ImportError.DuplicateName"));
                break;
            default:
                Notify(false, I18N.Translate("Settings.AppearanceModule.ImportError.InvalidFormat"));
                break;
        }
    }

    private static bool SetCvar(string id, JsonElement value)
    {
        Cvar? cvar = ConfigManager.GetCvar(id);
        if (cvar is null) return false;

        object? converted = cvar.Default switch {
            bool when value.ValueKind is JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
            float when value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double f) => (float)Math.Clamp(f, -10, 10),
            _ when id == "WebUi.Theme" && value.ValueKind == JsonValueKind.String => value.GetString(),
            _ when id.EndsWith(".Name") && value.ValueKind == JsonValueKind.String
                && Framework.Service<UmbraFonts>().GetFontFamilies().Contains(value.GetString()!) => value.GetString(),
            _ => null,
        };

        if (converted is null) return false;

        ConfigManager.Set(cvar.Id, converted);
        return true;
    }

    private static bool CanEditColors()
    {
        return !UmbraColors.IsBuiltInProfile(UmbraColors.GetCurrentProfileName());
    }

    private static bool TryGetColor(JsonElement value, out uint color)
    {
        color = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetUInt32(out color);
    }

    private static void Notify(bool success, string content, string? title = null)
    {
        Framework.Service<INotificationManager>().AddNotification(new() {
            Minimized = false,
            Type      = success ? NotificationType.Success : NotificationType.Error,
            Title     = title,
            Content   = content,
        });
    }
}
